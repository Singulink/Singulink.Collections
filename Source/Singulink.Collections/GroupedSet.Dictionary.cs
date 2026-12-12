using System.Diagnostics.CodeAnalysis;

namespace Singulink.Collections;

/// <content>
/// Contains the collection dictionary interface implementations of GroupedSet.
/// </content>
partial class GroupedSet<TKey, TItem>
{
    private CachingGroupCollection? _cachingGroups;
    private ReadOnlyCachingGroupCollection? _readOnlyCachingGroups;

    /// <summary>
    /// Gets the collection of the groups of the set as read-only caching groups, which is what the read-only wrapper of the set gives as the value
    /// collections of the dictionary interfaces.
    /// </summary>
    internal IReadOnlyCollection<ReadOnlyCachingGroup> ReadOnlyCachingGroups => _readOnlyCachingGroups ??= new ReadOnlyCachingGroupCollection(this);

    private CachingGroupCollection CachingGroups => _cachingGroups ??= new CachingGroupCollection(this);

    /// <summary>
    /// Gets a new read-only caching group for the specified key, with the key that the set holds if the group is in the set.
    /// </summary>
    internal ReadOnlyCachingGroup GetReadOnlyCachingGroup(TKey key)
    {
        int groupIndex = FindGroup(key, out _);
        return new ReadOnlyCachingGroup(this, groupIndex >= 0 ? _groupEntries[groupIndex].Key : key, groupIndex);
    }

    /// <summary>
    /// Gets a new read-only caching group for the specified key if the set has a group with it.
    /// </summary>
    internal bool TryGetReadOnlyCachingGroup(TKey key, [MaybeNullWhen(false)] out ReadOnlyCachingGroup group)
    {
        int groupIndex = FindGroup(key, out _);
        group = groupIndex >= 0 ? new ReadOnlyCachingGroup(this, _groupEntries[groupIndex].Key, groupIndex) : null;
        return groupIndex >= 0;
    }

    private CachingGroup GetCachingGroup(TKey key)
    {
        int groupIndex = FindGroup(key, out _);
        return new CachingGroup(this, groupIndex >= 0 ? _groupEntries[groupIndex].Key : key, groupIndex);
    }

    private bool TryGetCachingGroup(TKey key, [MaybeNullWhen(false)] out CachingGroup group)
    {
        int groupIndex = FindGroup(key, out _);
        group = groupIndex >= 0 ? new CachingGroup(this, _groupEntries[groupIndex].Key, groupIndex) : null;
        return groupIndex >= 0;
    }

    #region Explicit Interface Implementations

    // The interfaces need a reference type for a value collection, so a group is given as a new caching group every time.

    /// <inheritdoc cref="this[TKey]"/>
    IKeyedSet<TKey, TItem> ISetDictionary<TKey, TItem>.this[TKey key] => GetCachingGroup(key);

    /// <inheritdoc cref="this[TKey]"/>
    IKeyedSet<TKey, TItem> ICollectionDictionary<TKey, TItem, IKeyedSet<TKey, TItem>>.this[TKey key] => GetCachingGroup(key);

    /// <inheritdoc cref="this[TKey]"/>
    IKeyedSet<TKey, TItem> IReadOnlyCollectionDictionary<TKey, TItem, IKeyedSet<TKey, TItem>>.this[TKey key] => GetCachingGroup(key);

    /// <inheritdoc cref="this[TKey]"/>
    IReadOnlyKeyedSet<TKey, TItem> IReadOnlyCollectionDictionary<TKey, TItem, IReadOnlyKeyedSet<TKey, TItem>>.this[TKey key] => GetCachingGroup(key);

    /// <inheritdoc cref="this[TKey]"/>
    IKeyedCollection<TKey, TItem> ICollectionDictionary<TKey, TItem>.this[TKey key] => GetCachingGroup(key);

    /// <inheritdoc cref="this[TKey]"/>
    IKeyedCollection<TKey, TItem> ICollectionDictionary<TKey, TItem, IKeyedCollection<TKey, TItem>>.this[TKey key] => GetCachingGroup(key);

    /// <inheritdoc cref="this[TKey]"/>
    IKeyedCollection<TKey, TItem> IReadOnlyCollectionDictionary<TKey, TItem, IKeyedCollection<TKey, TItem>>.this[TKey key] => GetCachingGroup(key);

    /// <inheritdoc cref="this[TKey]"/>
    IReadOnlyKeyedCollection<TKey, TItem> IReadOnlyCollectionDictionary<TKey, TItem, IReadOnlyKeyedCollection<TKey, TItem>>.this[TKey key]
    {
        get => GetCachingGroup(key);
    }

    /// <inheritdoc cref="Keys"/>
    IReadOnlyCollection<TKey> IReadOnlyCollectionDictionaryBase<TKey, TItem>.Keys => Keys;

    /// <inheritdoc cref="ItemCount"/>
    int IReadOnlyCollectionDictionaryBase<TKey, TItem>.ValueCount => _itemCount;

    /// <inheritdoc cref="Groups"/>
    IReadOnlyCollection<IKeyedSet<TKey, TItem>> ISetDictionary<TKey, TItem>.ValueCollections => CachingGroups;

    /// <inheritdoc cref="Groups"/>
    IReadOnlyCollection<IKeyedSet<TKey, TItem>> IReadOnlyCollectionDictionary<TKey, TItem, IKeyedSet<TKey, TItem>>.ValueCollections => CachingGroups;

    /// <inheritdoc cref="Groups"/>
    IReadOnlyCollection<IReadOnlyKeyedSet<TKey, TItem>> IReadOnlyCollectionDictionary<TKey, TItem, IReadOnlyKeyedSet<TKey, TItem>>.ValueCollections
    {
        get => CachingGroups;
    }

    /// <inheritdoc cref="Groups"/>
    IReadOnlyCollection<IKeyedCollection<TKey, TItem>> ICollectionDictionary<TKey, TItem>.ValueCollections => CachingGroups;

    /// <inheritdoc cref="Groups"/>
    IReadOnlyCollection<IKeyedCollection<TKey, TItem>> IReadOnlyCollectionDictionary<TKey, TItem, IKeyedCollection<TKey, TItem>>.ValueCollections
    {
        get => CachingGroups;
    }

    /// <inheritdoc cref="Groups"/>
    IReadOnlyCollection<IReadOnlyKeyedCollection<TKey, TItem>>
        IReadOnlyCollectionDictionary<TKey, TItem, IReadOnlyKeyedCollection<TKey, TItem>>.ValueCollections => CachingGroups;

    /// <inheritdoc cref="Items"/>
    IReadOnlyCollection<TItem> IReadOnlyCollectionDictionaryBase<TKey, TItem>.Values => Items;

    /// <inheritdoc cref="Add(TKey, TItem)"/>
    void ICollectionDictionary<TKey, TItem, IKeyedSet<TKey, TItem>>.Add(TKey key, TItem value) => Add(key, value);

    /// <inheritdoc cref="Add(TKey, TItem)"/>
    void ICollectionDictionary<TKey, TItem, IKeyedCollection<TKey, TItem>>.Add(TKey key, TItem value) => Add(key, value);

    /// <inheritdoc cref="RemoveGroup(TKey)"/>
    bool ICollectionDictionary<TKey, TItem, IKeyedSet<TKey, TItem>>.Clear(TKey key) => RemoveGroup(key);

    /// <inheritdoc cref="RemoveGroup(TKey)"/>
    bool ICollectionDictionary<TKey, TItem, IKeyedCollection<TKey, TItem>>.Clear(TKey key) => RemoveGroup(key);

    /// <inheritdoc cref="ContainsItem(TItem)"/>
    bool IReadOnlyCollectionDictionaryBase<TKey, TItem>.ContainsValue(TItem value) => ContainsItem(value);

    /// <inheritdoc cref="GetItemCount(TKey)"/>
    int IReadOnlyCollectionDictionaryBase<TKey, TItem>.GetValueCount(TKey key) => GetItemCount(key);

    /// <inheritdoc/>
    bool ISetDictionary<TKey, TItem>.TryGetValues(TKey key, [MaybeNullWhen(false)] out IKeyedSet<TKey, TItem> valueCollection)
    {
        bool result = TryGetCachingGroup(key, out var group);
        valueCollection = group;
        return result;
    }

    /// <inheritdoc/>
    bool IReadOnlyCollectionDictionary<TKey, TItem, IKeyedSet<TKey, TItem>>.TryGetValues(
        TKey key, [MaybeNullWhen(false)] out IKeyedSet<TKey, TItem> valueCollection)
    {
        bool result = TryGetCachingGroup(key, out var group);
        valueCollection = group;
        return result;
    }

    /// <inheritdoc/>
    bool IReadOnlyCollectionDictionary<TKey, TItem, IReadOnlyKeyedSet<TKey, TItem>>.TryGetValues(
        TKey key, [MaybeNullWhen(false)] out IReadOnlyKeyedSet<TKey, TItem> valueCollection)
    {
        bool result = TryGetCachingGroup(key, out var group);
        valueCollection = group;
        return result;
    }

    /// <inheritdoc/>
    bool ICollectionDictionary<TKey, TItem>.TryGetValues(TKey key, [MaybeNullWhen(false)] out IKeyedCollection<TKey, TItem> valueCollection)
    {
        bool result = TryGetCachingGroup(key, out var group);
        valueCollection = group;
        return result;
    }

    /// <inheritdoc/>
    bool IReadOnlyCollectionDictionary<TKey, TItem, IKeyedCollection<TKey, TItem>>.TryGetValues(
        TKey key, [MaybeNullWhen(false)] out IKeyedCollection<TKey, TItem> valueCollection)
    {
        bool result = TryGetCachingGroup(key, out var group);
        valueCollection = group;
        return result;
    }

    /// <inheritdoc/>
    bool IReadOnlyCollectionDictionary<TKey, TItem, IReadOnlyKeyedCollection<TKey, TItem>>.TryGetValues(
        TKey key, [MaybeNullWhen(false)] out IReadOnlyKeyedCollection<TKey, TItem> valueCollection)
    {
        bool result = TryGetCachingGroup(key, out var group);
        valueCollection = group;
        return result;
    }

    #endregion

    /// <summary>
    /// The groups of the set as caching groups, which is the collection of value collections that the set gives through every dictionary interface. A
    /// caching group is created for each group every time the collection is enumerated.
    /// </summary>
    private sealed partial class CachingGroupCollection : IReadOnlyCollection<CachingGroup>
    {
        private readonly GroupedSet<TKey, TItem> _set;

        public CachingGroupCollection(GroupedSet<TKey, TItem> set)
        {
            _set = set;
        }

        public int Count => _set._groupCount;

        // The version is read here and not in the iterator, which only starts to run with the first call to MoveNext.
        public IEnumerator<CachingGroup> GetEnumerator() => Enumerate(_set, _set._version);

        private static IEnumerator<CachingGroup> Enumerate(GroupedSet<TKey, TItem> set, int version)
        {
            for (int i = 0; i < set._groupEntryCount; i++)
            {
                Throw.IfEnumerationCollectionChanged(version, set._version);

                if (set._groupEntries[i].Count != 0)
                    yield return new CachingGroup(set, set._groupEntries[i].Key, i);
            }

            Throw.IfEnumerationCollectionChanged(version, set._version);
        }

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }

    /// <summary>
    /// The groups of the set as read-only caching groups, which is the collection of value collections that the read-only wrapper of the set gives through
    /// every dictionary interface. A caching group is created for each group every time the collection is enumerated.
    /// </summary>
    private sealed partial class ReadOnlyCachingGroupCollection : IReadOnlyCollection<ReadOnlyCachingGroup>
    {
        private readonly GroupedSet<TKey, TItem> _set;

        public ReadOnlyCachingGroupCollection(GroupedSet<TKey, TItem> set)
        {
            _set = set;
        }

        public int Count => _set._groupCount;

        // The version is read here and not in the iterator, which only starts to run with the first call to MoveNext.
        public IEnumerator<ReadOnlyCachingGroup> GetEnumerator() => Enumerate(_set, _set._version);

        private static IEnumerator<ReadOnlyCachingGroup> Enumerate(GroupedSet<TKey, TItem> set, int version)
        {
            for (int i = 0; i < set._groupEntryCount; i++)
            {
                Throw.IfEnumerationCollectionChanged(version, set._version);

                if (set._groupEntries[i].Count != 0)
                    yield return new ReadOnlyCachingGroup(set, set._groupEntries[i].Key, i);
            }

            Throw.IfEnumerationCollectionChanged(version, set._version);
        }

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
