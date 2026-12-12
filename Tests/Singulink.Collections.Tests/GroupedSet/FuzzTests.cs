namespace Singulink.Collections.Tests.GroupedSet;

[PrefixTestClass]
public class FuzzTests
{
    public static IEnumerable<object[]> Seeds => Enumerable.Range(0, 12).Select(seed => new object[] { seed });

    [TestMethod]
    [DynamicData(nameof(Seeds))]
    public void RandomOperationsMatchModel(int seed)
    {
        // Value types with the default comparers, which the set hashes and compares without a comparer.
        Run(seed, new GroupedSet<int, int>(), new GroupedSetModel<int, int>(), i => i, i => i);
    }

    [TestMethod]
    [DynamicData(nameof(Seeds))]
    public void RandomOperationsMatchModelWithCollidingComparers(int seed)
    {
        // Comparers that give seven different hash codes, so that every bucket chain is long, and that treat different values as equal.
        var keyComparer = new ModuloComparer(32);
        var itemComparer = new ModuloComparer(300);

        Run(seed, new GroupedSet<int, int>(keyComparer, itemComparer), new GroupedSetModel<int, int>(keyComparer, itemComparer), i => i, i => i);
    }

    [TestMethod]
    [DynamicData(nameof(Seeds))]
    public void RandomOperationsMatchModelWithReferenceTypes(int seed)
    {
        // A new string for every use, so that the set is always given an instance that is equal to the one it holds and never the same one.
        var set = new GroupedSet<string, string>(StringComparer.OrdinalIgnoreCase, null);
        var model = new GroupedSetModel<string, string>(StringComparer.OrdinalIgnoreCase, null);

        Run(seed, set, model, i => (i % 2 == 0 ? "Group" : "GROUP") + (i / 2), i => "item" + i);
    }

    /// <summary>
    /// Applies a long sequence of random operations to a set and to its model, and compares the two after every operation. The operations are made on
    /// the set, through the views of its groups and through the dictionary interfaces. Group views of every kind that were taken at some earlier point
    /// and held since are compared with their groups every time too.
    /// </summary>
    private static void Run<TKey, TItem>(
        int seed, GroupedSet<TKey, TItem> set, GroupedSetModel<TKey, TItem> model, Func<int, TKey> makeKey, Func<int, TItem> makeItem)
        where TKey : notnull
        where TItem : notnull
    {
        const int Operations = 6000;
        const int KeyRange = 48;
        const int ItemRange = 400;

        var random = new Random(seed);
        var readOnly = set.AsReadOnly();
        ISetDictionary<TKey, TItem> setDictionary = set;
        ICollectionDictionary<TKey, TItem> collectionDictionary = set;
        IReadOnlySetDictionary<TKey, TItem> readOnlyDictionary = readOnly;

        // Views of every kind that were taken earlier, of groups that were in the set then and of ones that were not. What a caching group remembers about
        // where its group is goes stale as groups come and go, and it must work the same.
        var held = new HeldViews<TKey, TItem>?[KeyRange];

        // A view of the group of a key to change the group through: one that is got now or one that was taken earlier, of each kind that can change it.
        IKeyedSet<TKey, TItem> PickView(int keyNumber, TKey key)
        {
            switch (random.Next(8))
            {
                case 0:
                    return set[key];
                case 1:
                    return set[key].AsCaching();
                case 2:
                    return setDictionary[key];
                case 3:
                    return (IKeyedSet<TKey, TItem>)collectionDictionary[key];
                case 4:
                    return set.TryGetGroup(key, out var found) ? found.AsCaching() : set[key];
                case 5:
                    return held[keyNumber] is { } views ? views.Group : set[key];
                default:
                    return held[keyNumber]?.Caching ?? set[key].AsCaching();
            }
        }

        // Several items for a view to take: an array, a list, a hash set, another collection or a query of random items, or something of the set itself.
        IEnumerable<TItem> PickItems(IKeyedSet<TKey, TItem> view)
        {
            var range = new TItem[random.Next(6)];

            for (int i = 0; i < range.Length; i++)
                range[i] = makeItem(random.Next(ItemRange));

            return random.Next(12) switch {
                0 => view,
                1 => set[view.Key],
                2 => set[makeKey(random.Next(KeyRange))],
                3 => set.Items.Where(_ => random.Next(3) == 0).ToArray().Select(i => i),
                4 => view.Where(_ => true),
                5 => new HashSet<TItem>(range, set.ItemComparer),
                int form => AsSource(range, form % 4),
            };
        }

        // The mix of operations changes every so often, so that the set grows large, shrinks to nothing and hovers in between, all in one run.
        int addWeight = 0;

        for (int operation = 0; operation < Operations; operation++)
        {
            if (operation % 500 == 0)
                addWeight = random.Next(25, 80);

            int keyNumber = random.Next(KeyRange);
            var key = makeKey(keyNumber);
            var item = makeItem(random.Next(ItemRange));
            int roll = random.Next(100);
            string description;

            if (random.Next(10) == 0)
            {
                int heldNumber = random.Next(KeyRange);
                var heldKey = makeKey(heldNumber);
                var caching = random.Next(2) == 0 ? set[heldKey].AsCaching() : (GroupedSet<TKey, TItem>.CachingGroup)setDictionary[heldKey];

                var readOnlyCaching = random.Next(3) switch {
                    0 => readOnly[heldKey].AsCaching(),
                    1 => (GroupedSet<TKey, TItem>.ReadOnlyCachingGroup)readOnlyDictionary[heldKey],
                    _ => caching.AsReadOnly(),
                };

                held[heldNumber] = new HeldViews<TKey, TItem>(set[heldKey], readOnly[heldKey], caching, readOnlyCaching);
            }

            if (roll < addWeight)
            {
                switch (random.Next(16))
                {
                    case 9:
                    case 10:
                    {
                        // Through a view of the group, with the member that says whether the item was added and with the one that does not.
                        var view = PickView(keyNumber, key);
                        bool withResult = random.Next(2) == 0;
                        description = $"{view.GetType().Name} of {key}: Add({item})";

                        if (model.IsInOtherGroup(view.Key, item))
                        {
                            AddFailures.ShouldThrowItemInOtherGroup(() => view.Add(item), description);
                            AddFailures.ShouldThrowItemInOtherGroup(() => ((ICollection<TItem>)view).Add(item), description);
                            break;
                        }

                        bool addedThroughView = model.TryAdd(view.Key, item);

                        if (!withResult)
                            ((ICollection<TItem>)view).Add(item);
                        else if (view.Add(item) != addedThroughView)
                            Fail(description, $"did not return {addedThroughView}");

                        if (view.Count != model.Groups[view.Key].Count)
                            Fail(description, "left the view with another number of items than its group");

                        break;
                    }

                    case 11:
                    case 12:
                    {
                        // Through the dictionary interfaces of the set, without a view.
                        bool withResult = random.Next(2) == 0;
                        description = $"{(withResult ? "ISetDictionary" : "ICollectionDictionary")}.Add({key}, {item})";

                        if (model.IsInOtherGroup(key, item))
                        {
                            AddFailures.ShouldThrowItemInOtherGroup(() => setDictionary.Add(key, item), description);
                            AddFailures.ShouldThrowItemInOtherGroup(() => collectionDictionary.Add(key, item), description);
                            break;
                        }

                        bool addedAtRoot = model.TryAdd(key, item);

                        if (!withResult)
                            collectionDictionary.Add(key, item);
                        else if (setDictionary.Add(key, item) != addedAtRoot)
                            Fail(description, $"did not return {addedAtRoot}");

                        break;
                    }

                    case 13:
                    case 14:
                    {
                        // Several items at once through a view: the ones that the group has are skipped, and one that is in another group fails all of it.
                        var view = PickView(keyNumber, key);
                        var source = PickItems(view);
                        var items = source.ToArray();
                        description = $"{view.GetType().Name} of {key}: UnionWith([{string.Join(", ", items)}])";

                        if (model.UnionWith(view.Key, items))
                            view.UnionWith(source);
                        else
                            AddFailures.ShouldThrowItemInOtherGroup(() => view.UnionWith(source), description);

                        break;
                    }

                    case 15:
                    {
                        // The items that the group has are removed and the others added, each once however often it is given.
                        var view = PickView(keyNumber, key);
                        var source = PickItems(view);
                        var items = source.ToArray();
                        description = $"{view.GetType().Name} of {key}: SymmetricExceptWith([{string.Join(", ", items)}])";

                        if (model.SymmetricExceptWith(view.Key, items))
                            view.SymmetricExceptWith(source);
                        else
                            AddFailures.ShouldThrowItemInOtherGroup(() => view.SymmetricExceptWith(source), description);

                        break;
                    }

                    case 0:
                        description = $"AddOrMove({key}, {item})";
                        set.AddOrMove(key, item);
                        model.AddOrMove(key, item);
                        break;
                    case 1:
                        description = $"TryAdd({key}, {item})";
                        bool added = model.TryAdd(key, item);

                        if (set.TryAdd(key, item) != added)
                            Fail(description, $"did not return {added}");

                        break;
                    case 2:
                        description = $"TryAdd({key}, {item}, out actualKey)";
                        bool addedToModel = model.TryAdd(key, item);

                        if (set.TryAdd(key, item, out var actualKey) != addedToModel)
                            Fail(description, $"did not return {addedToModel}");

                        // Whether the item was added or not, the key is the instance that the set holds: the one stored before, or the argument if it is new.
                        if (!ReferenceOrValueEquals(actualKey, model.Items[item]))
                            Fail(description, $"gave the key {actualKey}");

                        break;
                    case 3:
                    case 4:
                        // Several items at once, of which the ones that are in the set already, or twice among them, are skipped. Now and then the
                        // items are a group of the set or all of its items, none of which can be added.
                        var range = new TItem[random.Next(6)];

                        for (int i = 0; i < range.Length; i++)
                            range[i] = makeItem(random.Next(ItemRange));

                        description = $"TryAddRange({key}, [{string.Join(", ", range)}])";
                        int rangeKind = random.Next(12);

                        if (rangeKind < 2)
                        {
                            IEnumerable<TItem> ownItems = rangeKind == 0 ? set[makeKey(random.Next(KeyRange))] : set.Items;

                            if (set.TryAddRange(key, ownItems) != 0)
                                Fail(description, "added items of the set itself");

                            break;
                        }

                        int expectedAdded = 0;

                        foreach (var newItem in range)
                        {
                            if (model.TryAdd(key, newItem))
                                expectedAdded++;
                        }

                        int actuallyAdded = set.TryAddRange(key, AsSource(range, random.Next(4)));

                        if (actuallyAdded != expectedAdded)
                            Fail(description, $"returned {actuallyAdded}, expected {expectedAdded}");

                        break;
                    case 5:
                    case 6:
                        // Several items at once that may be anywhere, or another group of the set as a whole, or every item of the set.
                        int sourceKind = random.Next(12);

                        if (sourceKind == 0)
                        {
                            var fromKey = makeKey(random.Next(KeyRange));
                            description = $"AddOrMoveRange({key}, group {fromKey})";
                            int movedGroup = model.MoveGroup(fromKey, key);
                            int actuallyMovedGroup = set.AddOrMoveRange(key, random.Next(2) == 0 ? set[fromKey] : readOnly[fromKey]);

                            if (actuallyMovedGroup != movedGroup)
                                Fail(description, $"returned {actuallyMovedGroup}, expected {movedGroup}");

                            break;
                        }

                        TItem[] moved;
                        IEnumerable<TItem> movedSource;

                        if (sourceKind == 1)
                        {
                            // The items of the set itself, some of the time through a query, which reads the set as it was when the call was made.
                            description = $"AddOrMoveRange({key}, Items)";
                            moved = set.Items.ToArray();
                            movedSource = random.Next(2) == 0 ? set.Items : set.Items.Where(_ => true);
                        }
                        else
                        {
                            moved = new TItem[random.Next(8)];

                            for (int i = 0; i < moved.Length; i++)
                                moved[i] = makeItem(random.Next(ItemRange));

                            description = $"AddOrMoveRange({key}, [{string.Join(", ", moved)}])";
                            movedSource = AsSource(moved, random.Next(4));
                        }

                        int expectedChanges = 0;

                        foreach (var movedItem in moved)
                        {
                            if (!(model.Items.TryGetValue(movedItem, out var currentKey) && set.KeyComparer.Equals(currentKey, key)))
                                expectedChanges++;

                            model.AddOrMove(key, movedItem);
                        }

                        int changes = set.AddOrMoveRange(key, movedSource);

                        if (changes != expectedChanges)
                            Fail(description, $"returned {changes}, expected {expectedChanges}");

                        break;
                    default:
                        description = $"Add({key}, {item})";

                        if (model.IsInOtherGroup(key, item))
                        {
                            AddFailures.ShouldThrowItemInOtherGroup(() => set.Add(key, item), description);
                            break;
                        }

                        // False for an item that is in that very group, which is the only thing that it says.
                        bool addedToGroup = model.TryAdd(key, item);

                        if (set.Add(key, item) != addedToGroup)
                            Fail(description, $"did not return {addedToGroup}");

                        break;
                }
            }
            else if (roll < 97)
            {
                // Half of the removals pick something that is in the set, since a random pick often is not.
                if (model.Items.Count > 0 && random.Next(2) == 0)
                {
                    var pair = model.Items.ElementAt(random.Next(model.Items.Count));
                    item = pair.Key;

                    if (random.Next(4) != 0)
                        key = pair.Value;
                }

                switch (random.Next(15))
                {
                    case 9:
                    case 10:
                    {
                        var view = PickView(keyNumber, key);
                        description = $"{view.GetType().Name} of {key}: Remove({item})";
                        bool removedThroughView = model.Remove(view.Key, item);

                        if (view.Remove(item) != removedThroughView)
                            Fail(description, $"did not return {removedThroughView}");

                        break;
                    }

                    case 11:
                    {
                        description = $"ISetDictionary.Remove({key}, {item}) and ICollectionDictionary.Clear({key})";
                        bool removedAtRoot = model.Remove(key, item);

                        if (setDictionary.Remove(key, item) != removedAtRoot)
                            Fail(description, $"did not return {removedAtRoot}");

                        if (random.Next(8) == 0 && collectionDictionary.Clear(key) != model.RemoveGroup(key))
                            Fail(description, "did not say whether the group was removed");

                        break;
                    }

                    case 12:
                    {
                        var view = PickView(keyNumber, key);
                        description = $"{view.GetType().Name} of {key}: Clear()";
                        model.RemoveGroup(view.Key);
                        view.Clear();

                        if (view.Count != 0)
                            Fail(description, "left items in the view");

                        break;
                    }

                    case 13:
                    {
                        var view = PickView(keyNumber, key);
                        var source = PickItems(view);
                        var items = source.ToArray();
                        description = $"{view.GetType().Name} of {key}: ExceptWith([{string.Join(", ", items)}])";
                        model.ExceptWith(view.Key, items);
                        view.ExceptWith(source);
                        break;
                    }

                    case 14:
                    {
                        var view = PickView(keyNumber, key);
                        var source = PickItems(view);
                        var items = source.ToArray();
                        description = $"{view.GetType().Name} of {key}: IntersectWith([{string.Join(", ", items)}])";
                        model.IntersectWith(view.Key, items);
                        view.IntersectWith(source);
                        break;
                    }

                    case 0:
                    case 1:
                    case 2:
                        description = $"RemoveItem({item})";
                        bool removed = model.Remove(item);

                        if (set.RemoveItem(item) != removed)
                            Fail(description, $"did not return {removed}");

                        break;
                    case 3:
                    case 4:
                        description = $"RemoveItem({item}, out key)";
                        bool wasPresent = model.Items.TryGetValue(item, out var expectedKey);
                        model.Remove(item);

                        if (set.RemoveItem(item, out var removedFromKey) != wasPresent)
                            Fail(description, $"did not return {wasPresent}");

                        if (wasPresent && !ReferenceOrValueEquals(removedFromKey, expectedKey))
                            Fail(description, $"gave the key {removedFromKey}");

                        break;
                    case 5:
                    case 6:
                        description = $"Remove({key}, {item})";
                        bool removedFromGroup = model.Remove(key, item);

                        if (set.Remove(key, item) != removedFromGroup)
                            Fail(description, $"did not return {removedFromGroup}");

                        break;
                    default:
                        description = $"RemoveGroup({key})";
                        bool removedGroup = model.RemoveGroup(key);

                        if (set.RemoveGroup(key) != removedGroup)
                            Fail(description, $"did not return {removedGroup}");

                        break;
                }
            }
            else
            {
                switch (random.Next(14))
                {
                    case 0:
                        description = "Clear()";
                        set.Clear();
                        model.Clear();
                        break;
                    case 1:
                    case 2:
                        description = "TrimExcess()";
                        set.TrimExcess();

                        if (!(set.ItemCapacity == set.ItemCount && set.GroupCapacity == set.Count))
                            Fail(description, "did not set the capacities to the counts");

                        break;
                    case 3:
                    case 4:
                        int groupCapacity = set.Count + random.Next(20);
                        int itemCapacity = set.ItemCount + random.Next(100);
                        description = $"TrimExcess({groupCapacity}, {itemCapacity})";
                        set.TrimExcess(groupCapacity, itemCapacity);

                        if (!(set.ItemCapacity == itemCapacity && set.GroupCapacity == groupCapacity))
                            Fail(description, "did not set the capacities");

                        break;
                    case 5:
                    case 6:
                    case 7:
                    case 8:
                    case 9:
                    case 10:
                        // From a group that is in the set, half of the time, to a key that may be in the set or not, or the same one.
                        if (model.Groups.Count > 0 && random.Next(2) == 0)
                            key = model.Groups.Keys.ElementAt(random.Next(model.Groups.Count));

                        var toKey = makeKey(random.Next(KeyRange));
                        description = $"MoveGroup({key}, {toKey})";
                        int moved = model.MoveGroup(key, toKey);
                        int actuallyMoved = set.MoveGroup(key, toKey);

                        if (actuallyMoved != moved)
                            Fail(description, $"returned {actuallyMoved}, expected {moved}");

                        break;
                    default:
                        int minGroupCapacity = random.Next(KeyRange * 2);
                        int minItemCapacity = random.Next(ItemRange * 2);
                        description = $"EnsureCapacity({minGroupCapacity}, {minItemCapacity})";
                        set.EnsureCapacity(minGroupCapacity, minItemCapacity);

                        if (!(set.ItemCapacity >= minItemCapacity && set.GroupCapacity >= minGroupCapacity))
                            Fail(description, "did not grow the set");

                        break;
                }
            }

            try
            {
                // The read-only views are compared with the set member by member every few operations, and looked at below every time.
                model.ShouldMatch(set, readOnlyViews: operation % 4 == 0);

                // Look for something that is probably not there, too.
                var probeItem = makeItem(random.Next(ItemRange));
                var probeKey = makeKey(random.Next(KeyRange));

                // Every held view has what its group has now, whatever happened since it was taken.
                foreach (var views in held)
                {
                    if (views is null)
                        continue;

                    model.Groups.TryGetValue(views.Group.Key, out var expectedItems);
                    expectedItems ??= [];
                    bool hasProbe = model.Contains(views.Group.Key, probeItem);

                    if (views.Group.Count != expectedItems.Count || !views.Group.SequenceEqual(expectedItems) || views.Group.Contains(probeItem) != hasProbe)
                        Fail(description, $"the held Group of {views.Group.Key} does not have the items of its group");

                    if (views.ReadOnly.Count != expectedItems.Count || !views.ReadOnly.SequenceEqual(expectedItems) ||
                        views.ReadOnly.Contains(probeItem) != hasProbe)
                    {
                        Fail(description, $"the held ReadOnlyGroup of {views.Group.Key} does not have the items of its group");
                    }

                    // The count is read on its own and again after the items, since each is what makes a caching group look for its group again.
                    if (views.Caching.Count != expectedItems.Count || !views.Caching.SequenceEqual(expectedItems) || views.Caching.Contains(probeItem) != hasProbe ||
                        views.Caching.Count != expectedItems.Count)
                    {
                        Fail(description, $"the held CachingGroup of {views.Group.Key} does not have the items of its group");
                    }

                    if (!views.ReadOnlyCaching.SequenceEqual(expectedItems) || views.ReadOnlyCaching.Count != expectedItems.Count ||
                        views.ReadOnlyCaching.Contains(probeItem) != hasProbe)
                    {
                        Fail(description, $"the held ReadOnlyCachingGroup of {views.Group.Key} does not have the items of its group");
                    }
                }

                bool hasItem = model.Items.TryGetValue(probeItem, out var itemKey);
                bool hasGroup = model.Groups.TryGetValue(probeKey, out var groupItems);
                int groupCount = groupItems?.Count ?? 0;

                if (set.ContainsItem(probeItem) != hasItem || readOnly.ContainsItem(probeItem) != hasItem || set.Items.Contains(probeItem) != hasItem)
                    Fail(description, $"ContainsItem({probeItem}) is not {hasItem}");

                if (set.TryGetGroupKey(probeItem, out _) != hasItem || readOnly.TryGetGroupKey(probeItem, out _) != hasItem)
                    Fail(description, $"TryGetGroupKey({probeItem}) is not {hasItem}");

                bool foundGroup = set.TryGetGroup(probeKey, out var probeGroup);
                bool foundReadOnlyGroup = readOnly.TryGetGroup(probeKey, out var readOnlyProbeGroup);

                if (foundGroup != hasGroup || foundReadOnlyGroup != hasGroup)
                    Fail(description, $"TryGetGroup({probeKey}) is not {hasGroup}");

                if (hasGroup
                    ? (probeGroup != set[probeKey] || readOnlyProbeGroup != readOnly[probeKey] || probeGroup.Count != groupCount || readOnlyProbeGroup.Count != groupCount)
                    : (probeGroup != default || readOnlyProbeGroup != default))
                {
                    Fail(description, $"TryGetGroup({probeKey}) did not give the group, or the default group for a key that is not in the set");
                }

                if (set.ContainsKey(probeKey) != hasGroup || readOnly.ContainsKey(probeKey) != hasGroup || set.Keys.Contains(probeKey) != hasGroup)
                    Fail(description, $"ContainsKey({probeKey}) is not {hasGroup}");

                if (set.GetItemCount(probeKey) != groupCount || readOnly.GetItemCount(probeKey) != groupCount)
                    Fail(description, $"GetItemCount({probeKey}) is wrong");

                if (set[probeKey].Count != groupCount || readOnly[probeKey].Count != groupCount)
                    Fail(description, $"this[{probeKey}].Count is wrong");

                if (set.Groups.Contains(set[probeKey]) != hasGroup)
                    Fail(description, $"Groups.Contains(this[{probeKey}]) is not {hasGroup}");

                if (!hasGroup && (set[probeKey].GetEnumerator().MoveNext() || readOnly[probeKey].Any()))
                    Fail(description, $"this[{probeKey}] enumerates items of a group that is not in the set");

                bool inGroup = hasItem && model.Groups.Comparer.Equals(itemKey!, probeKey);

                if (set.Contains(probeKey, probeItem) != inGroup || readOnly.Contains(probeKey, probeItem) != inGroup)
                    Fail(description, $"Contains({probeKey}, {probeItem}) is not {inGroup}");

                if (set[probeKey].Contains(probeItem) != inGroup || readOnly[probeKey].Contains(probeItem) != inGroup)
                    Fail(description, $"this[{probeKey}].Contains({probeItem}) is not {inGroup}");
            }
            catch (ShouldAssertException ex)
            {
                throw new ShouldAssertException($"Seed {seed}, operation {operation}, after {description}: {ex.Message}");
            }
        }
    }

    // The items as an array, a list, a collection that is neither, and a query: the forms that the members for several items read in different ways.
    private static IEnumerable<T> AsSource<T>(T[] items, int form) => form switch {
        0 => items,
        1 => new List<T>(items),
        2 => new LinkedList<T>(items),
        _ => items.Select(i => i),
    };

    private static bool ReferenceOrValueEquals<T>(T? x, T? y) => typeof(T).IsValueType ? EqualityComparer<T>.Default.Equals(x!, y!) : ReferenceEquals(x, y);

    private static void Fail(string description, string message) => throw new ShouldAssertException($"{description} {message}");

    // One view of each kind of the group of a key, all taken at the same moment.
    private sealed class HeldViews<TKey, TItem>(
        GroupedSet<TKey, TItem>.Group group,
        GroupedSet<TKey, TItem>.ReadOnlyGroup readOnly,
        GroupedSet<TKey, TItem>.CachingGroup caching,
        GroupedSet<TKey, TItem>.ReadOnlyCachingGroup readOnlyCaching)
        where TKey : notnull
        where TItem : notnull
    {
        public GroupedSet<TKey, TItem>.Group Group { get; } = group;

        public GroupedSet<TKey, TItem>.ReadOnlyGroup ReadOnly { get; } = readOnly;

        public GroupedSet<TKey, TItem>.CachingGroup Caching { get; } = caching;

        public GroupedSet<TKey, TItem>.ReadOnlyCachingGroup ReadOnlyCaching { get; } = readOnlyCaching;
    }
}
