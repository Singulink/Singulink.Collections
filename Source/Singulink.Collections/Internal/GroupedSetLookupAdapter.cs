namespace Singulink.Collections.Internal;

/// <summary>
/// A live <see cref="ILookup{TKey, TElement}"/> view over a grouped set. The groupings that it gives are read-only caching groups of the set.
/// </summary>
internal sealed partial class GroupedSetLookupAdapter<TKey, TItem> : ILookup<TKey, TItem>
    where TKey : notnull
    where TItem : notnull
{
    private readonly GroupedSet<TKey, TItem> _set;

    public GroupedSetLookupAdapter(GroupedSet<TKey, TItem> set)
    {
        _set = set;
    }

    public int Count => _set.Count;

    // The group of a key that is not in the set has no items, which is what a lookup gives for a key it does not have.
    public IEnumerable<TItem> this[TKey key] => _set.GetReadOnlyCachingGroup(key);

    public bool Contains(TKey key) => _set.ContainsKey(key);

    public IEnumerator<IGrouping<TKey, TItem>> GetEnumerator() => _set.ReadOnlyCachingGroups.GetEnumerator();

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
}
