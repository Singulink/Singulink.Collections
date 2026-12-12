using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;

namespace Singulink.Collections;

/// <summary>
/// Represents a collection of keys mapped to a hash set of unique values per key.
/// </summary>
/// <typeparam name="TKey">The type of the keys in the dictionary.</typeparam>
/// <typeparam name="TValue">The type of the values in the dictionary.</typeparam>
public partial class HashSetDictionary<TKey, TValue> :
    ISetDictionary<TKey, TValue>
    where TKey : notnull
{
    private readonly Dictionary<TKey, ValueSet> _lookup;
    private readonly IEqualityComparer<TValue>? _valueComparer;

    private KeyCollection? _keys;
    private ValueSetCollection? _valueSets;
    private ValueCollection? _values;
    private int _valueCount;
    private int _version;

    /// <summary>
    /// Initializes a new instance of the <see cref="HashSetDictionary{TKey, TValue}"/> class.
    /// </summary>
    public HashSetDictionary() : this(0, null, null) { }

    /// <summary>
    /// Initializes a new instance of the <see cref="HashSetDictionary{TKey, TValue}"/> class with the specified initial capacity for key/value set pairs.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="capacity"/> is less than <c>0</c>.</exception>
    public HashSetDictionary(int capacity) : this(capacity, null, null) { }

    /// <summary>
    /// Initializes a new instance of the <see cref="HashSetDictionary{TKey, TValue}"/> class that uses the specified key and value comparers.
    /// </summary>
    public HashSetDictionary(IEqualityComparer<TKey>? keyComparer = null, IEqualityComparer<TValue>? valueComparer = null) : this(0, keyComparer, valueComparer) { }

    /// <summary>
    /// Initializes a new instance of the <see cref="HashSetDictionary{TKey, TValue}"/> class with the specified initial capacity for key/value set pairs,
    /// and uses the specified key and value comparers.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="capacity"/> is less than <c>0</c>.</exception>
    public HashSetDictionary(int capacity, IEqualityComparer<TKey>? keyComparer = null, IEqualityComparer<TValue>? valueComparer = null)
    {
        _lookup = new(capacity, keyComparer);
        _valueComparer = valueComparer;
    }

    /// <summary>
    /// Gets the value set associated with the specified key. If the key is not found then a new value set is returned which can be used to add values to the
    /// key or to monitor when items are added to the key.
    /// </summary>
    /// <remarks>
    /// <para>Empty value sets, such as new sets returned using this indexer when the key is not found, are not part of the dictionary until items are added to
    /// them. When the value set becomes empty again, it is removed from the dictionary. Value sets stay synchronized with their dictionary to always reflect
    /// the values associated with their key inside the dictionary.</para>
    /// </remarks>
    public ValueSet this[TKey key]
    {
        get {
            if (_lookup.TryGetValue(key, out var valueSet))
            {
                DebugValid(valueSet);
                return valueSet;
            }

            return new ValueSet(this, key);
        }
    }

    /// <summary>
    /// Gets the number of keys and associated value sets in the dictionary.
    /// </summary>
    public int Count => _lookup.Count;

    /// <summary>
    /// Gets the comparer that is used to determine equality of the keys.
    /// </summary>
    public IEqualityComparer<TKey> KeyComparer => _lookup.Comparer;

    /// <inheritdoc cref="IReadOnlyCollectionDictionaryBase{TKey, TValue}.Keys"/>
    public KeyCollection Keys => _keys ??= new KeyCollection(this);

    /// <summary>
    /// Gets the comparer that is used to determine equality of the values.
    /// </summary>
    public IEqualityComparer<TValue> ValueComparer => _valueComparer ?? EqualityComparer<TValue>.Default;

    /// <inheritdoc cref="IReadOnlyCollectionDictionaryBase{TKey, TValue}.ValueCount"/>
    public int ValueCount => _valueCount;

    /// <summary>
    /// Gets a collection containing the value sets in the dictionary.
    /// </summary>
    public ValueSetCollection ValueSets => _valueSets ??= new ValueSetCollection(this);

    /// <inheritdoc cref="IReadOnlyCollectionDictionaryBase{TKey, TValue}.Values"/>
    public ValueCollection Values => _values ??= new ValueCollection(this);

    /// <summary>
    /// Adds the specified value to the value set associated with the specified key, which is added to the dictionary if it is not in it.
    /// </summary>
    /// <returns><see langword="true"/> if the value was added, or <see langword="false"/> if the value set of the key already contains it.</returns>
    public bool Add(TKey key, TValue value) => this[key].Add(value);

    /// <summary>
    /// Clears all keys and values from the dictionary and associated value sets.
    /// </summary>
    public void Clear()
    {
        _version++;

        if (_valueCount > 0)
        {
            foreach (var valueSet in _lookup.Values)
            {
                DebugValid(valueSet);
                valueSet.LastSet.Clear();
            }

            _lookup.Clear();
            _valueCount = 0;
        }

        DebugValueCount();
    }

    /// <summary>
    /// Clears the values in the set associated with the specified key and removes the key from the dictionary.
    /// </summary>
    public bool Clear(TKey key)
    {
        if (_lookup.TryGetValue(key, out var valueSet))
        {
            DebugValid(valueSet);
            var set = valueSet.LastSet;

            _version++;
            _valueCount -= set.Count;

            set.Clear();
            _lookup.Remove(key);

            DebugValueCount();
            return true;
        }

        return false;
    }

    /// <inheritdoc cref="IReadOnlyCollectionDictionaryBase{TKey, TValue}.Contains(TKey, TValue)"/>
    public bool Contains(TKey key, TValue value)
    {
        if (_lookup.TryGetValue(key, out var valueSet))
        {
            DebugValid(valueSet);
            return valueSet.LastSet.Contains(value);
        }

        return false;
    }

    /// <inheritdoc cref="IReadOnlyCollectionDictionaryBase{TKey, TValue}.ContainsKey(TKey)"/>
    public bool ContainsKey(TKey key) => _lookup.ContainsKey(key);

    /// <summary>
    /// Returns a value indicating whether any of the value sets in the dictionary contain the specified value.
    /// </summary>
    public bool ContainsValue(TValue value)
    {
        foreach (var valueSet in _lookup.Values)
        {
            DebugValid(valueSet);

            if (valueSet.Contains(value))
                return true;
        }

        return false;
    }

    /// <inheritdoc cref="IReadOnlyCollectionDictionaryBase{TKey, TValue}.GetValueCount(TKey)"/>
    public int GetValueCount(TKey key) => _lookup.TryGetValue(key, out var valueSet) ? valueSet.Count : 0;

    /// <summary>
    /// Removes the specified value from the value set associated with the specified key, and removes the key from the dictionary if that was its last
    /// value.
    /// </summary>
    /// <returns><see langword="true"/> if the value was found in the value set of the key and removed, otherwise <see langword="false"/>.</returns>
    public bool Remove(TKey key, TValue value) => _lookup.TryGetValue(key, out var valueSet) && valueSet.Remove(value);

    /// <inheritdoc cref="IReadOnlyCollectionDictionary{TKey, TValue, TValueCollection}.TryGetValues(TKey, out TValueCollection)"/>
    public bool TryGetValues(TKey key, [MaybeNullWhen(false)] out ValueSet valueSet) => _lookup.TryGetValue(key, out valueSet);

    /// <summary>
    /// Returns an enumerator that iterates through the value sets in the dictionary.
    /// </summary>
    public ValueSetCollection.Enumerator GetEnumerator() => ValueSets.GetEnumerator();

    /// <summary>
    /// Creates a snapshot <see cref="ILookup{TKey, TElement}"/> by copying the current contents of the dictionary using its <see cref="KeyComparer"/>.
    /// Subsequent changes to the dictionary are not reflected in the returned lookup.
    /// </summary>
    public ILookup<TKey, TValue> ToLookup() => new Internal.SnapshotLookup<TKey, TValue>(ValueSets, KeyComparer);

#if !NETSTANDARD2_0

    /// <summary>
    /// Ensures that the dictionary can hold up to a specified number of key/value set pairs without any further expansion of its backing storage.
    /// </summary>
    /// <param name="capacity">The number of key/value set pairs.</param>
    /// <returns>The current capacity of the dictionary.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Capacity specified is less than 0.</exception>
    public int EnsureCapacity(int capacity)
    {
        _version++;
        return _lookup.EnsureCapacity(capacity);
    }

    /// <summary>
    /// Sets the key/value set pair capacity of this dictionary to what it would be if it had been originally initialized with all its entries, and
    /// optionally trims all the value sets in the dictionary as well.
    /// </summary>
    /// <param name="trimValueSets"><see langword="true"/> to trim all the value sets as well, or <see langword="false"/> to only trim the
    /// dictionary.</param>
    public void TrimExcess(bool trimValueSets = true)
    {
        _version++;
        _lookup.TrimExcess();

        if (trimValueSets)
        {
            foreach (var valueSet in _lookup.Values)
                valueSet.LastSet.TrimExcess();
        }
    }

    /// <summary>
    /// Sets the key/value set pair capacity of this dictionary to hold up to a specified number of entries without any further expansion of its backing
    /// storage, and optionally trims the capacity of each value set to the actual number of values in the set.
    /// </summary>
    /// <param name="dictionaryCapacity">The new key/value set pair capacity.</param>
    /// <param name="trimValueSets"><see langword="true"/> to trim all the value sets as well, or <see langword="false"/> to only trim the
    /// dictionary.</param>
    /// <exception cref="ArgumentOutOfRangeException">Capacity specified is less than the number of entries in the dictionary.</exception>
    public void TrimExcess(int dictionaryCapacity, bool trimValueSets = true)
    {
        _version++;
        _lookup.TrimExcess(dictionaryCapacity);

        if (trimValueSets)
        {
            foreach (var valueSet in _lookup.Values)
                valueSet.LastSet.TrimExcess();
        }
    }

#endif

    partial void DebugValueCount();

    static partial void DebugValid(ValueSet valueSet);

#if DEBUG

    partial void DebugValueCount() => Debug.Assert(_valueCount == _lookup.Values.Sum(v => v.Count), "incorrect value count");

    static partial void DebugValid(ValueSet valueSet) => Debug.Assert(valueSet.Count > 0, "empty value set");

#endif

    #region Explicit Interface Implementations

    /// <inheritdoc cref="this[TKey]"/>
    IKeyedSet<TKey, TValue> ISetDictionary<TKey, TValue>.this[TKey key] => this[key];

    /// <inheritdoc cref="this[TKey]"/>
    IKeyedSet<TKey, TValue> ICollectionDictionary<TKey, TValue, IKeyedSet<TKey, TValue>>.this[TKey key] => this[key];

    /// <inheritdoc cref="this[TKey]"/>
    IKeyedSet<TKey, TValue> IReadOnlyCollectionDictionary<TKey, TValue, IKeyedSet<TKey, TValue>>.this[TKey key] => this[key];

    /// <inheritdoc cref="this[TKey]"/>
    IReadOnlyKeyedSet<TKey, TValue> IReadOnlyCollectionDictionary<TKey, TValue, IReadOnlyKeyedSet<TKey, TValue>>.this[TKey key] => this[key];

    /// <inheritdoc cref="Add(TKey, TValue)"/>
    void ICollectionDictionary<TKey, TValue, IKeyedSet<TKey, TValue>>.Add(TKey key, TValue value) => Add(key, value);

    /// <inheritdoc cref="Keys"/>
    IReadOnlyCollection<TKey> IReadOnlyCollectionDictionaryBase<TKey, TValue>.Keys => Keys;

    /// <inheritdoc cref="Values"/>
    IReadOnlyCollection<TValue> IReadOnlyCollectionDictionaryBase<TKey, TValue>.Values => Values;

    /// <inheritdoc cref="ValueSets"/>
    IReadOnlyCollection<IKeyedSet<TKey, TValue>> ISetDictionary<TKey, TValue>.ValueCollections => ValueSets;

    /// <inheritdoc/>
    IReadOnlyCollection<IKeyedSet<TKey, TValue>> IReadOnlyCollectionDictionary<TKey, TValue, IKeyedSet<TKey, TValue>>.ValueCollections => ValueSets;

    /// <inheritdoc/>
    IReadOnlyCollection<IReadOnlyKeyedSet<TKey, TValue>> IReadOnlyCollectionDictionary<TKey, TValue, IReadOnlyKeyedSet<TKey, TValue>>.ValueCollections => ValueSets;

    /// <inheritdoc/>
    bool ISetDictionary<TKey, TValue>.TryGetValues(TKey key, [MaybeNullWhen(false)] out IKeyedSet<TKey, TValue> valueCollection)
    {
        bool result = TryGetValues(key, out var v);
        valueCollection = v;
        return result;
    }

    /// <inheritdoc/>
    bool IReadOnlyCollectionDictionary<TKey, TValue, IKeyedSet<TKey, TValue>>.TryGetValues(TKey key, [MaybeNullWhen(false)] out IKeyedSet<TKey, TValue> valueCollection)
    {
        bool result = TryGetValues(key, out var v);
        valueCollection = v;
        return result;
    }

    /// <inheritdoc/>
    bool IReadOnlyCollectionDictionary<TKey, TValue, IReadOnlyKeyedSet<TKey, TValue>>.TryGetValues(TKey key, [MaybeNullWhen(false)] out IReadOnlyKeyedSet<TKey, TValue> valueCollection)
    {
        bool result = TryGetValues(key, out var v);
        valueCollection = v;
        return result;
    }

    #endregion
}