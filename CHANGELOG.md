# Singulink Collections Version History

## Singulink.Collections

### Version 5.0

- **Breaking, only if you implement the collection dictionary interfaces yourself:** `ICollectionDictionary<TKey, TValue, TValueCollection>` has two new members, `void Add(TKey key, TValue value)` and `bool Remove(TKey key, TValue value)`, and `ISetDictionary<TKey, TValue>` has a new `bool Add(TKey key, TValue value)` that returns whether the value was added. A type of your own that implements one of these interfaces, or `IListDictionary<,>` or `ICollectionDictionary<,>`, which derive from the first, has to implement the new members. Nothing changes for code that uses the interfaces or the concrete types
- The new interface members add and remove a value of a key without getting the value collection of the key first. `HashSetDictionary` has them as `bool Add(key, value)` and `bool Remove(key, value)` and `ListDictionary` as `void Add(key, value)` and `bool Remove(key, value)`, which do what `dictionary[key].Add(value)` and `dictionary[key].Remove(value)` do
- New `GroupedSet<TKey, TItem>`: groups of unique items in which every item belongs to exactly one group, with fast lookup of the group of an item and the items of a group, `AddOrMove` and `MoveGroup` to move an item or a whole group to another key, and `TryAddRange` and `AddOrMoveRange` for several items at once. A group is a `Group` struct through which its items can be read, added and removed without allocating, and `Group.AsCaching()` gives a `CachingGroup` object that remembers where the group is. It implements `ISetDictionary<TKey, TItem>` and `ICollectionDictionary<TKey, TItem>`
- New `ReadOnlyGroupedSet<TKey, TItem>`: read-only wrapper around a `GroupedSet`, returned by `GroupedSet.AsReadOnly()`, whose groups are `ReadOnlyGroup` structs and `ReadOnlyCachingGroup` objects. It implements `IReadOnlySetDictionary<TKey, TItem>` and `IReadOnlyCollectionDictionary<TKey, TItem>`
- Fixed: a bulk operation on a value set or value list (`UnionWith`, `ExceptWith`, `IntersectWith`, `SymmetricExceptWith`, `SetRange`) whose source or comparer threw part way through could leave the dictionary's keys and value count out of step with its value collections. `SetRange` also copies a source whose type derives from `List<T>` or `HashSet<T>` before it clears the collection, where it read such a source directly
- Drop .NET 8 and 9, which are out of support, and target .NET 10 (the .NET Standard 2.0 and 2.1 targets stay)

### Version 4.0

See the [v4 changes and migration guide](V4-COLLECTIONS-CHANGES.md) for full details, rationale, and migration examples.

- Drop .NET 6 support
- New keyed-collection interface family (`I[ReadOnly]KeyedCollection`/`List`/`Set`) - value collections now implement `IGrouping<TKey, TValue>` for free LINQ interop
- Restructured collection-dictionary interface hierarchy so `ICollectionDictionary<,>` derives from `IReadOnlyCollectionDictionary<,>`; `IMap<,>` now derives from `IReadOnlyMap<,>`. Members that do not depend on the value collection type (`Count`, `Keys`, `Values`, `ValueCount`, `Contains`, `ContainsKey`, `ContainsValue`, `GetValueCount`) live in the new `IReadOnlyCollectionDictionaryBase<,>` that every collection dictionary interface derives from
- New `ILookup<TKey, TValue>` integration: `AsLookup()` (live view) extension and `ToLookup()` (snapshot, hand-optimized) extension + instance method on the concrete dictionaries
- **Breaking:** Removed the BCL projection extensions (`AsReadOnlyDictionaryOfList`, `AsReadOnlyDictionaryOfSet`, `AsReadOnlyDictionaryOfCollection`, `AsDictionaryOfCollection`, and the `IListDictionary`/`ISetDictionary` overloads of `AsCollectionDictionary` / `AsReadOnlyCollectionDictionary` / `AsReadOnly`). `HashSetDictionary` and `ListDictionary` no longer directly implement `IReadOnlyDictionary<TKey, IList<TValue>>` / `IReadOnlyDictionary<TKey, ISet<TValue>>` / etc.
- Impact should be minimal if you used the concrete types or the Singulink dictionary interfaces. If you relied on the BCL adapters/shims see the migration guide for replacements - they are simpler, allocate less, and integrate better with LINQ

### Version 3.3

- Add `EquatableArray` and `ComparableEquatableArray`

### Version 3.2
- `AlternateLookup` support for collection dictionaries
- WinRT compatibility

### Version 3.1
- Full support for AOT and trimming

### Version 3.0
- Breaking change: Deprecated `Singulink.Collections.Abstractions` package. Types have been merged into the main `Singulink.Collections` package
- Performance improvements to `ListDictionary<,>.ValueList` and `HashSetDictionary<,>.ValueSet`
- Documentation updates

### Version 2.0
- Breaking change: `AsTransient()` methods on value lists and value sets was renamed to `AsTransientReadOnly()`
- Removed support for end-of-life .NET and .NET Framework runtimes with a build warning if used on an unsupported runtime
- Minor memory usage/GC pressure/performance optimizations

## Singulink.Collections.Weak

### Version 3.0.3

- Drop .NET 8 and 9, which are out of support, and target .NET 10 (the .NET Standard 2.0 and 2.1 targets stay)

### Version 3.0

See the [v3 weak collections changes and migration guide](V3-WEAK-COLLECTIONS-CHANGES.md) for full details, rationale, and migration examples.

- Drop .NET 6 support
- **Breaking:** Removed `WeakCollection`. Use `WeakList` instead
- **Breaking:** `WeakList` was rewritten as a self-cleaning, thread-safe linked list. Dead values are removed automatically as they are garbage collected, so the `AutoCleanAddCount` / `Clean()` / `TrimExcess()` surface is gone and individual operations are safe for concurrent use without external locking
- `WeakValueDictionary` now automatically removes entries whose values have been garbage collected
- `UnsafeCount` is obsolete and hidden on both collections. Use `Count` instead, which returns the same value
- Fixed `WeakList` holding on to memory longer than necessary on .NET Standard when a removed value was still alive elsewhere

### V2.2
- `AlternateLookup` support for `WeakDictionary`
- WinRT compatibility

### V2.1
- Full support for AOT and trimming

### V2.0
- Removed support for end-of-life .NET and .NET Framework runtimes with a build warning if used on an unsupported runtime
- Minor memory usage/GC pressure/performance optimizations
- Minor bug fix to validation of `AutoCleanAddCount` property setters in `Collections.Weak` (thanks [@procudin](https://github.com/procudin)!)