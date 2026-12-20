using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;

namespace Singulink.Collections;

/// <summary>
/// Represents a collection of groups of unique items, in which every item belongs to exactly one group, with fast lookup of the group of an item and of the
/// items of a group.
/// </summary>
/// <typeparam name="TKey">The type of the keys of the groups.</typeparam>
/// <typeparam name="TItem">The type of the items in the groups.</typeparam>
/// <remarks>
/// <para>
/// A group is a key together with its items. A group is part of the set for as long as it has items: it is added with its first item and removed with its
/// last. The items of a group are kept in the order they were added to it. An item is unique in the whole set and not only in its group, which is what
/// gives the group of an item.</para>
/// <para>
/// <see cref="Count"/> is the number of groups and <see cref="ItemCount"/> the number of items in all of them. The indexer gives the <see cref="Group"/>
/// of a key, which is a live view of the items of that group: items can be added to and removed from the group through it as well as through the
/// set.</para>
/// <para>
/// The set does not implement <see cref="IEnumerable{T}"/>. <c>foreach</c> over the set gives its groups, but to use LINQ or anything else that takes a
/// sequence, use <see cref="Groups"/>, <see cref="Keys"/> or <see cref="Items"/>. Those implement the collection interfaces, so LINQ gets their count
/// without enumerating them and copies them to arrays and lists of the right size, which it could not do for the set itself.</para>
/// <para>
/// Each item is stored once, in a hash table whose entries also link the items of a group to each other, so the set has no collection object per group.
/// Adding an item, removing an item, getting the group of an item and getting the items of a group take constant time on average, and removing a group takes
/// time in proportion to the number of its items. Once the set has grown to the capacity it needs, adding, removing, looking up and enumerating allocate no
/// memory.</para>
/// <para>
/// The set implements <see cref="ISetDictionary{TKey, TValue}"/> and <see cref="ICollectionDictionary{TKey, TValue}"/>, with its groups as the value
/// collections and its items as the values. Those interfaces need a reference type for a value collection, so through them a group is a <see
/// cref="CachingGroup"/>, which is created each time one is asked for. To add and remove items through the interfaces without that, use their <see
/// cref="ISetDictionary{TKey, TValue}.Add(TKey, TValue)"/> and <see cref="ICollectionDictionary{TKey, TValue, TValueCollection}.Remove(TKey, TValue)"/>
/// members.</para>
/// <para>
/// Changing the set invalidates the enumerators of its groups, of its key, group and item collections and of the items of every group, and so does
/// changing its capacity. Instances are not thread-safe: a set can be read from several threads at once only while nothing changes it.</para>
/// </remarks>
[DebuggerDisplay("Count = {Count}, ItemCount = {ItemCount}")]
[SuppressMessage("StyleCop.CSharp.NamingRules", "SA1315:Parameters should match inherited", Justification = "The values of a grouped set are items")]
public sealed partial class GroupedSet<TKey, TItem> : ISetDictionary<TKey, TItem>, ICollectionDictionary<TKey, TItem>
    where TKey : notnull
    where TItem : notnull
{
    private KeyCollection? _keys;
    private GroupCollection? _groups;
    private ItemCollection? _items;
    private ReadOnlyGroupedSet<TKey, TItem>? _readOnly;

    /// <summary>
    /// Initializes a new instance of the <see cref="GroupedSet{TKey, TItem}"/> class.
    /// </summary>
    public GroupedSet() : this(0, 0, null, null) { }

    /// <summary>
    /// Initializes a new instance of the <see cref="GroupedSet{TKey, TItem}"/> class with the specified initial capacities for groups and items.
    /// </summary>
    /// <param name="groupCapacity">The number of groups that the set can hold without growing. Must be at least zero.</param>
    /// <param name="itemCapacity">The number of items that the set can hold without growing, across all groups. Must be at least zero.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="groupCapacity"/> or <paramref name="itemCapacity"/> is less than zero.</exception>
    public GroupedSet(int groupCapacity, int itemCapacity) : this(groupCapacity, itemCapacity, null, null) { }

    /// <summary>
    /// Initializes a new instance of the <see cref="GroupedSet{TKey, TItem}"/> class that uses the specified key and item comparers.
    /// </summary>
    /// <param name="keyComparer">The comparer that determines equality of the keys, or <see langword="null"/> to use the default comparer.</param>
    /// <param name="itemComparer">The comparer that determines equality of the items, or <see langword="null"/> to use the default comparer.</param>
    public GroupedSet(IEqualityComparer<TKey>? keyComparer, IEqualityComparer<TItem>? itemComparer) : this(0, 0, keyComparer, itemComparer) { }

    /// <summary>
    /// Initializes a new instance of the <see cref="GroupedSet{TKey, TItem}"/> class with the specified initial capacities for groups and items, and uses
    /// the specified key and item comparers.
    /// </summary>
    /// <param name="groupCapacity">The number of groups that the set can hold without growing. Must be at least zero.</param>
    /// <param name="itemCapacity">The number of items that the set can hold without growing, across all groups. Must be at least zero.</param>
    /// <param name="keyComparer">The comparer that determines equality of the keys, or <see langword="null"/> to use the default comparer.</param>
    /// <param name="itemComparer">The comparer that determines equality of the items, or <see langword="null"/> to use the default comparer.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="groupCapacity"/> or <paramref name="itemCapacity"/> is less than zero.</exception>
    public GroupedSet(int groupCapacity, int itemCapacity, IEqualityComparer<TKey>? keyComparer, IEqualityComparer<TItem>? itemComparer)
    {
        if (groupCapacity < 0)
            Throw.ArgOutOfRange(nameof(groupCapacity));

        if (itemCapacity < 0)
            Throw.ArgOutOfRange(nameof(itemCapacity));

        _keyComparer = NormalizeComparer(keyComparer);
        _itemComparer = NormalizeComparer(itemComparer);

        _groupEntries = [];
        _groupBuckets = HashHelpers.EmptyBuckets;
        _groupShift = HashHelpers.EmptyShift;
        _groupFreeList = -1;

        _itemEntries = [];
        _itemBuckets = HashHelpers.EmptyBuckets;
        _itemShift = HashHelpers.EmptyShift;
        _itemFreeList = -1;

        if (groupCapacity > 0)
            ResizeGroups(groupCapacity);

        if (itemCapacity > 0)
            ResizeItems(itemCapacity);
    }

    /// <summary>
    /// Gets the group with the specified key. If the key is not found then a group with no items is returned, which gets the items of the group once it is
    /// added.
    /// </summary>
    /// <param name="key">The key of the group to get.</param>
    /// <remarks>
    /// The returned group is a view of the set and not a copy of the items: it always has the items that the group has at that moment, and items can be
    /// added to and removed from the group through it. Its <see cref="Group.Key"/> is the key that the set holds if the group is in the set, and <paramref
    /// name="key"/> otherwise, and it keeps that key for as long as it is held. Getting it allocates no memory.
    /// </remarks>
    public Group this[TKey key]
    {
        get {
            int groupIndex = FindGroup(key, out _);
            return new Group(this, groupIndex >= 0 ? _groupEntries[groupIndex].Key : key);
        }
    }

    /// <summary>
    /// Gets the number of groups in the set. The number of items in all the groups is <see cref="ItemCount"/>.
    /// </summary>
    public int Count => _groupCount;

    /// <summary>
    /// Gets the number of groups that the set can hold without growing.
    /// </summary>
    public int GroupCapacity => _groupEntries.Length;

    /// <summary>
    /// Gets a collection containing the groups in the set.
    /// </summary>
    /// <remarks>
    /// Enumerating the collection gives the <see cref="Group"/> of each key. The groups come in no particular order and the items of each group in the
    /// order they were added to it. Enumerating the collection allocates no memory.
    /// </remarks>
    public GroupCollection Groups => _groups ??= new GroupCollection(this);

    /// <summary>
    /// Gets the number of items that the set can hold without growing, across all groups.
    /// </summary>
    public int ItemCapacity => _itemEntries.Length;

    /// <summary>
    /// Gets the comparer that is used to determine equality of the items.
    /// </summary>
    public IEqualityComparer<TItem> ItemComparer => _itemComparer ?? EqualityComparer<TItem>.Default;

    /// <summary>
    /// Gets the total number of items in the set across all groups. The number of groups is <see cref="Count"/>.
    /// </summary>
    public int ItemCount => _itemCount;

    /// <summary>
    /// Gets a collection containing the items of all the groups in the set, which is a set since an item is in the set only once.
    /// </summary>
    /// <remarks>
    /// The items come in no particular order. Enumerating the collection allocates no memory.
    /// </remarks>
    public ItemCollection Items => _items ??= new ItemCollection(this);

    /// <summary>
    /// Gets the comparer that is used to determine equality of the keys.
    /// </summary>
    public IEqualityComparer<TKey> KeyComparer => _keyComparer ?? EqualityComparer<TKey>.Default;

    /// <summary>
    /// Gets a collection containing the keys of the groups in the set.
    /// </summary>
    /// <remarks>
    /// The keys come in no particular order. Enumerating the collection allocates no memory.
    /// </remarks>
    public KeyCollection Keys => _keys ??= new KeyCollection(this);

    /// <summary>
    /// Adds the specified item to the group with the specified key.
    /// </summary>
    /// <param name="key">The key of the group that the item is added to.</param>
    /// <param name="item">The item to add.</param>
    /// <returns><see langword="true"/> if the item was added, or <see langword="false"/> if the item is already in the specified group.</returns>
    /// <remarks>
    /// The item becomes the last item of the group, and the group is added to the set if it is not in it. If the item is already in the set then no changes
    /// are made to the set, and an item that is in a different group is an error: use <see cref="TryAdd(TKey, TItem)"/> to add an item that may be in a
    /// different group, or <see cref="AddOrMove(TKey, TItem)"/> to move it.
    /// </remarks>
    /// <exception cref="ArgumentException">The set already contains <paramref name="item"/> in a different group.</exception>
    public bool Add(TKey key, TItem item)
    {
        int version = _version;
        int itemIndex = FindItem(item, out int itemHashCode);
        int groupIndex = FindGroup(key, out int groupHashCode);

        if (itemIndex >= 0)
        {
            ThrowIfInOtherGroup(version, itemIndex, groupIndex);
            return false;
        }

        InsertItem(version, groupIndex, key, groupHashCode, item, itemHashCode);
        return true;
    }

    /// <summary>
    /// Puts the specified item in the group with the specified key, adding the item if it is not in the set and moving it if it is in a different group.
    /// </summary>
    /// <param name="key">The key of the group that the item is in when the method returns.</param>
    /// <param name="item">The item to add or move.</param>
    /// <remarks>
    /// An item that is added or moved becomes the last item of the group, and the group is added to the set if it is not in it. An item that is in the group
    /// already stays where it is, and no changes are made to the set. The group that a moved item was in is removed if that was its last item. A moved item
    /// stays the instance that the set holds, which can be a different instance from <paramref name="item"/> that the item comparer considers equal.
    /// </remarks>
    public void AddOrMove(TKey key, TItem item)
    {
        int version = _version;
        int itemIndex = FindItem(item, out int itemHashCode);
        int groupIndex = FindGroup(key, out int groupHashCode);

        if (itemIndex < 0)
            InsertItem(version, groupIndex, key, groupHashCode, item, itemHashCode);
        else
            MoveItem(version, itemIndex, groupIndex, key, groupHashCode);
    }

    /// <summary>
    /// Returns a read-only wrapper around the set, which always reflects the current contents of the set.
    /// </summary>
    /// <remarks>
    /// The same wrapper is returned every time. It is created the first time it is asked for.
    /// </remarks>
    public ReadOnlyGroupedSet<TKey, TItem> AsReadOnly() => _readOnly ??= new ReadOnlyGroupedSet<TKey, TItem>(this);

    /// <summary>
    /// Removes all groups and items from the set.
    /// </summary>
    /// <remarks>
    /// The capacities of the set stay as they are.
    /// </remarks>
    public void Clear() => ClearCore();

    /// <summary>
    /// Determines whether the set contains the specified item in the group with the specified key.
    /// </summary>
    /// <param name="key">The key of the group that the item is expected to be in.</param>
    /// <param name="item">The item to locate.</param>
    /// <returns><see langword="true"/> if the set contains the specified item and it is in the group with the specified key, otherwise <see
    /// langword="false"/>.</returns>
    public bool Contains(TKey key, TItem item)
    {
        int itemIndex = FindItem(item, out _);
        return itemIndex >= 0 && KeyEquals(GetKeyOfItemAt(itemIndex), key);
    }

    /// <summary>
    /// Determines whether the set contains the specified item in any group.
    /// </summary>
    /// <param name="item">The item to locate.</param>
    /// <returns><see langword="true"/> if the set contains the specified item, otherwise <see langword="false"/>.</returns>
    public bool ContainsItem(TItem item) => FindItem(item, out _) >= 0;

    /// <summary>
    /// Determines whether the set contains a group with the specified key.
    /// </summary>
    /// <param name="key">The key to locate.</param>
    /// <returns><see langword="true"/> if the set contains a group with the specified key, otherwise <see langword="false"/>.</returns>
    public bool ContainsKey(TKey key) => FindGroup(key, out _) >= 0;

    /// <summary>
    /// Ensures that the set can hold the specified numbers of groups and items without growing.
    /// </summary>
    /// <param name="groupCapacity">The number of groups that the set must be able to hold. Must be at least zero.</param>
    /// <param name="itemCapacity">The number of items that the set must be able to hold, across all groups. Must be at least zero.</param>
    /// <remarks>
    /// A capacity that the set already has is left as it is. The resulting capacities are available from <see cref="GroupCapacity"/> and <see
    /// cref="ItemCapacity"/>.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="groupCapacity"/> or <paramref name="itemCapacity"/> is less than zero.</exception>
    public void EnsureCapacity(int groupCapacity, int itemCapacity)
    {
        if (groupCapacity < 0)
            Throw.ArgOutOfRange(nameof(groupCapacity));

        if (itemCapacity < 0)
            Throw.ArgOutOfRange(nameof(itemCapacity));

        if (groupCapacity > _groupEntries.Length)
        {
            _version++;
            ResizeGroups(groupCapacity);
        }

        if (itemCapacity > _itemEntries.Length)
        {
            _version++;
            ResizeItems(itemCapacity);
        }

        DebugCheck();
    }

    /// <summary>
    /// Gets the number of items in the group with the specified key, or zero if the set has no group with that key.
    /// </summary>
    /// <param name="key">The key of the group whose items to count.</param>
    public int GetItemCount(TKey key) => GetItemCountAt(FindGroup(key, out _));

    /// <summary>
    /// Moves all the items of the group with one key to the group with another key.
    /// </summary>
    /// <param name="fromKey">The key of the group whose items are moved.</param>
    /// <param name="toKey">The key of the group that the items are moved to.</param>
    /// <returns>The number of items that were moved, which is zero if the set has no group with <paramref name="fromKey"/> or if the two keys are
    /// equal.</returns>
    /// <remarks>
    /// <para>
    /// If the set has no group with <paramref name="toKey"/> then the group takes that key, which becomes the key that the set holds for it, and its items
    /// keep their order. That takes the same time whatever the number of items. Otherwise the items are added to the end of the group with <paramref
    /// name="toKey"/> in the order they had, that group keeps the key that the set holds for it, and the group with <paramref name="fromKey"/> is removed,
    /// which takes time in proportion to the number of items moved. Either way no memory is allocated.</para>
    /// <para>
    /// If the two keys are equal by the key comparer then no changes are made to the set, and the key that the set holds for the group stays the instance
    /// that it is.</para>
    /// </remarks>
    public int MoveGroup(TKey fromKey, TKey toKey)
    {
        int version = _version;
        int fromIndex = FindGroup(fromKey, out _);

        if (fromIndex < 0)
            return 0;

        int toIndex = FindGroup(toKey, out int toHashCode);
        return MoveGroupAt(version, fromIndex, toIndex, toKey, toHashCode);
    }

    /// <summary>
    /// Removes the specified item from the set if it is in the group with the specified key.
    /// </summary>
    /// <param name="key">The key of the group that the item is expected to be in.</param>
    /// <param name="item">The item to remove.</param>
    /// <returns><see langword="true"/> if the item was found in the group and removed, otherwise <see langword="false"/>.</returns>
    /// <remarks>
    /// If the item is not in the set or is in a different group then no changes are made to the set. The group is removed with the item if it was the
    /// group's last item.
    /// </remarks>
    public bool Remove(TKey key, TItem item)
    {
        int version = _version;
        int itemIndex = FindItemForRemoval(item, out int previousIndex);

        if (itemIndex < 0 || !KeyEquals(GetKeyOfItemAt(version, itemIndex), key))
            return false;

        RemoveItemAt(version, itemIndex, previousIndex);
        return true;
    }

    /// <summary>
    /// Removes the group with the specified key and all of its items from the set.
    /// </summary>
    /// <param name="key">The key of the group to remove.</param>
    /// <returns><see langword="true"/> if the group was found and removed, otherwise <see langword="false"/>.</returns>
    /// <remarks>
    /// Only the items of the group are visited, so the time this takes is in proportion to their number and not to the size of the set.
    /// </remarks>
    public bool RemoveGroup(TKey key)
    {
        int version = _version;
        int groupIndex = FindGroup(key, out _);

        if (groupIndex < 0)
            return false;

        RemoveGroupAt(version, groupIndex);
        return true;
    }

    /// <summary>
    /// Removes the specified item from the set, whichever group it is in.
    /// </summary>
    /// <param name="item">The item to remove.</param>
    /// <returns><see langword="true"/> if the item was found and removed, otherwise <see langword="false"/>.</returns>
    /// <remarks>
    /// The group that the item is in is removed with the item if it was the group's last item.
    /// </remarks>
    public bool RemoveItem(TItem item)
    {
        int version = _version;
        int itemIndex = FindItemForRemoval(item, out int previousIndex);

        if (itemIndex < 0)
            return false;

        RemoveItemAt(version, itemIndex, previousIndex);
        return true;
    }

    /// <summary>
    /// Removes the specified item from the set, whichever group it is in, and gets the key of the group that it was in.
    /// </summary>
    /// <param name="item">The item to remove.</param>
    /// <param name="key">When this method returns, contains the key of the group that the item was in if the item was found; otherwise, the default value
    /// for <typeparamref name="TKey"/>.</param>
    /// <returns><see langword="true"/> if the item was found and removed, otherwise <see langword="false"/>.</returns>
    /// <remarks>
    /// The group that the item is in is removed with the item if it was the group's last item.
    /// </remarks>
    public bool RemoveItem(TItem item, [MaybeNullWhen(false)] out TKey key)
    {
        int version = _version;
        int itemIndex = FindItemForRemoval(item, out int previousIndex);

        if (itemIndex < 0)
        {
            key = default;
            return false;
        }

        key = GetKeyOfItemAt(version, itemIndex);
        RemoveItemAt(version, itemIndex, previousIndex);
        return true;
    }

    /// <summary>
    /// Creates a snapshot <see cref="ILookup{TKey, TElement}"/> by copying the current contents of the set using its <see cref="KeyComparer"/>. Subsequent
    /// changes to the set are not reflected in the returned lookup.
    /// </summary>
    public ILookup<TKey, TItem> ToLookup() => CreateLookup(KeyComparer);

    /// <summary>
    /// Sets the capacities of the set to the numbers of groups and items that it holds.
    /// </summary>
    /// <remarks>
    /// Removing items leaves unused entries between the ones in use, which are filled again as items are added. Trimming removes them and stores the items
    /// of each group next to each other, which also makes enumerating the items of a group faster after many items have been added and removed. A set
    /// that already has these capacities and no unused entries is left as it is.
    /// </remarks>
    public void TrimExcess() => TrimExcess(_groupCount, _itemCount);

    /// <summary>
    /// Sets the capacities of the set to the specified numbers of groups and items.
    /// </summary>
    /// <remarks>
    /// Unused entries between the ones in use are removed and the items of each group are stored next to each other. A set that already has these
    /// capacities and no unused entries is left as it is.
    /// </remarks>
    /// <param name="groupCapacity">The number of groups that the set can hold without growing. Must be at least <see cref="Count"/>.</param>
    /// <param name="itemCapacity">The number of items that the set can hold without growing, across all groups. Must be at least <see
    /// cref="ItemCount"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="groupCapacity"/> is less than the number of groups in the set, or <paramref
    /// name="itemCapacity"/> is less than the number of items in the set.</exception>
    public void TrimExcess(int groupCapacity, int itemCapacity)
    {
        if (groupCapacity < _groupCount)
            Throw.ArgOutOfRange(nameof(groupCapacity));

        if (itemCapacity < _itemCount)
            Throw.ArgOutOfRange(nameof(itemCapacity));

        Rebuild(groupCapacity, itemCapacity);
    }

    /// <summary>
    /// Attempts to add the specified item to the group with the specified key.
    /// </summary>
    /// <param name="key">The key of the group that the item is added to.</param>
    /// <param name="item">The item to add.</param>
    /// <returns><see langword="true"/> if the item was added, or <see langword="false"/> if the set already contained the item, in the specified group or in a
    /// different one.</returns>
    /// <remarks>
    /// An item that is added becomes the last item of the group, and the group is added to the set if it is not in it. If the item is already in the set
    /// then no changes are made to the set.
    /// </remarks>
    public bool TryAdd(TKey key, TItem item) => TryAdd(key, item, out _);

    /// <summary>
    /// Attempts to add the specified item to the group with the specified key, and gets the key of the group that the item is in when the method returns.
    /// </summary>
    /// <param name="key">The key of the group that the item is added to.</param>
    /// <param name="item">The item to add.</param>
    /// <param name="actualKey">When this method returns, contains the key that the set holds for the group that the item is in. If the item was added, it is
    /// the key of the group that was already in the set, which can be a different instance from <paramref name="key"/> that the key comparer considers
    /// equal, or <paramref name="key"/> if the group is new. Otherwise, it is the key of the group that the item was already in, which may be the specified
    /// group or a different one.</param>
    /// <returns><see langword="true"/> if the item was added, or <see langword="false"/> if the set already contained the item, in the specified group or in a
    /// different one.</returns>
    /// <remarks>
    /// An item that is added becomes the last item of the group, and the group is added to the set if it is not in it. If the item is already in the set
    /// then no changes are made to the set. Comparing <paramref name="actualKey"/> with <paramref name="key"/> tells whether an item that was already in
    /// the set is in the specified group, without a second lookup.
    /// </remarks>
    public bool TryAdd(TKey key, TItem item, out TKey actualKey)
    {
        int version = _version;
        int itemIndex = FindItem(item, out int itemHashCode);

        if (itemIndex >= 0)
        {
            actualKey = GetKeyOfItemAt(version, itemIndex);
            return false;
        }

        int groupIndex = FindGroup(key, out int groupHashCode);
        groupIndex = InsertItem(version, groupIndex, key, groupHashCode, item, itemHashCode);
        actualKey = _groupEntries[groupIndex].Key;
        return true;
    }

    /// <summary>
    /// Attempts to get the group with the specified key.
    /// </summary>
    /// <param name="key">The key of the group to get.</param>
    /// <param name="group">When this method returns, contains the group with the specified key if the set has one; otherwise, the default value, which is a
    /// group with no items that belongs to no set.</param>
    /// <returns><see langword="true"/> if the set has a group with the specified key, otherwise <see langword="false"/>.</returns>
    /// <remarks>
    /// The group is the same view as the indexer gives for the key. Getting it allocates no memory.
    /// </remarks>
    public bool TryGetGroup(TKey key, out Group group)
    {
        int groupIndex = FindGroup(key, out _);

        if (groupIndex < 0)
        {
            group = default;
            return false;
        }

        group = new Group(this, _groupEntries[groupIndex].Key);
        return true;
    }

    /// <summary>
    /// Attempts to get the key of the group that the specified item is in.
    /// </summary>
    /// <param name="item">The item to look up.</param>
    /// <param name="key">When this method returns, contains the key of the group that the item is in if the item was found; otherwise, the default value for
    /// <typeparamref name="TKey"/>.</param>
    /// <returns><see langword="true"/> if the set contains the specified item, otherwise <see langword="false"/>.</returns>
    public bool TryGetGroupKey(TItem item, [MaybeNullWhen(false)] out TKey key)
    {
        int itemIndex = FindItem(item, out _);

        if (itemIndex < 0)
        {
            key = default;
            return false;
        }

        key = GetKeyOfItemAt(itemIndex);
        return true;
    }

    /// <summary>
    /// Returns an enumerator that iterates through the groups in the set, as enumerating <see cref="Groups"/> does.
    /// </summary>
    /// <remarks>
    /// This is what <c>foreach</c> over the set uses. The groups come in no particular order, and enumerating them allocates no memory.
    /// </remarks>
    public GroupCollection.Enumerator GetEnumerator() => new(this);

    /// <summary>
    /// Creates a snapshot lookup of the set with the specified key comparer.
    /// </summary>
    internal ILookup<TKey, TItem> CreateLookup(IEqualityComparer<TKey>? keyComparer)
    {
        var lookup = new Internal.SnapshotLookup<TKey, TItem>(_groupCount, keyComparer);
        var entries = _groupEntries;

        for (int i = 0; i < _groupEntryCount; i++)
        {
            if (entries[i].Count != 0)
            {
                var items = new TItem[entries[i].Count];
                CopyGroupTo(i, items, 0);
                lookup.Add(entries[i].Key, items);
            }
        }

        return lookup;
    }

    /// <summary>
    /// Gets the number of items of the group at the specified index, or zero if the index is negative.
    /// </summary>
    private int GetItemCountAt(int groupIndex) => groupIndex >= 0 ? _groupEntries[groupIndex].Count : 0;

    /// <summary>
    /// Copies the items of the group at the specified index to an array in their order, or nothing if the index is negative.
    /// </summary>
    private void CopyGroupTo(int groupIndex, TItem[] array, int arrayIndex)
    {
        if (groupIndex < 0)
        {
            CollectionCopy.CheckParams(0, array, arrayIndex);
            return;
        }

        ref var groupEntry = ref _groupEntries[groupIndex];
        CollectionCopy.CheckParams(groupEntry.Count, array, arrayIndex);

        var entries = _itemEntries;
        int itemIndex = groupEntry.First;

        for (int remaining = groupEntry.Count; remaining > 0; remaining--)
        {
            ref var entry = ref entries[itemIndex];
            array[arrayIndex++] = entry.Item;
            itemIndex = entry.Next;
        }
    }
}
