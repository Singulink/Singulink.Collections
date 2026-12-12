namespace Singulink.Collections.Tests.GroupedSet;

/// <summary>
/// A simple model of a grouped set made of framework collections, which the tests compare a <see cref="GroupedSet{TKey, TItem}"/> with.
/// </summary>
internal sealed class GroupedSetModel<TKey, TItem>
    where TKey : notnull
    where TItem : notnull
{
    // The set's own check of its two tables and of the chain of every group, which fails with a description of what is wrong. The library only runs it by
    // itself in a debug build, and it is internal, so it is called by reflection here: that way the tests check it in a release build as well.
    private static readonly Action<GroupedSet<TKey, TItem>> s_checkInvariants = (Action<GroupedSet<TKey, TItem>>)typeof(GroupedSet<TKey, TItem>)
        .GetMethod("CheckInvariants", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
        .CreateDelegate(typeof(Action<GroupedSet<TKey, TItem>>));

    private readonly IEqualityComparer<TKey> _keyComparer;
    private readonly IEqualityComparer<TItem> _itemComparer;

    public GroupedSetModel(IEqualityComparer<TKey>? keyComparer = null, IEqualityComparer<TItem>? itemComparer = null)
    {
        _keyComparer = keyComparer ?? EqualityComparer<TKey>.Default;
        _itemComparer = itemComparer ?? EqualityComparer<TItem>.Default;

        Groups = new Dictionary<TKey, List<TItem>>(_keyComparer);
        Items = new Dictionary<TItem, TKey>(_itemComparer);
    }

    /// <summary>
    /// Gets the items of each group in the order they were added to it.
    /// </summary>
    public Dictionary<TKey, List<TItem>> Groups { get; }

    /// <summary>
    /// Gets the key of the group of each item, which is the key instance that the group was added with.
    /// </summary>
    public Dictionary<TItem, TKey> Items { get; }

    /// <summary>
    /// Adds an item that is not in the model. Adding an item that is in the model is a mistake in the test.
    /// </summary>
    public void Add(TKey key, TItem item)
    {
        if (!TryAdd(key, item))
            throw new InvalidOperationException($"The model already contains {item}.");
    }

    /// <summary>
    /// Adds items that are not in the model.
    /// </summary>
    public void Add(TKey key, params TItem[] items)
    {
        foreach (var item in items)
            Add(key, item);
    }

    /// <summary>
    /// Determines whether the item is in the group with the key.
    /// </summary>
    public bool Contains(TKey key, TItem item) => Items.TryGetValue(item, out var actualKey) && _keyComparer.Equals(actualKey, key);

    /// <summary>
    /// Determines whether the item is in a different group than the one with the key, which is when adding it to that group throws.
    /// </summary>
    public bool IsInOtherGroup(TKey key, TItem item) => Items.TryGetValue(item, out var actualKey) && !_keyComparer.Equals(actualKey, key);

    /// <summary>
    /// Adds the items to the group as the views of a group do. Returns false and changes nothing if any of them is in a different group, which is when
    /// the set throws.
    /// </summary>
    public bool UnionWith(TKey key, IEnumerable<TItem> items)
    {
        var list = items.ToList();

        if (list.Any(item => IsInOtherGroup(key, item)))
            return false;

        foreach (var item in list)
            TryAdd(key, item);

        return true;
    }

    public void ExceptWith(TKey key, IEnumerable<TItem> items)
    {
        foreach (var item in items)
            Remove(key, item);
    }

    public void IntersectWith(TKey key, IEnumerable<TItem> items)
    {
        var keep = new HashSet<TItem>(items, _itemComparer);

        if (!Groups.TryGetValue(key, out var list))
            return;

        foreach (var item in list.ToArray())
        {
            if (!keep.Contains(item))
                Remove(item);
        }
    }

    /// <summary>
    /// Removes the items that the group has and adds the others, as the views of a group do. Returns false and changes nothing if any of them is in a
    /// different group, which is when the set throws. The items are gone through as a set with the item comparer gives them, which is the order that the
    /// grouped set goes through them in.
    /// </summary>
    public bool SymmetricExceptWith(TKey key, IEnumerable<TItem> items)
    {
        var set = new HashSet<TItem>(items, _itemComparer);

        if (set.Any(item => IsInOtherGroup(key, item)))
            return false;

        foreach (var item in set)
        {
            if (!Remove(key, item))
                TryAdd(key, item);
        }

        return true;
    }

    public bool TryAdd(TKey key, TItem item)
    {
        if (Items.ContainsKey(item))
            return false;

        if (!Groups.TryGetValue(key, out var list))
            Groups.Add(key, list = []);

        list.Add(item);
        Items.Add(item, list.Count == 1 ? key : Items[list[0]]);
        return true;
    }

    public void AddOrMove(TKey key, TItem item)
    {
        if (Items.TryGetValue(item, out var oldKey))
        {
            if (_keyComparer.Equals(oldKey, key))
                return;

            // The set keeps the item it holds when an equal one is moved.
            var list = Groups[oldKey];
            int index = list.FindIndex(i => _itemComparer.Equals(i, item));
            item = list[index];
            Remove(item);
        }

        Add(key, item);
    }

    public bool Remove(TItem item)
    {
        if (!Items.TryGetValue(item, out var key))
            return false;

        var list = Groups[key];
        list.RemoveAt(list.FindIndex(i => _itemComparer.Equals(i, item)));
        Items.Remove(item);

        if (list.Count == 0)
            Groups.Remove(key);

        return true;
    }

    public bool Remove(TKey key, TItem item)
    {
        return Items.TryGetValue(item, out var actualKey) && _keyComparer.Equals(actualKey, key) && Remove(item);
    }

    public bool RemoveGroup(TKey key)
    {
        if (!Groups.TryGetValue(key, out var list))
            return false;

        foreach (var item in list)
            Items.Remove(item);

        Groups.Remove(key);
        return true;
    }

    public int MoveGroup(TKey fromKey, TKey toKey)
    {
        if (!Groups.TryGetValue(fromKey, out var list) || _keyComparer.Equals(fromKey, toKey))
            return 0;

        Groups.Remove(fromKey);
        var storedKey = toKey;

        // A group that is there keeps its key and gets the items at its end. Otherwise the group is there under the new key from now on.
        if (Groups.TryGetValue(toKey, out var target))
        {
            storedKey = Items[target[0]];
            target.AddRange(list);
        }
        else
        {
            Groups.Add(toKey, list);
        }

        foreach (var item in list)
            Items[item] = storedKey;

        return list.Count;
    }

    public void Clear()
    {
        Groups.Clear();
        Items.Clear();
    }

    /// <summary>
    /// Checks the invariants of the set's storage, compares everything that the set reports with the model, and fails with a description of the first
    /// difference. The read-only wrapper of the set is then compared with the set itself, member by member, unless that is turned off.
    /// </summary>
    public void ShouldMatch(GroupedSet<TKey, TItem> set, bool readOnlyViews = true)
    {
        s_checkInvariants(set);

        if (set.ItemCount != Items.Count)
            Fail($"ItemCount is {set.ItemCount}, expected {Items.Count}");

        if (set.Count != Groups.Count)
            Fail($"Count is {set.Count}, expected {Groups.Count}");

        if (set.Keys.Count != Groups.Count)
            Fail($"Keys.Count is {set.Keys.Count}, expected {Groups.Count}");

        if (set.Groups.Count != Groups.Count)
            Fail($"Groups.Count is {set.Groups.Count}, expected {Groups.Count}");

        if (set.Items.Count != Items.Count)
            Fail($"Items.Count is {set.Items.Count}, expected {Items.Count}");

        foreach (var pair in Groups)
        {
            var key = pair.Key;
            var list = pair.Value;
            var storedKey = Items[list[0]];
            var group = set[key];

            if (!set.ContainsKey(key))
                Fail($"ContainsKey({key}) is false");

            if (set.GetItemCount(key) != list.Count)
                Fail($"GetItemCount({key}) is {set.GetItemCount(key)}, expected {list.Count}");

            if (group.Count != list.Count)
                Fail($"this[{key}].Count is {group.Count}, expected {list.Count}");

            if (!Same(group.Key, storedKey))
                Fail($"this[{key}].Key is not the key that the set holds");

            if (!(set.TryGetGroup(key, out var foundGroup) && foundGroup == group && Same(foundGroup.Key, storedKey) && foundGroup.Count == list.Count))
                Fail($"TryGetGroup({key}) did not give the group");

            // The items of a group come in the order they were added, as the very instances that were added.
            int index = 0;

            foreach (var item in group)
            {
                if (index >= list.Count)
                    Fail($"this[{key}] enumerates more than {list.Count} items");

                if (!Same(item, list[index]))
                    Fail($"this[{key}] has {item} at {index}, expected {list[index]}");

                index++;
            }

            if (index != list.Count)
                Fail($"this[{key}] enumerates {index} items, expected {list.Count}");

            foreach (var item in list)
            {
                if (!set.ContainsItem(item))
                    Fail($"ContainsItem({item}) is false");

                if (!set.Contains(key, item))
                    Fail($"Contains({key}, {item}) is false");

                if (!group.Contains(item))
                    Fail($"this[{key}].Contains({item}) is false");

                if (!(set.TryGetGroupKey(item, out var actualKey) && Same(actualKey, storedKey)))
                    Fail($"TryGetGroupKey({item}) gave {actualKey}");

                if (!(set.Items.TryGetValue(item, out var actualItem) && Same(actualItem, item)))
                    Fail($"Items.TryGetValue({item}) gave {actualItem}");
            }
        }

        // The items give every item once.
        var seenItems = new HashSet<TItem>(_itemComparer);

        foreach (var item in set.Items)
        {
            if (!Items.ContainsKey(item))
                Fail($"Items enumerates {item}, which is not in the model");

            if (!seenItems.Add(item))
                Fail($"Items enumerates {item} twice");
        }

        if (seenItems.Count != Items.Count)
            Fail($"Items enumerates {seenItems.Count} items, expected {Items.Count}");

        // The keys give every key once.
        var seenKeys = new HashSet<TKey>(_keyComparer);
        var keysInOrder = new List<TKey>();

        foreach (var key in set.Keys)
        {
            if (!Groups.ContainsKey(key))
                Fail($"Keys enumerates {key}, which is not in the model");

            if (!seenKeys.Add(key))
                Fail($"Keys enumerates {key} twice");

            keysInOrder.Add(key);
        }

        if (seenKeys.Count != Groups.Count)
            Fail($"Keys enumerates {seenKeys.Count} keys, expected {Groups.Count}");

        // The groups give every group once, in the order of the keys, with the key instance that the set holds and exactly the group's items in the order
        // they were added. Enumerating the set itself gives the same.
        ShouldMatchGroups(set, set.Groups.GetEnumerator(), keysInOrder, "Groups");
        ShouldMatchGroups(set, set.GetEnumerator(), keysInOrder, "The set");

        // Copies agree with enumeration.
        var itemArray = new TItem[set.ItemCount + 1];
        set.Items.CopyTo(itemArray, 1);

        if (!seenItems.SetEquals(itemArray.Skip(1)))
            Fail("Items.CopyTo did not copy the items of the set");

        var keyArray = new TKey[set.Count];
        set.Keys.CopyTo(keyArray, 0);

        if (!keyArray.SequenceEqual(keysInOrder))
            Fail("Keys.CopyTo did not copy the keys of the set in their order");

        var groupArray = new GroupedSet<TKey, TItem>.Group[set.Count];
        set.Groups.CopyTo(groupArray, 0);

        if (!groupArray.Select(g => g.Key).SequenceEqual(keysInOrder) || groupArray.Any(g => g != set[g.Key]))
            Fail("Groups.CopyTo did not copy the groups of the set in their order");

        if (readOnlyViews)
        {
            ShouldMatchSet(set.AsReadOnly(), set, "AsReadOnly()");
            ShouldMatchDictionary<IKeyedSet<TKey, TItem>>(set, set, "ISetDictionary");
            ShouldMatchDictionary<IKeyedCollection<TKey, TItem>>(set, set, "ICollectionDictionary");
            ShouldMatchDictionary<IReadOnlyKeyedSet<TKey, TItem>>(set, set, "IReadOnlySetDictionary of the set");
            ShouldMatchDictionary<IReadOnlyKeyedSet<TKey, TItem>>(set.AsReadOnly(), set, "IReadOnlySetDictionary");
            ShouldMatchDictionary<IReadOnlyKeyedCollection<TKey, TItem>>(set.AsReadOnly(), set, "IReadOnlyCollectionDictionary");
        }
    }

    private void ShouldMatchGroups(
        GroupedSet<TKey, TItem> set, GroupedSet<TKey, TItem>.GroupCollection.Enumerator enumerator, List<TKey> keysInOrder, string name)
    {
        int groupIndex = 0;

        while (enumerator.MoveNext())
        {
            var group = enumerator.Current;
            var key = group.Key;

            if (groupIndex >= keysInOrder.Count || !Same(key, keysInOrder[groupIndex]))
                Fail($"{name} enumerates the group {key} at {groupIndex}, which is not where Keys has it");

            var list = Groups[key];

            if (group.Count != list.Count)
                Fail($"{name} has {group.Count} items for {key}, expected {list.Count}");

            if (group != set[key])
                Fail($"{name} has a group for {key} that is not equal to this[{key}]");

            int index = 0;

            foreach (var item in group)
            {
                if (index >= list.Count || !Same(item, list[index]))
                    Fail($"{name} has {item} at {index} of {key}");

                index++;
            }

            if (index != list.Count)
                Fail($"{name} enumerates {index} items of {key}, expected {list.Count}");

            groupIndex++;
        }

        if (groupIndex != keysInOrder.Count)
            Fail($"{name} enumerates {groupIndex} groups, expected {keysInOrder.Count}");
    }

    /// <summary>
    /// Compares every member of a read-only wrapper of a set with the set itself. Its key and item collections are the ones of the set, and its groups are
    /// read-only views of the groups of the set.
    /// </summary>
    public static void ShouldMatchSet(ReadOnlyGroupedSet<TKey, TItem> readOnly, GroupedSet<TKey, TItem> set, string name)
    {
        if (readOnly.Count != set.Count || readOnly.ItemCount != set.ItemCount)
            Fail($"{name}: Count and ItemCount are {readOnly.Count} and {readOnly.ItemCount}, expected {set.Count} and {set.ItemCount}");

        if (!ReferenceEquals(readOnly.KeyComparer, set.KeyComparer) || !ReferenceEquals(readOnly.ItemComparer, set.ItemComparer))
            Fail($"{name}: the comparers are not those of the set");

        if (!ReferenceEquals(readOnly.Keys, set.Keys) || !ReferenceEquals(readOnly.Items, set.Items))
            Fail($"{name}: Keys and Items are not the collections of the set");

        if (!ReferenceEquals(readOnly.Groups, readOnly.Groups) || readOnly.Groups.Count != set.Count)
            Fail($"{name}: Groups is not one collection with the groups of the set");

        var groupArray = new GroupedSet<TKey, TItem>.ReadOnlyGroup[set.Count];
        readOnly.Groups.CopyTo(groupArray, 0);

        if (!groupArray.Select(g => g.Key).SequenceEqual(set.Keys) || groupArray.Any(g => g != readOnly[g.Key] || !readOnly.Groups.Contains(g)))
            Fail($"{name}: Groups.CopyTo did not copy the groups of the set in their order");

        // Enumerating the wrapper and its group collection gives the groups of the set in their order, and its lookups agree with the ones of the set.
        var expectedGroups = set.GetEnumerator();
        var groupsOfCollection = readOnly.Groups.GetEnumerator();

        foreach (var group in readOnly)
        {
            if (!expectedGroups.MoveNext() || !groupsOfCollection.MoveNext())
                Fail($"{name}: enumerates more than {set.Count} groups");

            var expected = expectedGroups.Current;

            if (!Same(group.Key, expected.Key) || group.Count != expected.Count || !group.SequenceEqual(expected))
                Fail($"{name}: enumerates the group {group.Key} where the set has {expected.Key}");

            if (groupsOfCollection.Current != group || !Same(groupsOfCollection.Current.Key, expected.Key))
                Fail($"{name}: Groups enumerates the group {groupsOfCollection.Current.Key} where the set has {expected.Key}");

            var indexed = readOnly[expected.Key];

            if (indexed != group || !Same(indexed.Key, expected.Key) || indexed.Count != expected.Count)
                Fail($"{name}: this[{expected.Key}] is not the group of the set");

            if (!(readOnly.TryGetGroup(expected.Key, out var found) && found == group && Same(found.Key, expected.Key) && found.Count == expected.Count))
                Fail($"{name}: TryGetGroup({expected.Key}) did not give the group of the set");

            if (readOnly.ContainsKey(expected.Key) != set.ContainsKey(expected.Key) || readOnly.GetItemCount(expected.Key) != expected.Count)
                Fail($"{name}: ContainsKey or GetItemCount of {expected.Key} differs from the set");

            foreach (var item in expected)
            {
                if (!readOnly.ContainsItem(item) || !readOnly.Contains(expected.Key, item))
                    Fail($"{name}: ContainsItem({item}) or Contains({expected.Key}, {item}) is false");

                if (!(readOnly.TryGetGroupKey(item, out var key) && Same(key, expected.Key)))
                    Fail($"{name}: TryGetGroupKey({item}) gave {key}");
            }
        }

        if (expectedGroups.MoveNext() || groupsOfCollection.MoveNext())
            Fail($"{name}: enumerates fewer than {set.Count} groups");
    }

    /// <summary>
    /// Compares what a dictionary interface of a set, or of its read-only wrapper, reports with the set itself.
    /// </summary>
    public static void ShouldMatchDictionary<TValueCollection>(
        IReadOnlyCollectionDictionary<TKey, TItem, TValueCollection> dictionary, GroupedSet<TKey, TItem> set, string name)
        where TValueCollection : class, IReadOnlyKeyedCollection<TKey, TItem>
    {
        if (dictionary.Count != set.Count || dictionary.ValueCount != set.ItemCount)
            Fail($"{name}: Count and ValueCount are {dictionary.Count} and {dictionary.ValueCount}, expected {set.Count} and {set.ItemCount}");

        if (!ReferenceEquals(dictionary.Keys, set.Keys) || !ReferenceEquals(dictionary.Values, set.Items))
            Fail($"{name}: Keys and Values are not the key and item collections of the set");

        if (dictionary.ValueCollections.Count != set.Count || !ReferenceEquals(dictionary.ValueCollections, dictionary.ValueCollections))
            Fail($"{name}: ValueCollections is not one collection with the groups of the set");

        var expectedGroups = set.GetEnumerator();

        foreach (var valueCollection in dictionary.ValueCollections)
        {
            if (!expectedGroups.MoveNext())
                Fail($"{name}: ValueCollections enumerates more than {set.Count} groups");

            var expected = expectedGroups.Current;
            var key = expected.Key;

            if (!Same(valueCollection.Key, key) || valueCollection.Count != expected.Count || !valueCollection.SequenceEqual(expected))
                Fail($"{name}: ValueCollections enumerates the group {valueCollection.Key} where the set has {key}");

            var indexed = dictionary[key];

            if (!indexed.Equals(valueCollection) || !Same(indexed.Key, key) || indexed.Count != expected.Count || !indexed.SequenceEqual(expected))
                Fail($"{name}: this[{key}] is not the group of the set");

            if (!(dictionary.TryGetValues(key, out var found) && found.Equals(indexed) && Same(found.Key, key) && found.SequenceEqual(expected)))
                Fail($"{name}: TryGetValues({key}) did not give the group of the set");

            if (!dictionary.ContainsKey(key) || dictionary.GetValueCount(key) != expected.Count)
                Fail($"{name}: ContainsKey or GetValueCount of {key} differs from the set");

            foreach (var item in expected)
            {
                if (!dictionary.ContainsValue(item) || !dictionary.Contains(key, item))
                    Fail($"{name}: ContainsValue({item}) or Contains({key}, {item}) is false");
            }
        }

        if (expectedGroups.MoveNext())
            Fail($"{name}: ValueCollections enumerates fewer than {set.Count} groups");
    }

    private static bool Same<T>(T x, T y) => typeof(T).IsValueType ? EqualityComparer<T>.Default.Equals(x, y) : ReferenceEquals(x, y);

    // The message of a check is only built when the check fails: the model is compared after every step of the randomized tests.
    private static void Fail(string message) => throw new ShouldAssertException(message);
}

/// <summary>
/// The message of the exception that adding an item that is in a different group throws.
/// </summary>
internal static class AddFailures
{
    public const string ItemInOtherGroup = "The item is already in the set, in a different group. Use AddOrMove to move an item to another group.";

    /// <summary>
    /// Runs something that adds an item that is in a different group, and checks that it throws for that reason.
    /// </summary>
    public static void ShouldThrowItemInOtherGroup(Action add, string? description = null)
    {
        Should.Throw<ArgumentException>(add, description).Message.ShouldBe(ItemInOtherGroup, description);
    }
}

/// <summary>
/// Shorthand for the tests.
/// </summary>
internal static class GroupedSetTestExtensions
{
    /// <summary>
    /// Gets the key of the group that an item is in, and fails if the item is not in the set.
    /// </summary>
    public static TKey GroupKeyOf<TKey, TItem>(this GroupedSet<TKey, TItem> set, TItem item)
        where TKey : notnull
        where TItem : notnull
    {
        set.TryGetGroupKey(item, out var key).ShouldBeTrue();
        return key!;
    }

    /// <summary>
    /// Adds the items to the group with the key, one at a time, and returns the set, so that a test can create a set with its contents in one expression.
    /// </summary>
    public static GroupedSet<TKey, TItem> With<TKey, TItem>(this GroupedSet<TKey, TItem> set, TKey key, params TItem[] items)
        where TKey : notnull
        where TItem : notnull
    {
        set.AddAll(key, items);
        return set;
    }

    /// <summary>
    /// Adds the items to the group with the key, one at a time.
    /// </summary>
    public static void AddAll<TKey, TItem>(this GroupedSet<TKey, TItem> set, TKey key, params TItem[] items)
        where TKey : notnull
        where TItem : notnull
    {
        foreach (var item in items)
            set.Add(key, item);
    }

    /// <summary>
    /// Gets the groups that <c>foreach</c> over the set gives, in that order.
    /// </summary>
    public static List<GroupedSet<TKey, TItem>.Group> Enumerate<TKey, TItem>(this GroupedSet<TKey, TItem> set)
        where TKey : notnull
        where TItem : notnull
    {
        var groups = new List<GroupedSet<TKey, TItem>.Group>();

        foreach (var group in set)
            groups.Add(group);

        return groups;
    }

    /// <summary>
    /// Gets the groups that <c>foreach</c> over the read-only wrapper gives, in that order.
    /// </summary>
    public static List<GroupedSet<TKey, TItem>.ReadOnlyGroup> Enumerate<TKey, TItem>(this ReadOnlyGroupedSet<TKey, TItem> set)
        where TKey : notnull
        where TItem : notnull
    {
        var groups = new List<GroupedSet<TKey, TItem>.ReadOnlyGroup>();

        foreach (var group in set)
            groups.Add(group);

        return groups;
    }

    /// <summary>
    /// Compares the items of a group with the expected items, in order.
    /// </summary>
    public static void ShouldBe<TKey, TItem>(this GroupedSet<TKey, TItem>.Group actual, IEnumerable<TItem> expected)
        where TKey : notnull
        where TItem : notnull
    {
        actual.ToArray().ShouldBe(expected.ToArray());
    }

    /// <inheritdoc cref="ShouldBe{TKey, TItem}(GroupedSet{TKey, TItem}.Group, IEnumerable{TItem})"/>
    public static void ShouldBe<TKey, TItem>(this GroupedSet<TKey, TItem>.ReadOnlyGroup actual, IEnumerable<TItem> expected)
        where TKey : notnull
        where TItem : notnull
    {
        actual.ToArray().ShouldBe(expected.ToArray());
    }

    /// <inheritdoc cref="GroupKeyOf{TKey, TItem}(GroupedSet{TKey, TItem}, TItem)"/>
    public static TKey GroupKeyOf<TKey, TItem>(this ReadOnlyGroupedSet<TKey, TItem> set, TItem item)
        where TKey : notnull
        where TItem : notnull
    {
        set.TryGetGroupKey(item, out var key).ShouldBeTrue();
        return key!;
    }
}
