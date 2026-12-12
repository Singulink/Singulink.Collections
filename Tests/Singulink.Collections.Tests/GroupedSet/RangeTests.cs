namespace Singulink.Collections.Tests.GroupedSet;

/// <summary>
/// Tests of the two members of the set that take several items: <c>TryAddRange</c> and <c>AddOrMoveRange</c>.
/// </summary>
[PrefixTestClass]
public class RangeTests
{
    // a: [1, 2, 4], b: [3], c: [5, 6].
    private static GroupedSet<string, int> Create(out GroupedSetModel<string, int> model)
    {
        var set = new GroupedSet<string, int>();
        model = new GroupedSetModel<string, int>();

        foreach (var (key, item) in new[] { ("a", 1), ("a", 2), ("b", 3), ("a", 4), ("c", 5), ("c", 6) })
        {
            set.Add(key, item);
            model.Add(key, item);
        }

        return set;
    }

    // The same items in every form that a caller may give them in, which are read in different ways.
    private static IEnumerable<(string Name, IEnumerable<int> Items)> Forms(params int[] items)
    {
        yield return ("array", items);
        yield return ("list", new List<int>(items));
        yield return ("derived list", new DerivedList(items));
        yield return ("queue", new Queue<int>(items));
        yield return ("read-only list", Array.AsReadOnly(items));
        yield return ("query", items.Select(i => i));
        yield return ("iterator", Iterate(items));

        if (items.Distinct().Count() == items.Length)
            yield return ("hash set", new HashSet<int>(items));
    }

    private static IEnumerable<int> Iterate(int[] items)
    {
        foreach (int item in items)
            yield return item;
    }

    private static IEnumerable<int> ThrowAfter(params int[] items)
    {
        foreach (int item in items)
            yield return item;

        throw new FormatException();
    }

    #region TryAddRange

    [TestMethod]
    public void TryAddRangeAddsTheItemsThatAreNotInTheSet()
    {
        // 10 and 11 are new, 2 is in the group, 3 is in another group and 10 comes twice.
        foreach (var (name, items) in Forms(10, 2, 3, 11, 10))
        {
            var set = Create(out var model);

            set.TryAddRange("a", items).ShouldBe(2, name);
            model.Add("a", 10, 11);

            // What was in the set stays where it was, and what is new comes at the end in the order it was given.
            set["a"].ToArray().ShouldBe([1, 2, 4, 10, 11], name);
            set["b"].ToArray().ShouldBe([3], name);
            model.ShouldMatch(set);

            // The same again adds nothing, and what was enumerating goes on.
            using var enumerator = set.GetEnumerator();
            set.TryAddRange("a", items).ShouldBe(0, name);
            set.TryAddRange("c", items).ShouldBe(0, name);
            enumerator.MoveNext().ShouldBeTrue(name);
            model.ShouldMatch(set);
        }
    }

    [TestMethod]
    public void TryAddRangeAddsAGroupThatIsNotInTheSet()
    {
        foreach (var (name, items) in Forms(20, 1, 21, 22))
        {
            var set = Create(out var model);
            string key = new('n', 2);
            var view = set["nn"];

            set.TryAddRange(key, items).ShouldBe(3, name);
            model.Add(key, 20, 21, 22);

            // The group has the key that the items were added with, and a view of that key shows them.
            set["nn"].ToArray().ShouldBe([20, 21, 22], name);
            set["nn"].Key.ShouldBeSameAs(key);
            view.ToArray().ShouldBe([20, 21, 22], name);
            model.ShouldMatch(set);

            // No group is added for items that are all in the set already.
            set.TryAddRange("other", new[] { 1, 20, 5 }).ShouldBe(0, name);
            set.ContainsKey("other").ShouldBeFalse(name);
            model.ShouldMatch(set);
        }
    }

    [TestMethod]
    public void TryAddRangeOfNoItemsChangesNothing()
    {
        foreach (var (name, items) in Forms())
        {
            var set = Create(out var model);
            using var enumerator = set.GetEnumerator();

            set.TryAddRange("a", items).ShouldBe(0, name);
            set.TryAddRange("new", items).ShouldBe(0, name);

            set.ContainsKey("new").ShouldBeFalse(name);
            enumerator.MoveNext().ShouldBeTrue(name);
            model.ShouldMatch(set);

            var empty = new GroupedSet<string, int>();
            empty.TryAddRange("new", items).ShouldBe(0, name);
            empty.Count.ShouldBe(0, name);
            empty.ItemCapacity.ShouldBe(0, name);
            empty.GroupCapacity.ShouldBe(0, name);
        }
    }

    [TestMethod]
    public void RangeMembersGrowTheSetAsAddingTheItemsOneByOneDoes()
    {
        // One new item among many that are in the set already is one item to make room for, however long the source is.
        int[] present = Enumerable.Range(0, 100).ToArray();
        int[] source = Enumerable.Range(0, 5000).Select(i => i == 0 ? 1000 : i % 100).ToArray();

        var single = new GroupedSet<string, int>(1, 100);
        single.TryAddRange("a", present).ShouldBe(100);
        single.ItemCapacity.ShouldBe(100);
        single.Add("a", 1000);

        var added = new GroupedSet<string, int>(1, 100);
        added.TryAddRange("a", present).ShouldBe(100);
        added.TryAddRange("a", source).ShouldBe(1);
        added.ItemCapacity.ShouldBe(single.ItemCapacity);

        var moved = new GroupedSet<string, int>(2, 100);
        moved.TryAddRange("a", present).ShouldBe(100);
        moved.AddOrMoveRange("b", new List<int>(source)).ShouldBe(101);
        moved.ItemCapacity.ShouldBe(single.ItemCapacity);

        // Many new items leave the capacity that adding them one by one leaves, which is never more than twice what they need.
        int[] items = Enumerable.Range(0, 1000).ToArray();
        var oneByOne = new GroupedSet<string, int>();

        foreach (int item in items)
            oneByOne.Add("a", item);

        var range = new GroupedSet<string, int>();
        range.TryAddRange("a", items).ShouldBe(1000);
        range.ItemCapacity.ShouldBe(oneByOne.ItemCapacity);
        range.ItemCapacity.ShouldBeLessThan(2000);
        range["a"].ToArray().ShouldBe(items);

        var movedRange = new GroupedSet<string, int>();
        movedRange.AddOrMoveRange("a", items).ShouldBe(1000);
        movedRange.ItemCapacity.ShouldBe(oneByOne.ItemCapacity);

        // A set that has the room does not grow, and neither does one that is given items that it has.
        var sized = new GroupedSet<string, int>(4, 1000);
        sized.TryAddRange("a", new List<int>(items)).ShouldBe(1000);
        sized.TryAddRange("b", items).ShouldBe(0);
        sized.AddOrMoveRange("b", items).ShouldBe(1000);
        sized.ItemCapacity.ShouldBe(1000);
        sized.GroupCapacity.ShouldBe(4);

        // Free entries between the ones in use count as room.
        for (int i = 0; i < 1000; i += 2)
            sized.RemoveItem(i);

        sized.TryAddRange("b", Enumerable.Range(2000, 500).ToArray()).ShouldBe(500);
        sized.ItemCapacity.ShouldBe(1000);
        sized.ItemCount.ShouldBe(1000);
    }

    [TestMethod]
    public void RangeMembersReadAListOfADerivedTypeAsTheCollectionThatItSaysItIs()
    {
        // A type that derives from List<T> can implement the collection interface again, as this one does: read as a collection, each of its items is
        // a thousand more than what the list holds. It is taken at its word, like any other collection.
        var set = Create(out var model);

        set.TryAddRange("a", new ShiftedList([1, 2, 10])).ShouldBe(3);
        model.Add("a", 1001, 1002, 1010);
        set["a"].ShouldBe([1, 2, 4, 1001, 1002, 1010]);
        model.ShouldMatch(set);

        set.AddOrMoveRange("b", new ShiftedList([1, 20])).ShouldBe(2);
        model.AddOrMove("b", 1001);
        model.AddOrMove("b", 1020);
        set["b"].ShouldBe([3, 1001, 1020]);
        set["a"].ShouldBe([1, 2, 4, 1002, 1010]);
        model.ShouldMatch(set);
    }

    [TestMethod]
    public void TryAddRangeWithANullItemChangesNothingAndOneThatFailsPartWayKeepsWhatItAdded()
    {
        // A null item is found before anything is added: an enumeration that is under way goes on.
        var strings = new GroupedSet<string, string>().With("a", "x");
        var stringModel = new GroupedSetModel<string, string>();
        stringModel.Add("a", "x");

        using (var groups = strings.GetEnumerator())
        {
            Should.Throw<ArgumentException>(() => strings.TryAddRange("a", ["y", "x", null!, "z"])).ParamName.ShouldBe("items");
            groups.MoveNext().ShouldBeTrue();
        }

        strings["a"].ShouldBe(["x"]);
        stringModel.ShouldMatch(strings);

        Should.Throw<ArgumentException>(() => strings.TryAddRange("b", new List<string> { null!, "z" })).ParamName.ShouldBe("items");
        strings.ContainsKey("b").ShouldBeFalse();
        stringModel.ShouldMatch(strings);

        Should.Throw<ArgumentNullException>(() => strings.TryAddRange("a", null!)).ParamName.ShouldBe("items");
        Should.Throw<ArgumentNullException>(() => strings.TryAddRange(null!, ["z"])).ParamName.ShouldBe("key");

        // A comparer that throws.
        var set = new GroupedSet<string, int>(null, new ThrowOn13Comparer()).With("a", 1, 2);
        var model = new GroupedSetModel<string, int>();
        model.Add("a", 1, 2);

        Should.Throw<FormatException>(() => set.TryAddRange("a", [3, 4, 13, 5]));
        Should.Throw<FormatException>(() => set.TryAddRange("b", new List<int> { 6, 13 }));
        model.Add("a", 3, 4);
        model.Add("b", 6);
        model.ShouldMatch(set);

        // A source that throws while it is read has not changed anything yet.
        using var enumerator = set.GetEnumerator();
        Should.Throw<FormatException>(() => set.TryAddRange("a", ThrowAfter(20, 21)));
        Should.Throw<FormatException>(() => set.TryAddRange("new", ThrowAfter(20, 21)));
        enumerator.MoveNext().ShouldBeTrue();
        model.ShouldMatch(set);
    }

    [TestMethod]
    public void TryAddRangeInvalidatesEnumeratorsIfItAddsAnything()
    {
        var set = Create(out _);
        using var groups = set.GetEnumerator();
        using var items = set["b"].GetEnumerator();

        set.TryAddRange("a", [1, 3, 5]).ShouldBe(0);
        groups.MoveNext().ShouldBeTrue();

        set.TryAddRange("a", [1, 10]).ShouldBe(1);
        Should.Throw<InvalidOperationException>(() => groups.MoveNext());
        Should.Throw<InvalidOperationException>(() => items.MoveNext());
    }

    [TestMethod]
    public void TryAddRangeTakesItemsThatAreReadFromTheSameSet()
    {
        // Whatever reads the set is copied before the set is changed, so a query over the group that the items go into ends where the group ended
        // before the call.
        var set = Create(out var model);

        set.TryAddRange("a", set["a"].Select(i => i + 100)).ShouldBe(3);
        model.Add("a", 101, 102, 104);
        set["a"].ShouldBe([1, 2, 4, 101, 102, 104]);
        model.ShouldMatch(set);

        set.TryAddRange("new", set.Items.Where(i => i < 100).Select(i => i + 200).OrderBy(i => i)).ShouldBe(6);
        model.Add("new", 201, 202, 203, 204, 205, 206);
        model.ShouldMatch(set);

        // The items of the set are in the set, whichever of its views gives them, so none of them is added.
        using (var enumerator = set.GetEnumerator())
        {
            set.TryAddRange("b", set["c"]).ShouldBe(0);
            set.TryAddRange("b", set["b"]).ShouldBe(0);
            set.TryAddRange("b", set["missing"]).ShouldBe(0);
            set.TryAddRange("b", set.Items).ShouldBe(0);
            set.TryAddRange("x", set.AsReadOnly()["a"]).ShouldBe(0);
            set.TryAddRange("x", set.Items.Where(i => i > 2)).ShouldBe(0);
            enumerator.MoveNext().ShouldBeTrue();
        }

        set.ContainsKey("x").ShouldBeFalse();
        model.ShouldMatch(set);

        // The items of a group of another set are just items.
        var other = new GroupedSet<string, int>().With("z", 300, 1, 301);
        set.TryAddRange("b", other["z"]).ShouldBe(2);
        model.Add("b", 300, 301);
        model.ShouldMatch(set);
        other["z"].ShouldBe([300, 1, 301]);
    }

    [TestMethod]
    public void TryAddRangeTakesAnArrayOfADerivedType()
    {
        // An array of strings is an array of objects too.
        var set = new GroupedSet<string, object>();
        string[] strings = ["x", "y"];

        set.TryAddRange("a", strings).ShouldBe(2);

        set["a"].ToArray().ShouldBe(["x", "y"]);
        set.ItemCount.ShouldBe(2);
    }

    #endregion

    #region AddOrMoveRange

    [TestMethod]
    public void AddOrMoveRangeAddsAndMovesAndCountsWhatItChanged()
    {
        foreach (var (name, items) in Forms(10, 3, 2, 5, 11))
        {
            var set = Create(out var model);

            // 10 and 11 are new, 3 and 5 are in other groups, and 2 is in the group already and stays where it is in it.
            set.AddOrMoveRange("a", items).ShouldBe(4, name);

            foreach (int item in new[] { 10, 3, 2, 5, 11 })
                model.AddOrMove("a", item);

            set["a"].ToArray().ShouldBe([1, 2, 4, 10, 3, 5, 11], name);
            set.ContainsKey("b").ShouldBeFalse(name);
            set["c"].ToArray().ShouldBe([6], name);
            model.ShouldMatch(set);

            // The same again changes nothing, and what was enumerating goes on.
            using var enumerator = set.GetEnumerator();
            set.AddOrMoveRange("a", items).ShouldBe(0, name);
            enumerator.MoveNext().ShouldBeTrue(name);
            model.ShouldMatch(set);
        }
    }

    [TestMethod]
    public void AddOrMoveRangeIntoAGroupThatIsNotInTheSetAddsTheGroup()
    {
        foreach (var (name, items) in Forms(6, 10, 1))
        {
            var set = Create(out var model);
            string key = new('n', 2);
            var view = set["nn"];

            set.AddOrMoveRange(key, items).ShouldBe(3, name);

            foreach (int item in new[] { 6, 10, 1 })
                model.AddOrMove(key, item);

            view.ToArray().ShouldBe([6, 10, 1], name);
            set["nn"].Key.ShouldBeSameAs(key);
            model.ShouldMatch(set);
        }
    }

    [TestMethod]
    public void AddOrMoveRangeCountsAnItemThatIsGivenTwiceOnce()
    {
        var set = Create(out var model);

        set.AddOrMoveRange("b", [10, 1, 10, 1, 3, 3]).ShouldBe(2);
        model.AddOrMove("b", 10);
        model.AddOrMove("b", 1);

        set["b"].ShouldBe([3, 10, 1]);
        model.ShouldMatch(set);
    }

    [TestMethod]
    public void AddOrMoveRangeOfNoItemsChangesNothing()
    {
        foreach (var (name, items) in Forms())
        {
            var set = Create(out var model);
            using var enumerator = set.GetEnumerator();

            set.AddOrMoveRange("a", items).ShouldBe(0, name);
            set.AddOrMoveRange("new", items).ShouldBe(0, name);

            set.ContainsKey("new").ShouldBeFalse(name);
            enumerator.MoveNext().ShouldBeTrue(name);
            model.ShouldMatch(set);
        }
    }

    [TestMethod]
    public void AddOrMoveRangeRemovesTheGroupsThatItEmpties()
    {
        var set = Create(out var model);
        var b = set["b"];
        var c = set["c"];

        set.AddOrMoveRange("a", new List<int> { 5, 3, 6 }).ShouldBe(3);
        model.AddOrMove("a", 5);
        model.AddOrMove("a", 3);
        model.AddOrMove("a", 6);

        set.Count.ShouldBe(1);
        set["a"].ShouldBe([1, 2, 4, 5, 3, 6]);
        b.Count.ShouldBe(0);
        c.ToArray().ShouldBeEmpty();
        model.ShouldMatch(set);

        // The groups that are gone are added again, which their views show.
        set.AddOrMoveRange("c", [6, 20]).ShouldBe(2);
        model.AddOrMove("c", 6);
        model.AddOrMove("c", 20);
        c.ShouldBe([6, 20]);
        model.ShouldMatch(set);
    }

    [TestMethod]
    public void AddOrMoveRangeWithANullItemChangesNothingAndOneThatFailsPartWayKeepsWhatItDid()
    {
        // A null item is found before anything is added or moved: an enumeration that is under way goes on.
        var strings = new GroupedSet<string, string>().With("a", "x").With("b", "y");
        var stringModel = new GroupedSetModel<string, string>();
        stringModel.Add("a", "x");
        stringModel.Add("b", "y");

        using (var groups = strings.GetEnumerator())
        {
            Should.Throw<ArgumentException>(() => strings.AddOrMoveRange("a", ["n", "y", null!, "z"])).ParamName.ShouldBe("items");
            groups.MoveNext().ShouldBeTrue();
        }

        strings["a"].ShouldBe(["x"]);
        strings["b"].ShouldBe(["y"]);
        strings.ContainsItem("n").ShouldBeFalse();
        stringModel.ShouldMatch(strings);

        Should.Throw<ArgumentNullException>(() => strings.AddOrMoveRange("a", null!)).ParamName.ShouldBe("items");
        Should.Throw<ArgumentNullException>(() => strings.AddOrMoveRange(null!, ["z"])).ParamName.ShouldBe("key");

        // A comparer that throws.
        var set = new GroupedSet<string, int>(null, new ThrowOn13Comparer()).With("a", 1, 2).With("b", 3);
        var model = new GroupedSetModel<string, int>();
        model.Add("a", 1, 2);
        model.Add("b", 3);

        Should.Throw<FormatException>(() => set.AddOrMoveRange("a", new List<int> { 10, 3, 13, 11 }));
        model.AddOrMove("a", 10);
        model.AddOrMove("a", 3);

        set["a"].ShouldBe([1, 2, 10, 3]);
        model.ShouldMatch(set);

        // A source that throws while it is read has not changed anything yet.
        using var enumerator = set.GetEnumerator();
        Should.Throw<FormatException>(() => set.AddOrMoveRange("a", ThrowAfter(20, 21)));
        enumerator.MoveNext().ShouldBeTrue();
        model.ShouldMatch(set);
    }

    [TestMethod]
    public void AddOrMoveRangeOfAGroupOfTheSetDoesWhatMoveGroupDoes()
    {
        // Into a group that is in the set: the items come after the ones that it has, and it keeps the key that the set holds for it.
        var set = Create(out var model);
        var moved = Create(out _);
        string stored = set["c"].Key;

        set.AddOrMoveRange("c", set["a"]).ShouldBe(3);
        moved.MoveGroup("a", "c").ShouldBe(3);
        model.MoveGroup("a", "c");

        set["c"].ShouldBe([5, 6, 1, 2, 4]);
        set["c"].ToArray().ShouldBe(moved["c"].ToArray());
        set["c"].Key.ShouldBeSameAs(stored);
        set.ContainsKey("a").ShouldBeFalse();
        set.Keys.ShouldBe(moved.Keys);
        model.ShouldMatch(set);

        // Into a group that is not in the set, which gets the key that was given.
        string key = new('n', 2);
        set.AddOrMoveRange(key, set["c"]).ShouldBe(5);
        moved.MoveGroup("c", "nn").ShouldBe(5);
        model.MoveGroup("c", key);

        set["nn"].ShouldBe([5, 6, 1, 2, 4]);
        set["nn"].ToArray().ShouldBe(moved["nn"].ToArray());
        set["nn"].Key.ShouldBeSameAs(key);
        set.GroupKeyOf(5).ShouldBeSameAs(key);
        set.Keys.ShouldBe(moved.Keys);
        model.ShouldMatch(set);

        // The group as the read-only wrapper gives it, and as a view that was taken before the groups changed, do the same.
        var held = set["nn"];
        set.Add("later", 99);
        model.Add("later", 99);

        set.AddOrMoveRange("b", set.AsReadOnly()["nn"]).ShouldBe(5);
        model.MoveGroup("nn", "b");
        set["b"].ShouldBe([3, 5, 6, 1, 2, 4]);
        held.Count.ShouldBe(0);
        model.ShouldMatch(set);

        var heldB = set["b"];
        set.RemoveGroup("later");
        model.RemoveGroup("later");
        set.AddOrMoveRange("d", heldB).ShouldBe(6);
        model.MoveGroup("b", "d");
        set.Count.ShouldBe(1);
        model.ShouldMatch(set);

        // A group with no items moves nothing, and adds no group.
        set.AddOrMoveRange("x", set["missing"]).ShouldBe(0);
        set.AddOrMoveRange("d", set["missing"]).ShouldBe(0);
        set.AddOrMoveRange("x", default(GroupedSet<string, int>.Group)).ShouldBe(0);
        set.ContainsKey("x").ShouldBeFalse();
        model.ShouldMatch(set);
    }

    [TestMethod]
    public void EveryKindOfViewOfAGroupOfTheSetIsTakenAsThatGroup()
    {
        // The struct, the read-only struct and the two caching classes, each as the items for both members.
        var views = new (string Name, Func<GroupedSet<string, int>, string, IEnumerable<int>> Get)[] {
            ("Group", (s, k) => s[k]),
            ("ReadOnlyGroup", (s, k) => s.AsReadOnly()[k]),
            ("CachingGroup", (s, k) => s[k].AsCaching()),
            ("ReadOnlyCachingGroup", (s, k) => s.AsReadOnly()[k].AsCaching()),
            ("CachingGroup of an interface", (s, k) => ((ISetDictionary<string, int>)s)[k]),
            ("ReadOnlyCachingGroup of an interface", (s, k) => ((IReadOnlySetDictionary<string, int>)s.AsReadOnly())[k]),
        };

        foreach (var (name, get) in views)
        {
            var set = Create(out var model);
            string stored = set["c"].Key;

            // Nothing of it can be added, and the group itself has nowhere to move to: nothing changes.
            using (var enumerator = set.GetEnumerator())
            {
                set.TryAddRange("b", get(set, "a")).ShouldBe(0, name);
                set.TryAddRange("x", get(set, "missing")).ShouldBe(0, name);
                set.AddOrMoveRange("a", get(set, "a")).ShouldBe(0, name);
                set.AddOrMoveRange("x", get(set, "missing")).ShouldBe(0, name);
                enumerator.MoveNext().ShouldBeTrue(name);
            }

            // Into a group that is in the set, which keeps its key.
            set.AddOrMoveRange("c", get(set, "a")).ShouldBe(3, name);
            model.MoveGroup("a", "c");
            set["c"].ShouldBe([5, 6, 1, 2, 4]);
            set["c"].Key.ShouldBeSameAs(stored, name);
            model.ShouldMatch(set);

            // To a key that is not in the set, which the group takes.
            string key = new('n', 2);
            set.AddOrMoveRange(key, get(set, "c")).ShouldBe(5, name);
            model.MoveGroup("c", key);
            set["nn"].ShouldBe([5, 6, 1, 2, 4]);
            set["nn"].Key.ShouldBeSameAs(key, name);
            model.ShouldMatch(set);

            // A view of a group of another set is items like any other.
            var other = Create(out _);
            set.TryAddRange("b", get(other, "c")).ShouldBe(0, name);
            set.AddOrMoveRange("b", get(other, "c")).ShouldBe(2, name);
            model.AddOrMove("b", 5);
            model.AddOrMove("b", 6);
            set["b"].ShouldBe([3, 5, 6]);
            other["c"].ShouldBe([5, 6]);
            model.ShouldMatch(set);
        }
    }

    [TestMethod]
    public void AddOrMoveRangeOfTheGroupItselfChangesNothing()
    {
        var set = Create(out var model);
        using var enumerator = set.GetEnumerator();

        set.AddOrMoveRange("a", set["a"]).ShouldBe(0);
        set.AddOrMoveRange("a", set.AsReadOnly()["a"]).ShouldBe(0);
        set.AddOrMoveRange("missing", set["missing"]).ShouldBe(0);

        enumerator.MoveNext().ShouldBeTrue();
        set["a"].ShouldBe([1, 2, 4]);
        set.ContainsKey("missing").ShouldBeFalse();
        model.ShouldMatch(set);
    }

    [TestMethod]
    public void AddOrMoveRangeTakesItemsThatAreReadFromTheSameSet()
    {
        // Every item of the set into one group.
        var set = Create(out var model);

        set.AddOrMoveRange("b", set.Items).ShouldBe(5);

        set.Count.ShouldBe(1);
        set["b"].Count.ShouldBe(6);
        set["b"].First().ShouldBe(3);
        set["b"].OrderBy(i => i).ShouldBe([1, 2, 3, 4, 5, 6]);

        foreach (int item in set["b"].ToArray())
            model.AddOrMove("b", item);

        model.ShouldMatch(set);

        // A query over the group that the items go into, which the call would otherwise read while it grows.
        set.AddOrMoveRange("b", set["b"].Select(i => i + 100)).ShouldBe(6);
        set["b"].Count.ShouldBe(12);

        // A query that picks the items of other groups, and one over the group that they are taken out of.
        var other = Create(out var otherModel);

        other.AddOrMoveRange("new", other.Items.Where(i => i % 2 == 0).OrderBy(i => i)).ShouldBe(3);
        otherModel.AddOrMove("new", 2);
        otherModel.AddOrMove("new", 4);
        otherModel.AddOrMove("new", 6);
        other["new"].ShouldBe([2, 4, 6]);
        otherModel.ShouldMatch(other);

        other.AddOrMoveRange("b", other["new"].Where(i => i > 2)).ShouldBe(2);
        otherModel.AddOrMove("b", 4);
        otherModel.AddOrMove("b", 6);
        other["b"].ShouldBe([3, 4, 6]);
        other["new"].ShouldBe([2]);
        otherModel.ShouldMatch(other);

        // The items of a group of another set are just items, and that group stays as it is.
        var third = new GroupedSet<string, int>().With("z", 5, 300);
        other.AddOrMoveRange("a", third["z"]).ShouldBe(2);
        otherModel.AddOrMove("a", 5);
        otherModel.AddOrMove("a", 300);
        otherModel.ShouldMatch(other);
        third["z"].ShouldBe([5, 300]);
    }

    [TestMethod]
    public void AddOrMoveRangeInvalidatesEnumeratorsIfItChangesAnything()
    {
        var set = Create(out _);
        using var groups = set.GetEnumerator();
        using var items = set["c"].GetEnumerator();

        set.AddOrMoveRange("a", [1, 2, 4]).ShouldBe(0);
        groups.MoveNext().ShouldBeTrue();

        set.AddOrMoveRange("a", [1, 3]).ShouldBe(1);
        Should.Throw<InvalidOperationException>(() => groups.MoveNext());
        Should.Throw<InvalidOperationException>(() => items.MoveNext());
    }

    [TestMethod]
    public void AddOrMoveRangeOfManyItemsAcrossGrowth()
    {
        var set = new GroupedSet<int, int>();
        var model = new GroupedSetModel<int, int>();

        for (int i = 0; i < 300; i++)
        {
            set.Add(i % 10, i);
            model.Add(i % 10, i);
        }

        // New items, items of every other group and items of the group itself, mixed, into a group that is there and into one that is not.
        int[] items = Enumerable.Range(0, 600).Select(i => (i * 7) % 600).ToArray();
        int expected = items.Count(i => i >= 300 || i % 10 != 3);

        set.AddOrMoveRange(3, items).ShouldBe(expected);

        foreach (int item in items)
            model.AddOrMove(3, item);

        set.Count.ShouldBe(1);
        model.ShouldMatch(set);

        set.AddOrMoveRange(99, new List<int>(items)).ShouldBe(600);

        foreach (int item in items)
            model.AddOrMove(99, item);

        set[99].ToArray().ShouldBe(items);
        model.ShouldMatch(set);
    }

    [TestMethod]
    public void RangeMembersAreOnTheSetOnly()
    {
        typeof(GroupedSet<string, int>).GetMethods().Count(m => m.Name is "TryAddRange" or "AddOrMoveRange").ShouldBe(2);
        typeof(GroupedSet<string, int>).GetMethod("AddRange").ShouldBeNull();
        typeof(GroupedSet<string, int>.Group).GetMethods().ShouldNotContain(m => m.Name.Contains("Range"));
        typeof(ReadOnlyGroupedSet<string, int>).GetMethods().ShouldNotContain(m => m.Name.Contains("Range"));
    }

    #endregion

    private sealed class DerivedList(IEnumerable<int> items) : List<int>(items);

    // A list that is another collection when it is read through the collection interface.
    private sealed class ShiftedList(IEnumerable<int> items) : List<int>(items), ICollection<int>
    {
        void ICollection<int>.CopyTo(int[] array, int arrayIndex)
        {
            for (int i = 0; i < Count; i++)
                array[arrayIndex + i] = this[i] + 1000;
        }
    }

    private sealed class ThrowOn13Comparer : IEqualityComparer<int>
    {
        public bool Equals(int x, int y) => x == y;

        public int GetHashCode(int obj) => obj == 13 ? throw new FormatException() : obj;
    }
}
