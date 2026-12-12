using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;

namespace Singulink.Collections;

/// <summary>
/// Provides a read-only wrapper around a <see cref="GroupedSet{TKey, TItem}"/>.
/// </summary>
/// <typeparam name="TKey">The type of the keys of the groups.</typeparam>
/// <typeparam name="TItem">The type of the items in the groups.</typeparam>
/// <remarks>
/// <para>
/// The wrapper always reflects the current contents of the grouped set that it wraps. It has no members that change the grouped set, and neither has
/// anything that it gives: its groups are read-only groups, and its key, group and item collections are read-only. <see cref="Count"/> is the number of
/// groups and <see cref="ItemCount"/> the number of items in all of them.</para>
/// <para>
/// Like the grouped set, the wrapper does not implement <see cref="IEnumerable{T}"/>. <c>foreach</c> over it gives its groups, but to use LINQ or anything
/// else that takes a sequence, use <see cref="Groups"/>, <see cref="Keys"/> or <see cref="Items"/>. Those implement the collection interfaces, so LINQ gets
/// their count without enumerating them and copies them to arrays and lists of the right size, which it could not do for the wrapper itself.</para>
/// <para>
/// The wrapper implements <see cref="IReadOnlySetDictionary{TKey, TValue}"/> and <see cref="IReadOnlyCollectionDictionary{TKey, TValue}"/>, with its
/// groups as the value collections and its items as the values. Those interfaces need a reference type for a value collection, so through them a group
/// is a <see cref="GroupedSet{TKey, TItem}.ReadOnlyCachingGroup"/>, which is created each time one is asked for.</para>
/// <para>
/// Getting a group, looking up and enumerating through the members of the wrapper itself allocate no memory.</para>
/// </remarks>
[DebuggerDisplay("Count = {Count}, ItemCount = {ItemCount}")]
[SuppressMessage("StyleCop.CSharp.NamingRules", "SA1315:Parameters should match inherited", Justification = "The values of a grouped set are items")]
public sealed class ReadOnlyGroupedSet<TKey, TItem> : IReadOnlySetDictionary<TKey, TItem>, IReadOnlyCollectionDictionary<TKey, TItem>
    where TKey : notnull
    where TItem : notnull
{
    /// <summary>
    /// Gets an empty read-only grouped set.
    /// </summary>
    public static ReadOnlyGroupedSet<TKey, TItem> Empty { get; } = new ReadOnlyGroupedSet<TKey, TItem>(new GroupedSet<TKey, TItem>());

    private readonly GroupedSet<TKey, TItem> _set;
    private GroupedSet<TKey, TItem>.ReadOnlyGroupCollection? _groups;

    /// <summary>
    /// Initializes a new instance of the <see cref="ReadOnlyGroupedSet{TKey, TItem}"/> class.
    /// </summary>
    /// <param name="set">The grouped set to wrap.</param>
    public ReadOnlyGroupedSet(GroupedSet<TKey, TItem> set)
    {
        _set = set;
    }

    /// <summary>
    /// Gets the group with the specified key. If the key is not found then a group with no items is returned, which gets the items of the group once it is
    /// added.
    /// </summary>
    /// <param name="key">The key of the group to get.</param>
    /// <remarks>
    /// The returned group is a read-only view of the set and not a copy of the items: it always has the items that the group has at that moment. Its <see
    /// cref="GroupedSet{TKey, TItem}.ReadOnlyGroup.Key"/> is the key that the set holds if the group is in the set, and <paramref name="key"/> otherwise,
    /// and it keeps that key for as long as it is held. Getting it allocates no memory.
    /// </remarks>
    public GroupedSet<TKey, TItem>.ReadOnlyGroup this[TKey key] => new(_set[key]);

    /// <inheritdoc cref="GroupedSet{TKey, TItem}.Count"/>
    public int Count => _set.Count;

    /// <summary>
    /// Gets a collection containing the groups in the set.
    /// </summary>
    /// <remarks>
    /// Enumerating the collection gives the <see cref="GroupedSet{TKey, TItem}.ReadOnlyGroup"/> of each key. The groups come in no particular order and
    /// the items of each group in the order they were added to it. Enumerating the collection allocates no memory.
    /// </remarks>
    public GroupedSet<TKey, TItem>.ReadOnlyGroupCollection Groups => _groups ??= new GroupedSet<TKey, TItem>.ReadOnlyGroupCollection(_set);

    /// <inheritdoc cref="GroupedSet{TKey, TItem}.ItemComparer"/>
    public IEqualityComparer<TItem> ItemComparer => _set.ItemComparer;

    /// <inheritdoc cref="GroupedSet{TKey, TItem}.ItemCount"/>
    public int ItemCount => _set.ItemCount;

    /// <inheritdoc cref="GroupedSet{TKey, TItem}.Items"/>
    public GroupedSet<TKey, TItem>.ItemCollection Items => _set.Items;

    /// <inheritdoc cref="GroupedSet{TKey, TItem}.KeyComparer"/>
    public IEqualityComparer<TKey> KeyComparer => _set.KeyComparer;

    /// <inheritdoc cref="GroupedSet{TKey, TItem}.Keys"/>
    public GroupedSet<TKey, TItem>.KeyCollection Keys => _set.Keys;

    /// <summary>
    /// Gets the grouped set that this instance wraps.
    /// </summary>
    internal GroupedSet<TKey, TItem> Set => _set;

    /// <inheritdoc cref="GroupedSet{TKey, TItem}.Contains(TKey, TItem)"/>
    public bool Contains(TKey key, TItem item) => _set.Contains(key, item);

    /// <inheritdoc cref="GroupedSet{TKey, TItem}.ContainsItem(TItem)"/>
    public bool ContainsItem(TItem item) => _set.ContainsItem(item);

    /// <inheritdoc cref="GroupedSet{TKey, TItem}.ContainsKey(TKey)"/>
    public bool ContainsKey(TKey key) => _set.ContainsKey(key);

    /// <inheritdoc cref="GroupedSet{TKey, TItem}.GetItemCount(TKey)"/>
    public int GetItemCount(TKey key) => _set.GetItemCount(key);

    /// <inheritdoc cref="GroupedSet{TKey, TItem}.ToLookup"/>
    public ILookup<TKey, TItem> ToLookup() => _set.ToLookup();

    /// <summary>
    /// Attempts to get the group with the specified key.
    /// </summary>
    /// <param name="key">The key of the group to get.</param>
    /// <param name="group">When this method returns, contains the group with the specified key if the set has one; otherwise, the default value, which is a
    /// group with no items that belongs to no set.</param>
    /// <returns><see langword="true"/> if the set has a group with the specified key, otherwise <see langword="false"/>.</returns>
    /// <remarks>
    /// The group is the same read-only view as the indexer gives for the key. Getting it allocates no memory.
    /// </remarks>
    public bool TryGetGroup(TKey key, out GroupedSet<TKey, TItem>.ReadOnlyGroup group)
    {
        bool found = _set.TryGetGroup(key, out var foundGroup);
        group = new GroupedSet<TKey, TItem>.ReadOnlyGroup(foundGroup);
        return found;
    }

    /// <inheritdoc cref="GroupedSet{TKey, TItem}.TryGetGroupKey(TItem, out TKey)"/>
    public bool TryGetGroupKey(TItem item, [MaybeNullWhen(false)] out TKey key) => _set.TryGetGroupKey(item, out key);

    /// <summary>
    /// Returns an enumerator that iterates through the groups in the set, as enumerating <see cref="Groups"/> does.
    /// </summary>
    /// <remarks>
    /// This is what <c>foreach</c> over the wrapper uses. The groups come in no particular order, and enumerating them allocates no memory.
    /// </remarks>
    public GroupedSet<TKey, TItem>.ReadOnlyGroupCollection.Enumerator GetEnumerator() => new(_set);

    #region Explicit Interface Implementations

    // The interfaces need a reference type for a value collection, so a group is given as a new read-only caching group every time.

    /// <inheritdoc cref="this[TKey]"/>
    IReadOnlyKeyedSet<TKey, TItem> IReadOnlyCollectionDictionary<TKey, TItem, IReadOnlyKeyedSet<TKey, TItem>>.this[TKey key]
    {
        get => _set.GetReadOnlyCachingGroup(key);
    }

    /// <inheritdoc cref="this[TKey]"/>
    IReadOnlyKeyedCollection<TKey, TItem> IReadOnlyCollectionDictionary<TKey, TItem, IReadOnlyKeyedCollection<TKey, TItem>>.this[TKey key]
    {
        get => _set.GetReadOnlyCachingGroup(key);
    }

    /// <inheritdoc cref="Keys"/>
    IReadOnlyCollection<TKey> IReadOnlyCollectionDictionaryBase<TKey, TItem>.Keys => _set.Keys;

    /// <inheritdoc cref="ItemCount"/>
    int IReadOnlyCollectionDictionaryBase<TKey, TItem>.ValueCount => _set.ItemCount;

    /// <inheritdoc cref="Groups"/>
    IReadOnlyCollection<IReadOnlyKeyedSet<TKey, TItem>> IReadOnlyCollectionDictionary<TKey, TItem, IReadOnlyKeyedSet<TKey, TItem>>.ValueCollections
    {
        get => _set.ReadOnlyCachingGroups;
    }

    /// <inheritdoc cref="Groups"/>
    IReadOnlyCollection<IReadOnlyKeyedCollection<TKey, TItem>>
        IReadOnlyCollectionDictionary<TKey, TItem, IReadOnlyKeyedCollection<TKey, TItem>>.ValueCollections => _set.ReadOnlyCachingGroups;

    /// <inheritdoc cref="Items"/>
    IReadOnlyCollection<TItem> IReadOnlyCollectionDictionaryBase<TKey, TItem>.Values => _set.Items;

    /// <inheritdoc cref="ContainsItem(TItem)"/>
    bool IReadOnlyCollectionDictionaryBase<TKey, TItem>.ContainsValue(TItem value) => _set.ContainsItem(value);

    /// <inheritdoc cref="GetItemCount(TKey)"/>
    int IReadOnlyCollectionDictionaryBase<TKey, TItem>.GetValueCount(TKey key) => _set.GetItemCount(key);

    /// <inheritdoc/>
    bool IReadOnlyCollectionDictionary<TKey, TItem, IReadOnlyKeyedSet<TKey, TItem>>.TryGetValues(
        TKey key, [MaybeNullWhen(false)] out IReadOnlyKeyedSet<TKey, TItem> valueCollection)
    {
        bool result = _set.TryGetReadOnlyCachingGroup(key, out var group);
        valueCollection = group;
        return result;
    }

    /// <inheritdoc/>
    bool IReadOnlyCollectionDictionary<TKey, TItem, IReadOnlyKeyedCollection<TKey, TItem>>.TryGetValues(
        TKey key, [MaybeNullWhen(false)] out IReadOnlyKeyedCollection<TKey, TItem> valueCollection)
    {
        bool result = _set.TryGetReadOnlyCachingGroup(key, out var group);
        valueCollection = group;
        return result;
    }

    #endregion
}
