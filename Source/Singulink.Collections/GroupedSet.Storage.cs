using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace Singulink.Collections;

/// <content>
/// Contains the hash tables of GroupedSet and the operations on them.
/// </content>
partial class GroupedSet<TKey, TItem>
{
    // The set is two hash tables in the manner of Dictionary<TKey, TValue>: an array of entry structs and an array of buckets that refer to them, with
    // removed entries kept on a free list. The item table holds each item once. Its entries are also the nodes of one doubly linked list per group, which is
    // what gives the items of a group without a collection per group and takes any single item out in constant time. The group table holds the key of each
    // group with the ends of its list and the number of its items.
    //
    // A table has twice as many buckets as its capacity, rounded up to a power of two and at least 4, so that a bucket holds at most half an entry on average
    // and the chains that lookups walk stay short. The largest bucket array has 2^30 buckets, so a table of more than 2^29 entries has fewer than twice as
    // many. The bucket count changes only when the entry array is resized, and a table with no capacity shares one array of two empty buckets.
    //
    // Every reference to an entry that is stored in a bucket or in an entry is the index of the entry itself, with -1 where there is none, so that following
    // one takes no arithmetic. Since zero is the index of an entry, a zeroed bucket array would put entry 0 in every bucket, so bucket arrays are filled with
    // -1 when they are created and when they are cleared. Entry arrays are not, since entries past the entry counts are never read before they are written.
    //
    // Taking an item entry out of its bucket's chain means changing the index that refers to it, which is in the bucket or in the entry before it in the
    // chain. The removals that look an item up, Remove(key, item), RemoveItem and those of the alternate lookups, find it with a lookup that also gives the
    // entry before it, and change that index without walking the chain again. Removing a group and intersecting a group with a collection reach their items
    // through the group's list, so they walk the chain from its head.

    private readonly IEqualityComparer<TKey>? _keyComparer;
    private readonly IEqualityComparer<TItem>? _itemComparer;

    private int[] _groupBuckets;
    private GroupEntry[] _groupEntries;
    private int _groupShift;
    private int _groupEntryCount; // The entries before this index are in use or on the free list, the ones from it on have never been used.
    private int _groupFreeList;   // Index of the first free entry, or -1.
    private int _groupCount;

    private int[] _itemBuckets;
    private ItemEntry[] _itemEntries;
    private int _itemShift;
    private int _itemEntryCount;
    private int _itemFreeList;
    private int _itemCount;

    // Changes with every change to the set, which invalidates enumerators.
    private int _version;

    private struct GroupEntry
    {
        public TKey Key;
        public int HashCode;

        // Index of the next group in the same bucket, or of the next free entry if this one is free.
        public int NextInBucket;

        // Indexes of the first and last item of the group.
        public int First;
        public int Last;

        // The number of items in the group, which is zero only if the entry is free.
        public int Count;
    }

    private struct ItemEntry
    {
        public TItem Item;
        public int HashCode;

        // Index of the next item in the same bucket, or of the next free entry if this one is free.
        public int NextInBucket;

        // Index of the group that the item belongs to, which is -1 only if the entry is free.
        public int Group;

        // Indexes of the items before and after this one in its group.
        public int Previous;
        public int Next;
    }

    private static IEqualityComparer<T>? NormalizeComparer<T>(IEqualityComparer<T>? comparer)
    {
#if NET
        // A value type with the default comparer is hashed and compared without going through the comparer, which lets the JIT inline both.
        if (typeof(T).IsValueType)
            return comparer is null || ReferenceEquals(comparer, EqualityComparer<T>.Default) ? null : comparer;
#endif
        return comparer ?? EqualityComparer<T>.Default;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool KeyEquals(TKey x, TKey y)
    {
#if NET
        if (typeof(TKey).IsValueType && _keyComparer is null)
            return EqualityComparer<TKey>.Default.Equals(x, y);
#endif
        return _keyComparer!.Equals(x, y);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private int GetKeyHashCode(TKey key)
    {
#if NET
        if (typeof(TKey).IsValueType && _keyComparer is null)
            return key.GetHashCode();
#endif
        return _keyComparer!.GetHashCode(key);
    }

    /// <summary>
    /// Gets the index of the entry of the group with the specified key, or -1 if the set has no such group.
    /// </summary>
    /// <remarks>
    /// The loops compute the hash code into a local and write the out parameter once: the out parameter is a reference that can be kept in memory, so the
    /// bucket calculation and every comparison of hash codes might otherwise read it from there.
    /// </remarks>
    private int FindGroup(TKey key, out int hashCode)
    {
        var entries = _groupEntries;
        var comparer = _keyComparer;
        uint collisions = 0;

#if NET
        if (typeof(TKey).IsValueType && comparer is null)
        {
            int h = key.GetHashCode();
            hashCode = h;
            int i = _groupBuckets[HashHelpers.GetBucket(h, _groupShift)];

            while ((uint)i < (uint)entries.Length)
            {
                ref var entry = ref entries[i];

                if (entry.HashCode == h && EqualityComparer<TKey>.Default.Equals(entry.Key, key))
                    return i;

                i = entry.NextInBucket;

                if (++collisions > (uint)entries.Length)
                    Throw.ConcurrentOperationsNotSupported();
            }

            return -1;
        }
#endif

        Debug.Assert(comparer is not null, "A comparer is only left out for value types.");

        int hash = comparer!.GetHashCode(key);
        hashCode = hash;
        int index = _groupBuckets[HashHelpers.GetBucket(hash, _groupShift)];

        while ((uint)index < (uint)entries.Length)
        {
            ref var entry = ref entries[index];

            if (entry.HashCode == hash && comparer.Equals(entry.Key, key))
                return index;

            index = entry.NextInBucket;

            if (++collisions > (uint)entries.Length)
                Throw.ConcurrentOperationsNotSupported();
        }

        return -1;
    }

    /// <summary>
    /// Gets the index of the entry of an item, or -1 if the item is not in the set.
    /// </summary>
    /// <remarks>
    /// The loops keep the hash code in a local, as those of the group lookup do.
    /// </remarks>
    private int FindItem(TItem item, out int hashCode)
    {
        var entries = _itemEntries;
        var comparer = _itemComparer;
        uint collisions = 0;

#if NET
        if (typeof(TItem).IsValueType && comparer is null)
        {
            int h = item.GetHashCode();
            hashCode = h;
            int i = _itemBuckets[HashHelpers.GetBucket(h, _itemShift)];

            while ((uint)i < (uint)entries.Length)
            {
                ref var entry = ref entries[i];

                if (entry.HashCode == h && EqualityComparer<TItem>.Default.Equals(entry.Item, item))
                    return i;

                i = entry.NextInBucket;

                if (++collisions > (uint)entries.Length)
                    Throw.ConcurrentOperationsNotSupported();
            }

            return -1;
        }
#endif

        Debug.Assert(comparer is not null, "A comparer is only left out for value types.");

        int hash = comparer!.GetHashCode(item);
        hashCode = hash;
        int index = _itemBuckets[HashHelpers.GetBucket(hash, _itemShift)];

        while ((uint)index < (uint)entries.Length)
        {
            ref var entry = ref entries[index];

            if (entry.HashCode == hash && comparer.Equals(entry.Item, item))
                return index;

            index = entry.NextInBucket;

            if (++collisions > (uint)entries.Length)
                Throw.ConcurrentOperationsNotSupported();
        }

        return -1;
    }

    /// <summary>
    /// Gets the index of the entry of an item, or -1 if the item is not in the set, and the index of the entry before it in its bucket's chain, or -1 if it
    /// is the first of the chain, for a removal that does not walk the chain again.
    /// </summary>
    /// <remarks>
    /// The previous index is good for as long as the version is the one that was read before the lookup, since everything that changes a bucket chain changes
    /// the version.
    /// </remarks>
    private int FindItemForRemoval(TItem item, out int previousIndex)
    {
        var entries = _itemEntries;
        var comparer = _itemComparer;
        uint collisions = 0;

#if NET
        if (typeof(TItem).IsValueType && comparer is null)
        {
            int h = item.GetHashCode();
            int p = -1;
            int i = _itemBuckets[HashHelpers.GetBucket(h, _itemShift)];

            while ((uint)i < (uint)entries.Length)
            {
                ref var entry = ref entries[i];

                if (entry.HashCode == h && EqualityComparer<TItem>.Default.Equals(entry.Item, item))
                {
                    previousIndex = p;
                    return i;
                }

                p = i;
                i = entry.NextInBucket;

                if (++collisions > (uint)entries.Length)
                    Throw.ConcurrentOperationsNotSupported();
            }

            previousIndex = -1;
            return -1;
        }
#endif

        Debug.Assert(comparer is not null, "A comparer is only left out for value types.");

        int hash = comparer!.GetHashCode(item);
        int previous = -1;
        int index = _itemBuckets[HashHelpers.GetBucket(hash, _itemShift)];

        while ((uint)index < (uint)entries.Length)
        {
            ref var entry = ref entries[index];

            if (entry.HashCode == hash && comparer.Equals(entry.Item, item))
            {
                previousIndex = previous;
                return index;
            }

            previous = index;
            index = entry.NextInBucket;

            if (++collisions > (uint)entries.Length)
                Throw.ConcurrentOperationsNotSupported();
        }

        previousIndex = -1;
        return -1;
    }

    /// <summary>
    /// Throws if the set has changed since the specified version was read. A method that changes the set reads the version before its lookups, which run
    /// the comparer, and checks it before it reads an entry by an index that a lookup gave or passes it to the change, which checks it. An index from
    /// before a change says nothing about the tables after it, and a change that went by it would leave them wrong.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void ThrowIfChangedSince(int version)
    {
        if (version != _version)
            Throw.ChangedDuringOperation();
    }

    /// <summary>
    /// Gets the key of the group of the item at the specified index.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private TKey GetKeyOfItemAt(int itemIndex) => _groupEntries[_itemEntries[itemIndex].Group].Key;

    /// <summary>
    /// Gets the key of the group of the item at the specified index, which a lookup that started at the specified version found, for a method that
    /// changes the set: it throws if the set has changed since then.
    /// </summary>
    private TKey GetKeyOfItemAt(int version, int itemIndex)
    {
        ThrowIfChangedSince(version);
        return GetKeyOfItemAt(itemIndex);
    }

    /// <summary>
    /// Throws the exception for adding an item that is in a different group if the item at the specified index, which is in the set already, is not in the
    /// group at the specified index, which is negative for a group that is not in the set. An item that is in that group already is not added again,
    /// which is not an error. The version check comes first, so that a lookup that the set changed under is reported as such.
    /// </summary>
    private void ThrowIfInOtherGroup(int version, int itemIndex, int groupIndex)
    {
        ThrowIfChangedSince(version);

        if (_itemEntries[itemIndex].Group != groupIndex)
            Throw.ItemAlreadyInOtherGroup();
    }

    /// <summary>
    /// Adds an item that is not in the set to the group at the specified index, or to a new group if the index is negative, and returns the index of the
    /// group that the item was added to.
    /// </summary>
    private int InsertItem(int version, int groupIndex, TKey key, int groupHashCode, TItem item, int itemHashCode)
    {
        ThrowIfChangedSince(version);
        EnsureRoomForItem(groupIndex);

        _version++;

        groupIndex = InsertItemCore(groupIndex, key, groupHashCode, item, itemHashCode);
        DebugCheck();
        return groupIndex;
    }

    /// <summary>
    /// Makes room for one more item, and for one more group if the group index is negative. Both tables grow before anything changes, so that the set is
    /// left as it was if an array cannot be allocated.
    /// </summary>
    private void EnsureRoomForItem(int groupIndex)
    {
        if (_itemFreeList < 0 && _itemEntryCount == _itemEntries.Length)
            ResizeItems(HashHelpers.GetGrownCapacity(_itemEntries.Length));

        if (groupIndex < 0 && _groupFreeList < 0 && _groupEntryCount == _groupEntries.Length)
            ResizeGroups(HashHelpers.GetGrownCapacity(_groupEntries.Length));
    }

    /// <summary>
    /// Puts an item that is not in the set in an item entry and at the end of the group at the specified index, or of a new group if the index is
    /// negative, and returns the index of the group. The tables must have room for it, and the caller sees to the version.
    /// </summary>
    private int InsertItemCore(int groupIndex, TKey key, int groupHashCode, TItem item, int itemHashCode)
    {
        if (groupIndex < 0)
            groupIndex = AddGroupEntry(key, groupHashCode);

        var entries = _itemEntries;
        int itemIndex;

        if (_itemFreeList >= 0)
        {
            itemIndex = _itemFreeList;
            _itemFreeList = entries[itemIndex].NextInBucket;
        }
        else
        {
            itemIndex = _itemEntryCount++;
        }

        ref var entry = ref entries[itemIndex];
        ref int bucket = ref _itemBuckets[HashHelpers.GetBucket(itemHashCode, _itemShift)];

        entry.Item = item;
        entry.HashCode = itemHashCode;
        entry.NextInBucket = bucket;
        bucket = itemIndex;
        _itemCount++;

        AppendToGroup(itemIndex, groupIndex);
        return groupIndex;
    }

    /// <summary>
    /// Moves an item to the end of the group at the specified index, or of a new group if the index is negative.
    /// </summary>
    private void MoveItem(int version, int itemIndex, int groupIndex, TKey key, int groupHashCode)
    {
        ThrowIfChangedSince(version);

        int oldGroupIndex = _itemEntries[itemIndex].Group;

        if (oldGroupIndex == groupIndex)
            return;

        EnsureRoomForMove(oldGroupIndex, groupIndex);

        _version++;
        MoveItemCore(itemIndex, groupIndex, key, groupHashCode);
        DebugCheck();
    }

    /// <summary>
    /// Makes room for the group that an item is moved to if that group is new. It takes over the entry of the old group if the item was the old group's
    /// last, so the table only has to grow if the old group stays.
    /// </summary>
    private void EnsureRoomForMove(int oldGroupIndex, int groupIndex)
    {
        if (groupIndex < 0 && _groupFreeList < 0 && _groupEntryCount == _groupEntries.Length && _groupEntries[oldGroupIndex].Count > 1)
            ResizeGroups(HashHelpers.GetGrownCapacity(_groupEntries.Length));
    }

    /// <summary>
    /// Takes an item out of its group and puts it at the end of the group at the specified index, which is another one, or of a new group if the index is
    /// negative, and returns the index of the group. The group table must have room for a new group, and the caller sees to the version.
    /// </summary>
    private int MoveItemCore(int itemIndex, int groupIndex, TKey key, int groupHashCode)
    {
        UnlinkFromGroup(itemIndex);

        if (groupIndex < 0)
            groupIndex = AddGroupEntry(key, groupHashCode);

        AppendToGroup(itemIndex, groupIndex);
        return groupIndex;
    }

    /// <summary>
    /// Moves the items of the group at one index to the end of the group at another index, or gives the group the specified key if that index is
    /// negative, and returns the number of items moved.
    /// </summary>
    private int MoveGroupAt(int version, int fromIndex, int toIndex, TKey toKey, int toHashCode)
    {
        ThrowIfChangedSince(version);

        if (fromIndex == toIndex)
            return 0;

        var groupEntries = _groupEntries;
        ref var from = ref groupEntries[fromIndex];
        int count = from.Count;

        _version++;

        if (toIndex < 0)
        {
            // The items refer to their group by the index of its entry, so the group changes its key without any of them being touched: the entry is
            // taken out of the bucket of the old key and put in the bucket of the new one.
            ref int index = ref _groupBuckets[HashHelpers.GetBucket(from.HashCode, _groupShift)];

            while (index != fromIndex)
                index = ref groupEntries[index].NextInBucket;

            index = from.NextInBucket;

            ref int bucket = ref _groupBuckets[HashHelpers.GetBucket(toHashCode, _groupShift)];

            from.Key = toKey;
            from.HashCode = toHashCode;
            from.NextInBucket = bucket;
            bucket = fromIndex;
        }
        else
        {
            var itemEntries = _itemEntries;
            ref var to = ref groupEntries[toIndex];

            // Every item says which group it is in, so each one is visited. Their list is then joined to the end of the other one as it is.
            for (int itemIndex = from.First; itemIndex >= 0; itemIndex = itemEntries[itemIndex].Next)
                itemEntries[itemIndex].Group = toIndex;

            itemEntries[from.First].Previous = to.Last;
            itemEntries[to.Last].Next = from.First;
            to.Last = from.Last;
            to.Count += count;

            FreeGroupEntry(fromIndex);
        }

        DebugCheck();
        return count;
    }

    /// <summary>
    /// Removes the item at the specified index, and its group if it was the group's last item.
    /// </summary>
    private void RemoveItemAt(int version, int itemIndex)
    {
        ThrowIfChangedSince(version);

        _version++;

        UnlinkFromGroup(itemIndex);
        FreeItemEntry(itemIndex);

        if (_itemCount == 0)
            ResetEmpty();

        DebugCheck();
    }

    /// <summary>
    /// Removes the item at the specified index, whose entry follows the one at the previous index in its bucket's chain or is the first of the chain if
    /// that index is negative, and its group if it was the group's last item. Both indexes come from <see cref="FindItemForRemoval"/>.
    /// </summary>
    private void RemoveItemAt(int version, int itemIndex, int previousIndex)
    {
        // The version is checked before either index is used: the previous index is only good if nothing has changed since the lookup.
        ThrowIfChangedSince(version);

        _version++;

        UnlinkFromGroup(itemIndex);
        FreeItemEntry(itemIndex, previousIndex);

        if (_itemCount == 0)
            ResetEmpty();

        DebugCheck();
    }

    /// <summary>
    /// Removes the group at the specified index with all its items.
    /// </summary>
    private void RemoveGroupAt(int version, int groupIndex)
    {
        ThrowIfChangedSince(version);

        _version++;

        var entries = _itemEntries;
        ref var groupEntry = ref _groupEntries[groupIndex];
        int nextIndex = groupEntry.First;

        for (int remaining = groupEntry.Count; remaining > 0; remaining--)
        {
            int itemIndex = nextIndex;
            nextIndex = entries[itemIndex].Next;
            FreeItemEntry(itemIndex);
        }

        FreeGroupEntry(groupIndex);

        if (_itemCount == 0)
            ResetEmpty();

        DebugCheck();
    }

    private void ClearCore()
    {
        // An empty set is in the same state as a cleared one already: see ResetEmpty.
        if (_itemCount == 0)
            return;

        _version++;

        _groupBuckets.AsSpan().Fill(-1);
        _itemBuckets.AsSpan().Fill(-1);

        // The entries are only cleared to release what they refer to: entries past the entry counts are never read before they are written.
#if !NETSTANDARD2_0
        if (RuntimeHelpers.IsReferenceOrContainsReferences<TKey>())
#endif
        {
            Array.Clear(_groupEntries, 0, _groupEntryCount);
        }

#if !NETSTANDARD2_0
        if (RuntimeHelpers.IsReferenceOrContainsReferences<TItem>())
#endif
        {
            Array.Clear(_itemEntries, 0, _itemEntryCount);
        }

        _groupCount = 0;
        _itemCount = 0;
        ResetEmpty();

        DebugCheck();
    }

    /// <summary>
    /// Puts a new group with the specified key and no items in a group entry and returns the index of the entry. The table must have room for it.
    /// </summary>
    private int AddGroupEntry(TKey key, int hashCode)
    {
        var entries = _groupEntries;
        int groupIndex;

        if (_groupFreeList >= 0)
        {
            groupIndex = _groupFreeList;
            _groupFreeList = entries[groupIndex].NextInBucket;
        }
        else
        {
            groupIndex = _groupEntryCount++;
        }

        ref var entry = ref entries[groupIndex];
        ref int bucket = ref _groupBuckets[HashHelpers.GetBucket(hashCode, _groupShift)];

        entry.Key = key;
        entry.HashCode = hashCode;
        entry.NextInBucket = bucket;
        entry.First = -1;
        entry.Last = -1;
        entry.Count = 0;
        bucket = groupIndex;

        _groupCount++;
        return groupIndex;
    }

    /// <summary>
    /// Makes an item the last item of a group.
    /// </summary>
    private void AppendToGroup(int itemIndex, int groupIndex)
    {
        var entries = _itemEntries;
        ref var entry = ref entries[itemIndex];
        ref var groupEntry = ref _groupEntries[groupIndex];

        entry.Group = groupIndex;
        entry.Previous = groupEntry.Last;
        entry.Next = -1;

        if (groupEntry.Last >= 0)
            entries[groupEntry.Last].Next = itemIndex;
        else
            groupEntry.First = itemIndex;

        groupEntry.Last = itemIndex;
        groupEntry.Count++;
    }

    /// <summary>
    /// Takes an item out of the list of its group, and removes the group if it was the group's last item. The item entry itself stays in use.
    /// </summary>
    private void UnlinkFromGroup(int itemIndex)
    {
        var entries = _itemEntries;
        ref var entry = ref entries[itemIndex];
        int groupIndex = entry.Group;
        ref var groupEntry = ref _groupEntries[groupIndex];

        if (groupEntry.Count == 1)
        {
            FreeGroupEntry(groupIndex);
            return;
        }

        if (entry.Previous >= 0)
            entries[entry.Previous].Next = entry.Next;
        else
            groupEntry.First = entry.Next;

        if (entry.Next >= 0)
            entries[entry.Next].Previous = entry.Previous;
        else
            groupEntry.Last = entry.Previous;

        groupEntry.Count--;
    }

    /// <summary>
    /// Takes a group entry out of its bucket and puts it on the free list.
    /// </summary>
    private void FreeGroupEntry(int groupIndex)
    {
        var entries = _groupEntries;
        ref var entry = ref entries[groupIndex];

        // Follow the bucket's chain to the index that refers to the entry. The hash code is kept in the entry, so the comparer is not needed.
        ref int index = ref _groupBuckets[HashHelpers.GetBucket(entry.HashCode, _groupShift)];

        while (index != groupIndex)
            index = ref entries[index].NextInBucket;

        index = entry.NextInBucket;

#if !NETSTANDARD2_0
        if (RuntimeHelpers.IsReferenceOrContainsReferences<TKey>())
#endif
        {
            entry.Key = default!;
        }

        entry.Count = 0;
        entry.First = -1;
        entry.Last = -1;
        entry.NextInBucket = _groupFreeList;
        _groupFreeList = groupIndex;

        _groupCount--;
    }

    /// <summary>
    /// Takes an item entry out of its bucket's chain, walking the chain from its head to the index that refers to the entry, and puts it on the free list. The
    /// item must have been taken out of its group's list already, or the group must be on its way out too.
    /// </summary>
    private void FreeItemEntry(int itemIndex)
    {
        var entries = _itemEntries;
        ref var entry = ref entries[itemIndex];
        ref int index = ref _itemBuckets[HashHelpers.GetBucket(entry.HashCode, _itemShift)];

        while (index != itemIndex)
            index = ref entries[index].NextInBucket;

        index = entry.NextInBucket;

#if !NETSTANDARD2_0
        if (RuntimeHelpers.IsReferenceOrContainsReferences<TItem>())
#endif
        {
            entry.Item = default!;
        }

        entry.Group = -1;
        entry.NextInBucket = _itemFreeList;
        _itemFreeList = itemIndex;

        _itemCount--;
    }

    /// <summary>
    /// Takes an item entry out of its bucket and puts it on the free list, as <see cref="FreeItemEntry(int)"/> does, where the entry before it in its
    /// bucket's chain is known: it is at the previous index, or the entry is the first of the chain if that index is negative.
    /// </summary>
    private void FreeItemEntry(int itemIndex, int previousIndex)
    {
        var entries = _itemEntries;
        ref var entry = ref entries[itemIndex];

        if (previousIndex >= 0)
            entries[previousIndex].NextInBucket = entry.NextInBucket;
        else
            _itemBuckets[HashHelpers.GetBucket(entry.HashCode, _itemShift)] = entry.NextInBucket;

#if !NETSTANDARD2_0
        if (RuntimeHelpers.IsReferenceOrContainsReferences<TItem>())
#endif
        {
            entry.Item = default!;
        }

        entry.Group = -1;
        entry.NextInBucket = _itemFreeList;
        _itemFreeList = itemIndex;

        _itemCount--;
    }

    /// <summary>
    /// Starts both tables over from their first entries once the last item is gone, instead of leaving every entry on the free lists.
    /// </summary>
    /// <remarks>
    /// With no items left, every bucket is empty already. Entries are then handed out in order again, as in a new set, which keeps the items of a group
    /// that are added together next to each other.
    /// </remarks>
    private void ResetEmpty()
    {
        Debug.Assert(_itemCount == 0 && _groupCount == 0, "The set is not empty.");

        _groupEntryCount = 0;
        _groupFreeList = -1;
        _itemEntryCount = 0;
        _itemFreeList = -1;
    }

    /// <summary>
    /// Changes the capacity of the group table. Entries keep their indexes.
    /// </summary>
    private void ResizeGroups(int capacity)
    {
        Debug.Assert(capacity >= _groupEntryCount, "The capacity is too small for the entries in use.");

        var entries = new GroupEntry[capacity];
        int bucketCount = HashHelpers.GetBucketCount(capacity);
        int[] buckets = _groupBuckets;
        int shift = _groupShift;

        Array.Copy(_groupEntries, entries, _groupEntryCount);

        // The bucket count only changes when the capacity passes a power of two, and the chains stay as they are when it doesn't.
        if (bucketCount != buckets.Length)
        {
            buckets = HashHelpers.AllocateBuckets(bucketCount);
            shift = HashHelpers.GetShift(bucketCount);

            for (int i = 0; i < _groupEntryCount; i++)
            {
                ref var entry = ref entries[i];

                if (entry.Count != 0)
                {
                    ref int bucket = ref buckets[HashHelpers.GetBucket(entry.HashCode, shift)];
                    entry.NextInBucket = bucket;
                    bucket = i;
                }
            }
        }

        _groupEntries = entries;
        _groupBuckets = buckets;
        _groupShift = shift;
    }

    /// <summary>
    /// Changes the capacity of the item table. Entries keep their indexes.
    /// </summary>
    private void ResizeItems(int capacity)
    {
        Debug.Assert(capacity >= _itemEntryCount, "The capacity is too small for the entries in use.");

        var entries = new ItemEntry[capacity];
        int bucketCount = HashHelpers.GetBucketCount(capacity);
        int[] buckets = _itemBuckets;
        int shift = _itemShift;

        Array.Copy(_itemEntries, entries, _itemEntryCount);

        if (bucketCount != buckets.Length)
        {
            buckets = HashHelpers.AllocateBuckets(bucketCount);
            shift = HashHelpers.GetShift(bucketCount);

            for (int i = 0; i < _itemEntryCount; i++)
            {
                ref var entry = ref entries[i];

                if (entry.Group >= 0)
                {
                    ref int bucket = ref buckets[HashHelpers.GetBucket(entry.HashCode, shift)];
                    entry.NextInBucket = bucket;
                    bucket = i;
                }
            }
        }

        _itemEntries = entries;
        _itemBuckets = buckets;
        _itemShift = shift;
    }

    /// <summary>
    /// Copies the groups and items to new tables with the specified capacities, without the free entries and with the items of each group in a row.
    /// </summary>
    private void Rebuild(int groupCapacity, int itemCapacity)
    {
        Debug.Assert(groupCapacity >= _groupCount && itemCapacity >= _itemCount, "The capacities are too small for the set.");

        // Nothing to do if the tables have these capacities and no free entries. The items of a group may still be apart then, which is left as it is.
        if (groupCapacity == _groupEntries.Length && itemCapacity == _itemEntries.Length && _groupEntryCount == _groupCount && _itemEntryCount == _itemCount)
            return;

        var oldGroupEntries = _groupEntries;
        var oldItemEntries = _itemEntries;

        GroupEntry[] groupEntries = [];
        int[] groupBuckets = HashHelpers.EmptyBuckets;
        int groupShift = HashHelpers.EmptyShift;

        ItemEntry[] itemEntries = [];
        int[] itemBuckets = HashHelpers.EmptyBuckets;
        int itemShift = HashHelpers.EmptyShift;

        if (groupCapacity > 0)
        {
            groupEntries = new GroupEntry[groupCapacity];
            groupBuckets = HashHelpers.AllocateBuckets(HashHelpers.GetBucketCount(groupCapacity));
            groupShift = HashHelpers.GetShift(groupBuckets.Length);
        }

        if (itemCapacity > 0)
        {
            itemEntries = new ItemEntry[itemCapacity];
            itemBuckets = HashHelpers.AllocateBuckets(HashHelpers.GetBucketCount(itemCapacity));
            itemShift = HashHelpers.GetShift(itemBuckets.Length);
        }

        int groupIndex = 0;
        int itemIndex = 0;

        for (int i = 0; i < _groupEntryCount; i++)
        {
            ref var oldGroupEntry = ref oldGroupEntries[i];
            int count = oldGroupEntry.Count;

            if (count == 0)
                continue;

            ref var groupEntry = ref groupEntries[groupIndex];
            ref int groupBucket = ref groupBuckets[HashHelpers.GetBucket(oldGroupEntry.HashCode, groupShift)];

            groupEntry.Key = oldGroupEntry.Key;
            groupEntry.HashCode = oldGroupEntry.HashCode;
            groupEntry.NextInBucket = groupBucket;
            groupEntry.First = itemIndex;
            groupEntry.Last = itemIndex + count - 1;
            groupEntry.Count = count;
            groupBucket = groupIndex;

            int oldIndex = oldGroupEntry.First;

            for (int n = 0; n < count; n++)
            {
                ref var oldEntry = ref oldItemEntries[oldIndex];
                ref var entry = ref itemEntries[itemIndex];
                ref int bucket = ref itemBuckets[HashHelpers.GetBucket(oldEntry.HashCode, itemShift)];

                entry.Item = oldEntry.Item;
                entry.HashCode = oldEntry.HashCode;
                entry.NextInBucket = bucket;
                entry.Group = groupIndex;
                entry.Previous = n == 0 ? -1 : itemIndex - 1;
                entry.Next = n == count - 1 ? -1 : itemIndex + 1;
                bucket = itemIndex;

                oldIndex = oldEntry.Next;
                itemIndex++;
            }

            groupIndex++;
        }

        Debug.Assert(groupIndex == _groupCount && itemIndex == _itemCount, "The counts do not match the entries.");

        _version++;

        _groupEntries = groupEntries;
        _groupBuckets = groupBuckets;
        _groupShift = groupShift;
        _groupEntryCount = groupIndex;
        _groupFreeList = -1;

        _itemEntries = itemEntries;
        _itemBuckets = itemBuckets;
        _itemShift = itemShift;
        _itemEntryCount = itemIndex;
        _itemFreeList = -1;

        DebugCheck();
    }

    partial void DebugCheck();

#if DEBUG

    partial void DebugCheck()
    {
        // The check takes time in proportion to the size of the set, so larger sets are only checked now and then.
        if (_itemEntryCount <= 512 || (_version & 0x3FF) == 0)
            CheckInvariants();
    }

#endif

    /// <summary>
    /// Checks everything that the tables must satisfy and throws if anything is wrong.
    /// </summary>
    /// <remarks>
    /// Debug builds call this after every change. Nothing in a release build calls it, so it costs nothing there, but it is in every build so that the
    /// tests can call it (by reflection, as the assembly has no friend assemblies) and check the tables whichever configuration they are run in.
    /// </remarks>
    internal void CheckInvariants()
    {
        Check(_groupEntryCount <= _groupEntries.Length && _itemEntryCount <= _itemEntries.Length, "entry counts exceed capacities");
        Check(
            _groupShift == HashHelpers.GetShift(_groupBuckets.Length) && _itemShift == HashHelpers.GetShift(_itemBuckets.Length),
            "shifts do not match bucket counts");
        Check(HasBucketsForCapacity(_groupBuckets, _groupShift, _groupEntries.Length), "group buckets do not match the group capacity");
        Check(HasBucketsForCapacity(_itemBuckets, _itemShift, _itemEntries.Length), "item buckets do not match the item capacity");
        Check((_groupCount == 0) == (_itemCount == 0), "groups without items or items without groups");

        if (_itemCount == 0)
            Check(_groupEntryCount == 0 && _itemEntryCount == 0 && _groupFreeList == -1 && _itemFreeList == -1, "empty set was not reset");

        // Groups and their item lists.
        int groups = 0;
        int items = 0;

        for (int i = 0; i < _groupEntryCount; i++)
        {
            ref var groupEntry = ref _groupEntries[i];

            if (groupEntry.Count == 0)
                continue;

            groups++;
            items += groupEntry.Count;
            Check(IsInBucket(_groupBuckets[HashHelpers.GetBucket(groupEntry.HashCode, _groupShift)], i, isGroup: true), "group is not in its bucket");

            int previous = -1;
            int index = groupEntry.First;

            for (int n = 0; n < groupEntry.Count; n++)
            {
                Check(index >= 0 && index < _itemEntryCount, "item index out of range");
                ref var entry = ref _itemEntries[index];

                Check(entry.Group == i, "item is in the list of another group");
                Check(entry.Previous == previous, "previous index is wrong");

                previous = index;
                index = entry.Next;
            }

            Check(index == -1 && groupEntry.Last == previous, "list does not end at the last item");
        }

        Check(groups == _groupCount && items == _itemCount, "counts do not match the lists");

        // Items and their buckets.
        int usedItems = 0;

        for (int i = 0; i < _itemEntryCount; i++)
        {
            ref var entry = ref _itemEntries[i];

            if (entry.Group == -1)
                continue;

            usedItems++;
            Check(entry.Group >= 0 && entry.Group < _groupEntryCount && _groupEntries[entry.Group].Count > 0, "item belongs to a free group entry");
            Check(IsInBucket(_itemBuckets[HashHelpers.GetBucket(entry.HashCode, _itemShift)], i, isGroup: false), "item is not in its bucket");
        }

        Check(usedItems == _itemCount, "item count does not match the entries in use");

        // Every bucket chain holds only entries that are in use, so the chains together hold exactly the entries in use.
        Check(CountBucketEntries(_groupBuckets, isGroup: true) == _groupCount, "group buckets hold other entries");
        Check(CountBucketEntries(_itemBuckets, isGroup: false) == _itemCount, "item buckets hold other entries");

        // Free lists.
        int freeGroups = 0;

        for (int index = _groupFreeList; index != -1; index = _groupEntries[index].NextInBucket)
        {
            Check(index >= 0 && index < _groupEntryCount && _groupEntries[index].Count == 0 && ++freeGroups <= _groupEntryCount, "group free list is wrong");
        }

        Check(freeGroups == _groupEntryCount - _groupCount, "group free list does not hold every free entry");

        int freeItems = 0;

        for (int index = _itemFreeList; index != -1; index = _itemEntries[index].NextInBucket)
        {
            Check(index >= 0 && index < _itemEntryCount && _itemEntries[index].Group == -1 && ++freeItems <= _itemEntryCount, "item free list is wrong");
        }

        Check(freeItems == _itemEntryCount - _itemCount, "item free list does not hold every free entry");
    }

    /// <summary>
    /// Determines whether a table has the buckets for its capacity: with no capacity the shared empty buckets and their shift, and otherwise as many buckets
    /// as <see cref="HashHelpers.GetBucketCount(int)"/> gives for the capacity.
    /// </summary>
    private static bool HasBucketsForCapacity(int[] buckets, int shift, int capacity) => capacity == 0
        ? ReferenceEquals(buckets, HashHelpers.EmptyBuckets) && shift == HashHelpers.EmptyShift
        : buckets.Length == HashHelpers.GetBucketCount(capacity);

    private bool IsInBucket(int first, int index, bool isGroup)
    {
        int limit = isGroup ? _groupEntryCount : _itemEntryCount;
        int nextIndex = first;

        for (int n = 0; nextIndex != -1 && n <= limit; n++)
        {
            if (nextIndex == index)
                return true;

            nextIndex = isGroup ? _groupEntries[nextIndex].NextInBucket : _itemEntries[nextIndex].NextInBucket;
        }

        return false;
    }

    private int CountBucketEntries(int[] buckets, bool isGroup)
    {
        int limit = isGroup ? _groupEntryCount : _itemEntryCount;
        int count = 0;

        foreach (int bucket in buckets)
        {
            for (int index = bucket; index != -1; index = isGroup ? _groupEntries[index].NextInBucket : _itemEntries[index].NextInBucket)
            {
                Check(index >= 0 && index < limit && ++count <= limit, "bucket chain is wrong");
                Check(isGroup ? _groupEntries[index].Count != 0 : _itemEntries[index].Group != -1, "bucket chain holds a free entry");
            }
        }

        return count;
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException($"The grouped set is in an invalid state: {message}.");
    }
}
