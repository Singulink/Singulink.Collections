namespace Singulink.Collections.Internal;

/// <summary>
/// Snapshot <see cref="ILookup{TKey, TElement}"/> implementation built directly from pre-grouped key/value-collection pairs, avoiding
/// the per-element rehashing that <see cref="Enumerable.ToLookup{TSource, TKey}(IEnumerable{TSource}, Func{TSource, TKey})"/> performs.
/// </summary>
internal sealed partial class SnapshotLookup<TKey, TValue> : ILookup<TKey, TValue>
    where TKey : notnull
{
    private readonly Dictionary<TKey, Grouping> _groupings;

    public SnapshotLookup(IReadOnlyCollection<IReadOnlyKeyedCollection<TKey, TValue>> source, IEqualityComparer<TKey>? keyComparer = null)
    {
        _groupings = new Dictionary<TKey, Grouping>(source.Count, keyComparer);

        foreach (var c in source)
        {
            var values = new TValue[c.Count];
            int i = 0;

            foreach (var v in c)
                values[i++] = v;

            _groupings.Add(c.Key, new Grouping(c.Key, values));
        }
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="SnapshotLookup{TKey, TValue}"/> class with no groupings and room for the specified number of them, which
    /// are then given with <see cref="Add(TKey, TValue[])"/> before the lookup is handed out.
    /// </summary>
    public SnapshotLookup(int capacity, IEqualityComparer<TKey>? keyComparer)
    {
        _groupings = new Dictionary<TKey, Grouping>(capacity, keyComparer);
    }

    public int Count => _groupings.Count;

    public IEnumerable<TValue> this[TKey key] => _groupings.TryGetValue(key, out var g) ? g : Enumerable.Empty<TValue>();

    /// <summary>
    /// Adds a grouping with the specified key and values, which the lookup keeps without copying them.
    /// </summary>
    public void Add(TKey key, TValue[] values) => _groupings.Add(key, new Grouping(key, values));

    public bool Contains(TKey key) => _groupings.ContainsKey(key);

    public IEnumerator<IGrouping<TKey, TValue>> GetEnumerator()
    {
        foreach (var g in _groupings.Values)
            yield return g;
    }

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();

    private sealed partial class Grouping : IGrouping<TKey, TValue>
    {
        private readonly TValue[] _values;

        public Grouping(TKey key, TValue[] values)
        {
            Key = key;
            _values = values;
        }

        public TKey Key { get; }

        public IEnumerator<TValue> GetEnumerator() => ((IEnumerable<TValue>)_values).GetEnumerator();

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => _values.GetEnumerator();
    }
}
