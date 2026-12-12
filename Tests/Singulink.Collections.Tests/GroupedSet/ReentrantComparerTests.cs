namespace Singulink.Collections.Tests.GroupedSet;

/// <summary>
/// Tests that a member that changes the set leaves its tables sound when a comparer changes the set under it: the member throws and changes nothing.
/// </summary>
[PrefixTestClass]
public class ReentrantComparerTests
{
    // The messages of the two exceptions that a member that changes the set may throw when the set is changed under it. The second is for a lookup that
    // the change sends around in circles.
    private const string ChangedMessage = "The collection was changed while an operation on it was in progress";
    private const string ConcurrentMessage = "Operations that change a collection must not run at the same time";

    // a: [1, 2], b: [3].
    private static GroupedSet<string, int> Create(out HookComparer<string> keyComparer, out HookComparer<int> itemComparer)
    {
        keyComparer = new HookComparer<string>();
        itemComparer = new HookComparer<int>();

        return new GroupedSet<string, int>(keyComparer, itemComparer).With("a", 1, 2).With("b", 3);
    }

    private static GroupedSetModel<string, int> Model(params (string Key, int[] Items)[] groups)
    {
        var model = new GroupedSetModel<string, int>();

        foreach (var (key, items) in groups)
            model.Add(key, items);

        return model;
    }

    private static void ShouldThrowChanged(string name, Action action)
    {
        try
        {
            action();
        }
        catch (InvalidOperationException ex)
        {
            ex.Message.ShouldStartWith(ChangedMessage, customMessage: name);
            return;
        }

        throw new ShouldAssertException($"{name} did not throw.");
    }

    [TestMethod]
    public void MembersThatChangeTheSetThrowIfItChangedDuringTheirLookup()
    {
        // The comparer takes away what the member is looking up, by item or by key.
        var cases = new (string Name, bool ByItem, Action<GroupedSet<string, int>> Change)[] {
            ("Remove(key, item)", true, s => s.Remove("a", 1)),
            ("RemoveItem(item)", true, s => s.RemoveItem(1)),
            ("RemoveItem(item, out key)", true, s => s.RemoveItem(1, out _)),
            ("TryAdd(key, item, out actualKey) of an item in the set", true, s => s.TryAdd("b", 1, out _)),
            ("Add of an item in the set", true, s => s.Add("a", 1)),
            ("AddOrMove of an item in the set", true, s => s.AddOrMove("b", 1)),
            ("RemoveGroup", false, s => s.RemoveGroup("a")),
            ("MoveGroup to a group in the set", false, s => s.MoveGroup("a", "b")),
            ("MoveGroup to a new key", false, s => s.MoveGroup("a", "c")),
            ("Add", false, s => s.Add("a", 9)),
            ("TryAdd", false, s => s.TryAdd("a", 9)),
            ("AddOrMove", false, s => s.AddOrMove("a", 9)),
        };

        foreach (var (name, byItem, change) in cases)
        {
            var set = Create(out var keyComparer, out var itemComparer);

            if (byItem)
                itemComparer.OnEquals = () => set.RemoveItem(1);
            else
                keyComparer.OnEquals = () => set.RemoveGroup("a");

            ShouldThrowChanged(name, () => change(set));

            // The change that the comparer made stands, and nothing else happened.
            if (byItem)
                Model(("a", [2]), ("b", [3])).ShouldMatch(set);
            else
                Model(("b", [3])).ShouldMatch(set);
        }
    }

    [TestMethod]
    public void MembersForSeveralItemsThrowIfTheSetChangedDuringTheirLookup()
    {
        // The comparer takes away the group that the items go to while its key is looked up.
        var byKey = new (string Name, Action<GroupedSet<string, int>> Change)[] {
            ("TryAddRange", s => s.TryAddRange("a", [9])),
            ("TryAddRange of a list", s => s.TryAddRange("a", new List<int> { 9, 10 })),
            ("AddOrMoveRange", s => s.AddOrMoveRange("a", [9, 3])),
            ("AddOrMoveRange of a query", s => s.AddOrMoveRange("a", new[] { 9, 3 }.Select(i => i))),
        };

        foreach (var (name, change) in byKey)
        {
            var set = Create(out var keyComparer, out _);
            keyComparer.OnEquals = () => set.RemoveGroup("a");

            ShouldThrowChanged(name, () => change(set));
            Model(("b", [3])).ShouldMatch(set);
        }

        // The comparer takes an item away while one of the items is looked up, which is the second one here: what was done up to then stays.
        var byItem = new (string Name, Action<GroupedSet<string, int>> Change, int[] ItemsOfB)[] {
            ("TryAddRange", s => s.TryAddRange("b", [9, 1, 10]), [3, 9]),
            ("AddOrMoveRange", s => s.AddOrMoveRange("b", [9, 1, 10]), [3, 9]),
            ("AddOrMoveRange that moves", s => s.AddOrMoveRange("b", new List<int> { 2, 1, 10 }), [3, 2]),
        };

        foreach (var (name, change, itemsOfB) in byItem)
        {
            var set = Create(out _, out var itemComparer);

            // The first item is not compared with anything unless it is in the set, so the comparison that takes the item away is of the second one.
            itemComparer.OnEquals = itemsOfB[1] == 2 ? null : () => set.RemoveItem(1);

            if (itemsOfB[1] == 2)
            {
                // The first item is in the set here, and its comparison arms the next one.
                itemComparer.OnEquals = () => itemComparer.OnEquals = () => set.RemoveItem(1);
            }

            ShouldThrowChanged(name, () => change(set));

            if (itemsOfB[1] == 2)
                Model(("b", itemsOfB)).ShouldMatch(set);
            else
                Model(("a", [2]), ("b", itemsOfB)).ShouldMatch(set);
        }

        // A group of the set is moved as a whole, during which the key that it goes to is looked up.
        var whole = Create(out var wholeComparer, out _);
        var source = whole["a"];
        wholeComparer.OnEquals = () => whole.Add("x", 100);

        ShouldThrowChanged("AddOrMoveRange of a group", () => whole.AddOrMoveRange("b", source));
        Model(("a", [1, 2]), ("b", [3]), ("x", [100])).ShouldMatch(whole);
    }

    public static IEnumerable<object[]> Seeds => Enumerable.Range(0, 10).Select(seed => new object[] { seed });

    [TestMethod]
    [DynamicData(nameof(Seeds))]
    public void RandomChangesWithAComparerThatChangesTheSetKeepItSound(int seed)
    {
        // A long sequence of random changes during some of which the comparer makes a random change of its own. If the comparer changed the set, the
        // member itself changes nothing and may only throw the exception for a change under an operation. The model and the invariants of the set are
        // checked after every step. The comparers put everything in four buckets, so that a lookup compares with several entries and the change comes at
        // any point of it.
        const int Operations = 4000;
        const int KeyRange = 12;
        const int ItemRange = 60;

        var random = new Random(seed);
        var keyComparer = new FewBucketsComparer();
        var itemComparer = new FewBucketsComparer();
        var set = new GroupedSet<int, int>(keyComparer, itemComparer);
        var model = new GroupedSetModel<int, int>();
        var held = new GroupedSet<int, int>.Group[KeyRange];

        for (int i = 0; i < KeyRange; i++)
            held[i] = set[i];

        bool changed = false;

        // The change that a comparer makes: it goes to the set and to the model, and says whether it changed the set (or moved its entries around).
        void Change()
        {
            // One change for each operation: what the change itself compares is left alone.
            keyComparer.OnEquals = null;
            itemComparer.OnEquals = null;

            int key = random.Next(KeyRange);
            int item = random.Next(ItemRange);

            switch (random.Next(8))
            {
                case 0:
                case 1:
                    set.TryAdd(key, item);
                    changed = model.TryAdd(key, item);
                    break;
                case 2:
                case 3:
                    set.RemoveItem(item);
                    changed = model.Remove(item);
                    break;
                case 4:
                    set.RemoveGroup(key);
                    changed = model.RemoveGroup(key);
                    break;
                case 5:
                    changed = !model.Items.TryGetValue(item, out int oldKey) || oldKey != key;
                    set.AddOrMove(key, item);
                    model.AddOrMove(key, item);
                    break;
                case 6:
                    // Always other capacities than now, so that the entries are always moved.
                    set.TrimExcess(set.GroupCapacity == set.Count ? set.Count + 1 : set.Count, set.ItemCount + random.Next(1, 8));
                    changed = true;
                    break;
                default:
                    changed = model.Items.Count > 0;
                    set.Clear();
                    model.Clear();
                    break;
            }
        }

        for (int operation = 0; operation < Operations; operation++)
        {
            int key = random.Next(KeyRange);
            int item = random.Next(ItemRange);
            int kind = random.Next(13);
            string description = $"operation {operation} (kind {kind}, key {key}, item {item})";

            if (random.Next(20) == 0)
                held[key] = set[key];

            // The view is got before the comparer is armed: only members that change the set run with a comparer that does. The members for several
            // items are left alone too: what such a call has done when the set changes under it depends on how far it got.
            var view = random.Next(2) == 0 ? held[key] : set[key];
            int otherItem = (item + 7) % ItemRange;
            int otherKey = item % KeyRange;
            changed = false;

            if (random.Next(3) != 0 && kind is < 8 or > 10)
            {
                keyComparer.OnEquals = Change;
                itemComparer.OnEquals = Change;
            }

            bool? result = null;
            int moved = -1;
            bool threwChanged = false;
            bool threwArgument = false;

            try
            {
                switch (kind)
                {
                    case 0: result = set.Add(key, item); break;
                    case 1: result = set.TryAdd(key, item); break;
                    case 2: result = set.TryAdd(key, item, out _); break;
                    case 3: set.AddOrMove(key, item); break;
                    case 4: result = set.RemoveItem(item); break;
                    case 5: result = set.RemoveItem(item, out _); break;
                    case 6: result = set.Remove(key, item); break;
                    case 7: result = set.RemoveGroup(key); break;
                    case 8: moved = set.TryAddRange(key, [item, otherItem]); break;
                    case 9: moved = set.AddOrMoveRange(key, new List<int> { item, otherItem }); break;
                    case 10: moved = set.AddOrMoveRange(otherKey, view); break;
                    default: moved = set.MoveGroup(key, otherKey); break;
                }
            }
            catch (InvalidOperationException ex) when (ex.Message.StartsWith(ChangedMessage, StringComparison.Ordinal) ||
                ex.Message.StartsWith(ConcurrentMessage, StringComparison.Ordinal))
            {
                threwChanged = true;
            }
            catch (ArgumentException)
            {
                threwArgument = true;
            }
            finally
            {
                keyComparer.OnEquals = null;
                itemComparer.OnEquals = null;
            }

            try
            {
                if (threwChanged && !changed)
                    throw new ShouldAssertException("threw for a change that did not happen");

                if (!changed)
                {
                    // Nothing got in between, so the member did what it does, which the model does too.
                    int viewKey = view.Key;
                    bool inSet = model.Items.ContainsKey(item);
                    bool? expected = null;

                    switch (kind)
                    {
                        case 0:
                            bool inOtherGroup = model.IsInOtherGroup(key, item);

                            if (threwArgument != inOtherGroup)
                                throw new ShouldAssertException(inOtherGroup ? "Add of an item in another group did not throw" : "Add threw");

                            if (!inOtherGroup)
                                expected = model.TryAdd(key, item);

                            threwArgument = false;
                            break;
                        case 1:
                        case 2:
                            expected = model.TryAdd(key, item);
                            break;
                        case 3:
                            model.AddOrMove(key, item);
                            break;
                        case 4:
                        case 5:
                            expected = model.Remove(item);
                            break;
                        case 6:
                            expected = model.Remove(key, item);
                            break;
                        case 7:
                            expected = model.RemoveGroup(key);
                            break;
                        default:
                            int expectedMoved = 0;

                            if (kind == 8)
                            {
                                expectedMoved = (model.TryAdd(key, item) ? 1 : 0) + (model.TryAdd(key, otherItem) ? 1 : 0);
                            }
                            else if (kind == 9)
                            {
                                foreach (int moving in new[] { item, otherItem })
                                {
                                    if (!(model.Items.TryGetValue(moving, out int currentKey) && currentKey == key))
                                        expectedMoved++;

                                    model.AddOrMove(key, moving);
                                }
                            }
                            else
                            {
                                expectedMoved = model.MoveGroup(kind == 10 ? viewKey : key, otherKey);
                            }

                            if (moved != expectedMoved)
                                throw new ShouldAssertException($"added or moved {moved} items, expected {expectedMoved}");

                            break;
                    }

                    if (threwArgument)
                        throw new ShouldAssertException("threw ArgumentException");

                    if (expected != result)
                        throw new ShouldAssertException($"returned {result}, expected {expected}");
                }

                model.ShouldMatch(set, readOnlyViews: operation % 8 == 0);
            }
            catch (ShouldAssertException ex)
            {
                throw new ShouldAssertException($"Seed {seed}, {description}, comparer changed the set: {changed}: {ex.Message}");
            }
        }
    }

    /// <summary>
    /// A comparer whose next comparison runs an action first, once.
    /// </summary>
    private sealed class HookComparer<T> : IEqualityComparer<T> where T : notnull
    {
        public Action? OnEquals { get; set; }

        public bool Equals(T? x, T? y)
        {
            var action = OnEquals;
            OnEquals = null;
            action?.Invoke();

            return EqualityComparer<T>.Default.Equals(x!, y!);
        }

        public int GetHashCode(T obj) => obj.GetHashCode();
    }

    /// <summary>
    /// As <see cref="HookComparer{T}"/> for integers, with hash codes that put everything in four buckets.
    /// </summary>
    private sealed class FewBucketsComparer : IEqualityComparer<int>
    {
        public Action? OnEquals { get; set; }

        public bool Equals(int x, int y)
        {
            var action = OnEquals;
            OnEquals = null;
            action?.Invoke();

            return x == y;
        }

        public int GetHashCode(int obj) => obj & 3;
    }
}
