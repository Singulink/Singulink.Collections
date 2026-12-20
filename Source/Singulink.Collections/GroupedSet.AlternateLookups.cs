#if NET

using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace Singulink.Collections;

/// <content>
/// Contains the alternate lookup implementations for GroupedSet.
/// </content>
partial class GroupedSet<TKey, TItem>
{
    /// <summary>
    /// Gets an alternate lookup that can be used to perform operations on this set using <typeparamref name="TAlternateKey"/> instead of <typeparamref
    /// name="TKey"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">The set's key comparer does not implement <see cref="IAlternateEqualityComparer{TAlternate, T}"/> for
    /// <typeparamref name="TAlternateKey"/>.</exception>
    public AlternateKeyLookup<TAlternateKey> GetAlternateKeyLookup<TAlternateKey>()
        where TAlternateKey : notnull, allows ref struct
    {
        if (KeyComparer is not IAlternateEqualityComparer<TAlternateKey, TKey>)
            Throw.IncompatibleComparer();

        return new AlternateKeyLookup<TAlternateKey>(this);
    }

    /// <summary>
    /// Gets an alternate lookup that can be used to perform operations on this set using <typeparamref name="TAlternateItem"/> instead of <typeparamref
    /// name="TItem"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">The set's item comparer does not implement <see cref="IAlternateEqualityComparer{TAlternate, T}"/> for
    /// <typeparamref name="TAlternateItem"/>.</exception>
    public AlternateItemLookup<TAlternateItem> GetAlternateItemLookup<TAlternateItem>()
        where TAlternateItem : notnull, allows ref struct
    {
        if (ItemComparer is not IAlternateEqualityComparer<TAlternateItem, TItem>)
            Throw.IncompatibleComparer();

        return new AlternateItemLookup<TAlternateItem>(this);
    }

    /// <summary>
    /// Attempts to get an alternate lookup that can be used to perform operations on this set using <typeparamref name="TAlternateKey"/> instead of
    /// <typeparamref name="TKey"/>.
    /// </summary>
    /// <returns><see langword="true"/> if the set's key comparer implements <see cref="IAlternateEqualityComparer{TAlternate, T}"/> for <typeparamref
    /// name="TAlternateKey"/> and the lookup was created; otherwise <see langword="false"/>.</returns>
    public bool TryGetAlternateKeyLookup<TAlternateKey>([MaybeNullWhen(false)] out AlternateKeyLookup<TAlternateKey> lookup)
        where TAlternateKey : notnull, allows ref struct
    {
        if (KeyComparer is IAlternateEqualityComparer<TAlternateKey, TKey>)
        {
            lookup = new AlternateKeyLookup<TAlternateKey>(this);
            return true;
        }

        lookup = default;
        return false;
    }

    /// <summary>
    /// Attempts to get an alternate lookup that can be used to perform operations on this set using <typeparamref name="TAlternateItem"/> instead of
    /// <typeparamref name="TItem"/>.
    /// </summary>
    /// <returns><see langword="true"/> if the set's item comparer implements <see cref="IAlternateEqualityComparer{TAlternate, T}"/> for <typeparamref
    /// name="TAlternateItem"/> and the lookup was created; otherwise <see langword="false"/>.</returns>
    public bool TryGetAlternateItemLookup<TAlternateItem>([MaybeNullWhen(false)] out AlternateItemLookup<TAlternateItem> lookup)
        where TAlternateItem : notnull, allows ref struct
    {
        if (ItemComparer is IAlternateEqualityComparer<TAlternateItem, TItem>)
        {
            lookup = new AlternateItemLookup<TAlternateItem>(this);
            return true;
        }

        lookup = default;
        return false;
    }

    private int FindGroup<TAlternateKey>(TAlternateKey key, IAlternateEqualityComparer<TAlternateKey, TKey> comparer, out int hashCode)
        where TAlternateKey : notnull, allows ref struct
    {
        var entries = _groupEntries;
        uint collisions = 0;

        int hash = comparer.GetHashCode(key);
        hashCode = hash;
        int index = _groupBuckets[HashHelpers.GetBucket(hash, _groupShift)];

        while ((uint)index < (uint)entries.Length)
        {
            ref var entry = ref entries[index];

            if (entry.HashCode == hash && comparer.Equals(key, entry.Key))
                return index;

            index = entry.NextInBucket;

            if (++collisions > (uint)entries.Length)
                Throw.ConcurrentOperationsNotSupported();
        }

        return -1;
    }

    private int FindItem<TAlternateItem>(TAlternateItem item, IAlternateEqualityComparer<TAlternateItem, TItem> comparer, out int hashCode)
        where TAlternateItem : notnull, allows ref struct
    {
        var entries = _itemEntries;
        uint collisions = 0;

        int hash = comparer.GetHashCode(item);
        hashCode = hash;
        int index = _itemBuckets[HashHelpers.GetBucket(hash, _itemShift)];

        while ((uint)index < (uint)entries.Length)
        {
            ref var entry = ref entries[index];

            if (entry.HashCode == hash && comparer.Equals(item, entry.Item))
                return index;

            index = entry.NextInBucket;

            if (++collisions > (uint)entries.Length)
                Throw.ConcurrentOperationsNotSupported();
        }

        return -1;
    }

    /// <summary>
    /// Gets the index of the entry of the item that an alternate item matches, or -1 if the set has no such item, and the index of the entry before it in its
    /// bucket's chain, or -1 if it is the first of the chain, for a removal that does not walk the chain again.
    /// </summary>
    /// <remarks>
    /// The previous index is good for as long as the version is the one that was read before the lookup, since everything that changes a bucket chain changes
    /// the version.
    /// </remarks>
    private int FindItemForRemoval<TAlternateItem>(TAlternateItem item, IAlternateEqualityComparer<TAlternateItem, TItem> comparer, out int previousIndex)
        where TAlternateItem : notnull, allows ref struct
    {
        var entries = _itemEntries;
        uint collisions = 0;

        int hash = comparer.GetHashCode(item);
        int previous = -1;
        int index = _itemBuckets[HashHelpers.GetBucket(hash, _itemShift)];

        while ((uint)index < (uint)entries.Length)
        {
            ref var entry = ref entries[index];

            if (entry.HashCode == hash && comparer.Equals(item, entry.Item))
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
    /// Provides an alternate lookup that can be used to perform operations on a <see cref="GroupedSet{TKey, TItem}"/> using <typeparamref
    /// name="TAlternateKey"/> instead of <typeparamref name="TKey"/>.
    /// </summary>
    /// <remarks>
    /// A key is created from an alternate key by the <see cref="Comparer"/> only when a group is added with it, or when the indexer is asked for a group that
    /// is not in the set. Everything else allocates no memory.
    /// </remarks>
    public readonly struct AlternateKeyLookup<TAlternateKey> where TAlternateKey : notnull, allows ref struct
    {
        private readonly GroupedSet<TKey, TItem> _set;

        internal AlternateKeyLookup(GroupedSet<TKey, TItem> set)
        {
            _set = set;
        }

        /// <summary>
        /// Gets the group with the specified alternate key. If the key is not found then a group with no items is returned, which gets the items of the group
        /// once it is added.
        /// </summary>
        /// <param name="key">The alternate key of the group to get.</param>
        /// <remarks>
        /// The <see cref="Group.Key"/> of the returned group is the key that the set holds if the group is in the set. Otherwise it is a key that the <see
        /// cref="Comparer"/> creates from the alternate key, which is the only case in which the indexer allocates memory. <see
        /// cref="TryGetGroup(TAlternateKey, out Group)"/>, <see cref="ContainsKey(TAlternateKey)"/> and <see cref="GetItemCount(TAlternateKey)"/> never
        /// create a key.
        /// </remarks>
        public Group this[TAlternateKey key]
        {
            get {
                var set = _set;
                int groupIndex = set.FindGroup(key, Comparer, out _);
                return new Group(set, groupIndex >= 0 ? set._groupEntries[groupIndex].Key : Comparer.Create(key));
            }
        }

        /// <summary>
        /// Gets the equality comparer used to compare keys in the alternate lookup.
        /// </summary>
        public IAlternateEqualityComparer<TAlternateKey, TKey> Comparer => Unsafe.As<IAlternateEqualityComparer<TAlternateKey, TKey>>(_set.KeyComparer);

        /// <summary>
        /// Gets the underlying set associated with this alternate lookup.
        /// </summary>
        public GroupedSet<TKey, TItem> Set => _set;

        /// <summary>
        /// Adds the specified item to the group with the specified alternate key.
        /// </summary>
        /// <param name="key">The alternate key of the group that the item is added to.</param>
        /// <param name="item">The item to add.</param>
        /// <returns><see langword="true"/> if the item was added, or <see langword="false"/> if the item is already in the specified group.</returns>
        /// <remarks>
        /// The item becomes the last item of the group. If the group is not in the set then the key that is stored is created from the alternate key by the
        /// <see cref="Comparer"/>, and only if the item is added. If the item is already in the set then no changes are made to the set, and an item that
        /// is in a different group is an error: use <see cref="TryAdd(TAlternateKey, TItem)"/> to add an item that may be in a different group, or <see
        /// cref="AddOrMove(TAlternateKey, TItem)"/> to move it.
        /// </remarks>
        /// <exception cref="ArgumentException">The set already contains <paramref name="item"/> in a different group.</exception>
        public bool Add(TAlternateKey key, TItem item)
        {
            var set = _set;
            var comparer = Comparer;
            int version = set._version;

            int itemIndex = set.FindItem(item, out int itemHashCode);
            int groupIndex = set.FindGroup(key, comparer, out int groupHashCode);

            if (itemIndex >= 0)
            {
                set.ThrowIfInOtherGroup(version, itemIndex, groupIndex);
                return false;
            }

            // The group index is only right if the lookups did not change the set.
            set.ThrowIfChangedSince(version);
            var actualKey = groupIndex >= 0 ? set._groupEntries[groupIndex].Key : comparer.Create(key);
            set.InsertItem(version, groupIndex, actualKey, groupHashCode, item, itemHashCode);
            return true;
        }

        /// <summary>
        /// Puts the specified item in the group with the specified alternate key, adding the item if it is not in the set and moving it if it is in a
        /// different group.
        /// </summary>
        /// <param name="key">The alternate key of the group that the item is in when the method returns.</param>
        /// <param name="item">The item to add or move.</param>
        /// <remarks>
        /// If the group is not in the set then the key that is stored is created from the alternate key by the <see cref="Comparer"/>, and only if the item
        /// is added or moved.
        /// </remarks>
        public void AddOrMove(TAlternateKey key, TItem item)
        {
            var set = _set;
            var comparer = Comparer;
            int version = set._version;

            int itemIndex = set.FindItem(item, out int itemHashCode);
            int groupIndex = set.FindGroup(key, comparer, out int groupHashCode);

            // The group index is only right if the lookups did not change the set.
            set.ThrowIfChangedSince(version);
            var actualKey = groupIndex >= 0 ? set._groupEntries[groupIndex].Key : comparer.Create(key);

            if (itemIndex < 0)
                set.InsertItem(version, groupIndex, actualKey, groupHashCode, item, itemHashCode);
            else
                set.MoveItem(version, itemIndex, groupIndex, actualKey, groupHashCode);
        }

        /// <summary>
        /// Determines whether the set contains the specified item in the group with the specified alternate key.
        /// </summary>
        /// <param name="key">The alternate key of the group that the item is expected to be in.</param>
        /// <param name="item">The item to locate.</param>
        /// <returns><see langword="true"/> if the set contains the specified item and it is in the group with the specified key, otherwise <see
        /// langword="false"/>.</returns>
        public bool Contains(TAlternateKey key, TItem item)
        {
            var set = _set;
            int itemIndex = set.FindItem(item, out _);
            return itemIndex >= 0 && Comparer.Equals(key, set.GetKeyOfItemAt(itemIndex));
        }

        /// <summary>
        /// Determines whether the set contains a group with the specified alternate key.
        /// </summary>
        /// <param name="key">The alternate key to locate.</param>
        /// <returns><see langword="true"/> if the set contains a group with the specified key, otherwise <see langword="false"/>.</returns>
        public bool ContainsKey(TAlternateKey key) => _set.FindGroup(key, Comparer, out _) >= 0;

        /// <summary>
        /// Gets the number of items in the group with the specified alternate key, or zero if the set has no group with that key.
        /// </summary>
        /// <param name="key">The alternate key of the group whose items to count.</param>
        public int GetItemCount(TAlternateKey key)
        {
            var set = _set;
            int groupIndex = set.FindGroup(key, Comparer, out _);
            return groupIndex >= 0 ? set._groupEntries[groupIndex].Count : 0;
        }

        /// <summary>
        /// Removes the specified item from the set if it is in the group with the specified alternate key.
        /// </summary>
        /// <param name="key">The alternate key of the group that the item is expected to be in.</param>
        /// <param name="item">The item to remove.</param>
        /// <returns><see langword="true"/> if the item was found in the group and removed, otherwise <see langword="false"/>.</returns>
        public bool Remove(TAlternateKey key, TItem item)
        {
            var set = _set;
            int version = set._version;
            int itemIndex = set.FindItemForRemoval(item, out int previousIndex);

            if (itemIndex < 0 || !Comparer.Equals(key, set.GetKeyOfItemAt(version, itemIndex)))
                return false;

            set.RemoveItemAt(version, itemIndex, previousIndex);
            return true;
        }

        /// <summary>
        /// Removes the group with the specified alternate key and all of its items from the set.
        /// </summary>
        /// <param name="key">The alternate key of the group to remove.</param>
        /// <returns><see langword="true"/> if the group was found and removed, otherwise <see langword="false"/>.</returns>
        public bool RemoveGroup(TAlternateKey key)
        {
            var set = _set;
            int version = set._version;
            int groupIndex = set.FindGroup(key, Comparer, out _);

            if (groupIndex < 0)
                return false;

            set.RemoveGroupAt(version, groupIndex);
            return true;
        }

        /// <summary>
        /// Removes the group with the specified alternate key and all of its items from the set, and gets the key that the set held for the group.
        /// </summary>
        /// <param name="key">The alternate key of the group to remove.</param>
        /// <param name="actualKey">When this method returns, contains the key of the group that was removed if it was found; otherwise, the default value for
        /// <typeparamref name="TKey"/>.</param>
        /// <returns><see langword="true"/> if the group was found and removed, otherwise <see langword="false"/>.</returns>
        public bool RemoveGroup(TAlternateKey key, [MaybeNullWhen(false)] out TKey actualKey)
        {
            var set = _set;
            int version = set._version;
            int groupIndex = set.FindGroup(key, Comparer, out _);

            if (groupIndex < 0)
            {
                actualKey = default;
                return false;
            }

            // The group index is only right if the lookup did not change the set.
            set.ThrowIfChangedSince(version);
            actualKey = set._groupEntries[groupIndex].Key;
            set.RemoveGroupAt(version, groupIndex);
            return true;
        }

        /// <summary>
        /// Attempts to add the specified item to the group with the specified alternate key.
        /// </summary>
        /// <param name="key">The alternate key of the group that the item is added to.</param>
        /// <param name="item">The item to add.</param>
        /// <returns><see langword="true"/> if the item was added, or <see langword="false"/> if the set already contained the item, in the specified group or
        /// in a different one.</returns>
        /// <remarks>
        /// An item that is added becomes the last item of the group. If the group is not in the set then the key that is stored is created from the alternate
        /// key by the <see cref="Comparer"/>, and only if the item is added. If the item is already in the set then no changes are made to the set.
        /// </remarks>
        public bool TryAdd(TAlternateKey key, TItem item) => TryAdd(key, item, out _);

        /// <summary>
        /// Attempts to add the specified item to the group with the specified alternate key, and gets the key of the group that the item is in when the method
        /// returns.
        /// </summary>
        /// <param name="key">The alternate key of the group that the item is added to.</param>
        /// <param name="item">The item to add.</param>
        /// <param name="actualKey">When this method returns, contains the key that the set holds for the group that the item is in. If the item was added, it
        /// is the key of the group that was already in the set, or the key that the <see cref="Comparer"/> created from the alternate key if the group is
        /// new. Otherwise, it is the key of the group that the item was already in, which may be the specified group or a different one.</param>
        /// <returns><see langword="true"/> if the item was added, or <see langword="false"/> if the set already contained the item, in the specified group or
        /// in a different one.</returns>
        /// <remarks>
        /// An item that is added becomes the last item of the group. If the group is not in the set then the key that is stored is created from the alternate
        /// key by the <see cref="Comparer"/>, and only if the item is added. If the item is already in the set then no changes are made to the set.
        /// </remarks>
        public bool TryAdd(TAlternateKey key, TItem item, out TKey actualKey)
        {
            var set = _set;
            var comparer = Comparer;
            int version = set._version;
            int itemIndex = set.FindItem(item, out int itemHashCode);

            if (itemIndex >= 0)
            {
                actualKey = set.GetKeyOfItemAt(version, itemIndex);
                return false;
            }

            int groupIndex = set.FindGroup(key, comparer, out int groupHashCode);

            // The group index is only right if the lookups did not change the set.
            set.ThrowIfChangedSince(version);
            actualKey = groupIndex >= 0 ? set._groupEntries[groupIndex].Key : comparer.Create(key);
            set.InsertItem(version, groupIndex, actualKey, groupHashCode, item, itemHashCode);
            return true;
        }

        /// <summary>
        /// Attempts to get the group with the specified alternate key.
        /// </summary>
        /// <param name="key">The alternate key of the group to get.</param>
        /// <param name="group">When this method returns, contains the group with the specified key if the set has one; otherwise, the default value, which
        /// is a group with no items that belongs to no set.</param>
        /// <returns><see langword="true"/> if the set has a group with the specified key, otherwise <see langword="false"/>.</returns>
        public bool TryGetGroup(TAlternateKey key, out Group group)
        {
            var set = _set;
            int groupIndex = set.FindGroup(key, Comparer, out _);

            if (groupIndex < 0)
            {
                group = default;
                return false;
            }

            group = new Group(set, set._groupEntries[groupIndex].Key);
            return true;
        }

        /// <summary>
        /// Determines whether the set contains a group with the specified alternate key, and gets the key that the set holds for it.
        /// </summary>
        /// <param name="key">The alternate key to look up.</param>
        /// <param name="actualKey">When this method returns, contains the key of the group in the set if it was found; otherwise, the default value for
        /// <typeparamref name="TKey"/>.</param>
        /// <returns><see langword="true"/> if the set contains a group with the specified key, otherwise <see langword="false"/>.</returns>
        public bool ContainsKey(TAlternateKey key, [MaybeNullWhen(false)] out TKey actualKey)
        {
            var set = _set;
            int groupIndex = set.FindGroup(key, Comparer, out _);

            if (groupIndex < 0)
            {
                actualKey = default;
                return false;
            }

            actualKey = set._groupEntries[groupIndex].Key;
            return true;
        }
    }

    /// <summary>
    /// Provides an alternate lookup that can be used to perform operations on a <see cref="GroupedSet{TKey, TItem}"/> using <typeparamref
    /// name="TAlternateItem"/> instead of <typeparamref name="TItem"/>.
    /// </summary>
    /// <remarks>
    /// An item is created from an alternate item by the <see cref="Comparer"/> only when it is added to the set. Everything else allocates no memory.
    /// </remarks>
    public readonly struct AlternateItemLookup<TAlternateItem> where TAlternateItem : notnull, allows ref struct
    {
        private readonly GroupedSet<TKey, TItem> _set;

        internal AlternateItemLookup(GroupedSet<TKey, TItem> set)
        {
            _set = set;
        }

        /// <summary>
        /// Gets the equality comparer used to compare items in the alternate lookup.
        /// </summary>
        public IAlternateEqualityComparer<TAlternateItem, TItem> Comparer => Unsafe.As<IAlternateEqualityComparer<TAlternateItem, TItem>>(_set.ItemComparer);

        /// <summary>
        /// Gets the underlying set associated with this alternate lookup.
        /// </summary>
        public GroupedSet<TKey, TItem> Set => _set;

        /// <summary>
        /// Adds the specified alternate item to the group with the specified key.
        /// </summary>
        /// <param name="key">The key of the group that the item is added to.</param>
        /// <param name="item">The alternate item to add.</param>
        /// <returns><see langword="true"/> if the item was added, or <see langword="false"/> if the item is already in the specified group.</returns>
        /// <remarks>
        /// The item becomes the last item of the group. The item that is stored is created from the alternate item by the <see cref="Comparer"/>, and only if
        /// the item is added. If the item is already in the set then no changes are made to the set, and an item that is in a different group is an error:
        /// use <see cref="TryAdd(TKey, TAlternateItem)"/> to add an item that may be in a different group, or <see cref="AddOrMove(TKey, TAlternateItem)"/>
        /// to move it.
        /// </remarks>
        /// <exception cref="ArgumentException">The set already contains <paramref name="item"/> in a different group.</exception>
        public bool Add(TKey key, TAlternateItem item)
        {
            var set = _set;
            var comparer = Comparer;
            int version = set._version;

            int itemIndex = set.FindItem(item, comparer, out int itemHashCode);
            int groupIndex = set.FindGroup(key, out int groupHashCode);

            if (itemIndex >= 0)
            {
                set.ThrowIfInOtherGroup(version, itemIndex, groupIndex);
                return false;
            }

            set.InsertItem(version, groupIndex, key, groupHashCode, comparer.Create(item), itemHashCode);
            return true;
        }

        /// <summary>
        /// Puts the specified alternate item in the group with the specified key, adding the item if it is not in the set and moving it if it is in a
        /// different group.
        /// </summary>
        /// <param name="key">The key of the group that the item is in when the method returns.</param>
        /// <param name="item">The alternate item to add or move.</param>
        /// <remarks>
        /// The item that is stored is created from the alternate item by the <see cref="Comparer"/>, and only if the item is added.
        /// </remarks>
        public void AddOrMove(TKey key, TAlternateItem item)
        {
            var set = _set;
            var comparer = Comparer;
            int version = set._version;

            int itemIndex = set.FindItem(item, comparer, out int itemHashCode);
            int groupIndex = set.FindGroup(key, out int groupHashCode);

            if (itemIndex < 0)
                set.InsertItem(version, groupIndex, key, groupHashCode, comparer.Create(item), itemHashCode);
            else
                set.MoveItem(version, itemIndex, groupIndex, key, groupHashCode);
        }

        /// <summary>
        /// Determines whether the set contains the specified alternate item in the group with the specified key.
        /// </summary>
        /// <param name="key">The key of the group that the item is expected to be in.</param>
        /// <param name="item">The alternate item to locate.</param>
        /// <returns><see langword="true"/> if the set contains the specified item and it is in the group with the specified key, otherwise <see
        /// langword="false"/>.</returns>
        public bool Contains(TKey key, TAlternateItem item)
        {
            var set = _set;
            int itemIndex = set.FindItem(item, Comparer, out _);
            return itemIndex >= 0 && set.KeyEquals(set.GetKeyOfItemAt(itemIndex), key);
        }

        /// <summary>
        /// Determines whether the set contains the specified alternate item in any group.
        /// </summary>
        /// <param name="item">The alternate item to locate.</param>
        /// <returns><see langword="true"/> if the set contains the specified item, otherwise <see langword="false"/>.</returns>
        public bool ContainsItem(TAlternateItem item) => _set.FindItem(item, Comparer, out _) >= 0;

        /// <summary>
        /// Removes the specified alternate item from the set if it is in the group with the specified key.
        /// </summary>
        /// <param name="key">The key of the group that the item is expected to be in.</param>
        /// <param name="item">The alternate item to remove.</param>
        /// <returns><see langword="true"/> if the item was found in the group and removed, otherwise <see langword="false"/>.</returns>
        public bool Remove(TKey key, TAlternateItem item)
        {
            var set = _set;
            int version = set._version;
            int itemIndex = set.FindItemForRemoval(item, Comparer, out int previousIndex);

            if (itemIndex < 0 || !set.KeyEquals(set.GetKeyOfItemAt(version, itemIndex), key))
                return false;

            set.RemoveItemAt(version, itemIndex, previousIndex);
            return true;
        }

        /// <summary>
        /// Removes the specified alternate item from the set, whichever group it is in.
        /// </summary>
        /// <param name="item">The alternate item to remove.</param>
        /// <returns><see langword="true"/> if the item was found and removed, otherwise <see langword="false"/>.</returns>
        public bool RemoveItem(TAlternateItem item)
        {
            var set = _set;
            int version = set._version;
            int itemIndex = set.FindItemForRemoval(item, Comparer, out int previousIndex);

            if (itemIndex < 0)
                return false;

            set.RemoveItemAt(version, itemIndex, previousIndex);
            return true;
        }

        /// <summary>
        /// Removes the specified alternate item from the set, whichever group it is in, and gets the item that was removed and the key of the group that it
        /// was in.
        /// </summary>
        /// <param name="item">The alternate item to remove.</param>
        /// <param name="actualItem">When this method returns, contains the item that was removed if the item was found; otherwise, the default value for
        /// <typeparamref name="TItem"/>.</param>
        /// <param name="key">When this method returns, contains the key of the group that the item was in if the item was found; otherwise, the default
        /// value for <typeparamref name="TKey"/>.</param>
        /// <returns><see langword="true"/> if the item was found and removed, otherwise <see langword="false"/>.</returns>
        public bool RemoveItem(TAlternateItem item, [MaybeNullWhen(false)] out TItem actualItem, [MaybeNullWhen(false)] out TKey key)
        {
            var set = _set;
            int version = set._version;
            int itemIndex = set.FindItemForRemoval(item, Comparer, out int previousIndex);

            if (itemIndex < 0)
            {
                actualItem = default;
                key = default;
                return false;
            }

            // The item index is only right if the lookup did not change the set.
            set.ThrowIfChangedSince(version);
            ref var entry = ref set._itemEntries[itemIndex];
            actualItem = entry.Item;
            key = set._groupEntries[entry.Group].Key;

            set.RemoveItemAt(version, itemIndex, previousIndex);
            return true;
        }

        /// <summary>
        /// Attempts to add the specified alternate item to the group with the specified key.
        /// </summary>
        /// <param name="key">The key of the group that the item is added to.</param>
        /// <param name="item">The alternate item to add.</param>
        /// <returns><see langword="true"/> if the item was added, or <see langword="false"/> if the set already contained the item, in the specified group or
        /// in a different one.</returns>
        /// <remarks>
        /// An item that is added becomes the last item of the group. The item that is stored is created from the alternate item by the <see
        /// cref="Comparer"/>, and only if the item is added. If the item is already in the set then no changes are made to the set.
        /// </remarks>
        public bool TryAdd(TKey key, TAlternateItem item) => TryAdd(key, item, out _);

        /// <summary>
        /// Attempts to add the specified alternate item to the group with the specified key, and gets the key of the group that the item is in when the
        /// method returns.
        /// </summary>
        /// <param name="key">The key of the group that the item is added to.</param>
        /// <param name="item">The alternate item to add.</param>
        /// <param name="actualKey">When this method returns, contains the key that the set holds for the group that the item is in. If the item was added, it
        /// is the key of the group that was already in the set, which can be a different instance from <paramref name="key"/> that the key comparer
        /// considers equal, or <paramref name="key"/> if the group is new. Otherwise, it is the key of the group that the item was already in, which may be
        /// the specified group or a different one.</param>
        /// <returns><see langword="true"/> if the item was added, or <see langword="false"/> if the set already contained the item, in the specified group or
        /// in a different one.</returns>
        /// <remarks>
        /// An item that is added becomes the last item of the group. The item that is stored is created from the alternate item by the <see
        /// cref="Comparer"/>, and only if the item is added. If the item is already in the set then no changes are made to the set.
        /// </remarks>
        public bool TryAdd(TKey key, TAlternateItem item, out TKey actualKey)
        {
            var set = _set;
            var comparer = Comparer;
            int version = set._version;
            int itemIndex = set.FindItem(item, comparer, out int itemHashCode);

            if (itemIndex >= 0)
            {
                actualKey = set.GetKeyOfItemAt(version, itemIndex);
                return false;
            }

            int groupIndex = set.FindGroup(key, out int groupHashCode);
            groupIndex = set.InsertItem(version, groupIndex, key, groupHashCode, comparer.Create(item), itemHashCode);
            actualKey = set._groupEntries[groupIndex].Key;
            return true;
        }

        /// <summary>
        /// Attempts to get the key of the group that the specified alternate item is in.
        /// </summary>
        /// <param name="item">The alternate item to look up.</param>
        /// <param name="key">When this method returns, contains the key of the group that the item is in if the item was found; otherwise, the default value
        /// for <typeparamref name="TKey"/>.</param>
        /// <returns><see langword="true"/> if the set contains the specified item, otherwise <see langword="false"/>.</returns>
        public bool TryGetGroupKey(TAlternateItem item, [MaybeNullWhen(false)] out TKey key)
        {
            var set = _set;
            int itemIndex = set.FindItem(item, Comparer, out _);

            if (itemIndex < 0)
            {
                key = default;
                return false;
            }

            key = set.GetKeyOfItemAt(itemIndex);
            return true;
        }

        /// <summary>
        /// Searches the set for the specified alternate item and gets the equal item that the set holds.
        /// </summary>
        /// <param name="item">The alternate item to search for.</param>
        /// <param name="actualItem">When this method returns, contains the item in the set that is equal to <paramref name="item"/> if one was found;
        /// otherwise, the default value for <typeparamref name="TItem"/>.</param>
        /// <returns><see langword="true"/> if the set contains an item that is equal to the specified item, otherwise <see langword="false"/>.</returns>
        public bool TryGetItem(TAlternateItem item, [MaybeNullWhen(false)] out TItem actualItem)
        {
            var set = _set;
            int itemIndex = set.FindItem(item, Comparer, out _);

            if (itemIndex < 0)
            {
                actualItem = default;
                return false;
            }

            actualItem = set._itemEntries[itemIndex].Item;
            return true;
        }
    }
}

#endif
