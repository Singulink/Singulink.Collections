namespace Singulink.Collections.Tests.GroupedSet;

/// <summary>
/// Tests of the members that change a group through a view of it. Every test runs for each kind of view that can change its group: the struct, the caching
/// class, and both as the interfaces give them.
/// </summary>
[PrefixTestClass]
public class GroupWriteTests
{
    private const string Struct = "Group";
    private const string Caching = "CachingGroup";
    private const string BoxedStruct = "Group as IKeyedSet";
    private const string SetDictionary = "ISetDictionary indexer";
    private const string CollectionDictionary = "ICollectionDictionary indexer";

    public static IEnumerable<object[]> Views => [[Struct], [Caching], [BoxedStruct], [SetDictionary], [CollectionDictionary]];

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

    /// <summary>
    /// Runs a test on the view of the specified kind of the group of a key. The struct and the caching class are given as their own types, so that their
    /// own members are the ones that are called.
    /// </summary>
    private static void With(string view, GroupedSet<string, int> set, string key, ViewTest test)
    {
        switch (view)
        {
            case Struct:
                test.Run(set[key]);
                break;
            case Caching:
                test.Run(set[key].AsCaching());
                break;
            case BoxedStruct:
                test.Run<IKeyedSet<string, int>>(set[key]);
                break;
            case SetDictionary:
                test.Run(((ISetDictionary<string, int>)set)[key]);
                break;
            default:
                test.Run((IKeyedSet<string, int>)((ICollectionDictionary<string, int>)set)[key]);
                break;
        }
    }

    private abstract class ViewTest
    {
        public abstract void Run<TGroup>(TGroup group) where TGroup : IKeyedSet<string, int>;
    }

    private static int[] ItemsOf<TGroup>(TGroup group) where TGroup : IKeyedSet<string, int> => ((IEnumerable<int>)group).ToArray();

    #region Add

    [TestMethod]
    [DynamicData(nameof(Views))]
    public void AddSaysWhetherTheItemWasAddedAndThrowsForAnItemOfAnotherGroup(string view)
    {
        var set = Create(out var model);
        With(view, set, "a", new AddTest(set, model));
        model.ShouldMatch(set);
    }

    private sealed class AddTest(GroupedSet<string, int> set, GroupedSetModel<string, int> model) : ViewTest
    {
        public override void Run<TGroup>(TGroup group)
        {
            // An item that is not in the set is added at the end of the group.
            group.Add(10).ShouldBeTrue();
            model.Add("a", 10);
            ItemsOf(group).ShouldBe([1, 2, 4, 10]);
            set.GroupKeyOf(10).ShouldBe("a");
            model.ShouldMatch(set);

            // An item that is in this group is not added. False says exactly that, and nothing changes: an enumeration that is under way goes on.
            using (var groups = set.GetEnumerator())
            {
                groups.MoveNext().ShouldBeTrue();
                group.Add(1).ShouldBeFalse();
                group.Add(10).ShouldBeFalse();
                ((ICollection<int>)group).Add(2);
                groups.MoveNext().ShouldBeTrue();
            }

            ItemsOf(group).ShouldBe([1, 2, 4, 10]);
            model.ShouldMatch(set);

            // An item that is in a different group is an error, and stays where it is.
            using (var groups = set.GetEnumerator())
            {
                groups.MoveNext().ShouldBeTrue();
                AddFailures.ShouldThrowItemInOtherGroup(() => group.Add(3));
                AddFailures.ShouldThrowItemInOtherGroup(() => ((ICollection<int>)group).Add(5));
                groups.MoveNext().ShouldBeTrue();
            }

            set.GroupKeyOf(3).ShouldBe("b");
            set.GroupKeyOf(5).ShouldBe("c");
            ItemsOf(group).ShouldBe([1, 2, 4, 10]);
            model.ShouldMatch(set);

            // The member that returns nothing adds as well.
            ((ICollection<int>)group).Add(11);
            model.Add("a", 11);
            ItemsOf(group).ShouldBe([1, 2, 4, 10, 11]);
            group.Count.ShouldBe(5);
            model.ShouldMatch(set);
        }
    }

    [TestMethod]
    [DynamicData(nameof(Views))]
    public void AddToAGroupThatIsNotInTheSetAddsTheGroupWithTheKeyOfTheView(string view)
    {
        var set = new GroupedSet<string, int>(StringComparer.OrdinalIgnoreCase, null).With("a", 1);
        string key = new('n', 3);

        With(view, set, key, new AddGroupTest(set, key));
    }

    private sealed class AddGroupTest(GroupedSet<string, int> set, string key) : ViewTest
    {
        public override void Run<TGroup>(TGroup group)
        {
            group.Key.ShouldBeSameAs(key);
            group.Count.ShouldBe(0);
            set.ContainsKey(key).ShouldBeFalse();

            // An item of another group is not added, and neither is the group.
            AddFailures.ShouldThrowItemInOtherGroup(() => group.Add(1));
            set.Count.ShouldBe(1);

            group.Add(7).ShouldBeTrue();
            set.Count.ShouldBe(2);
            set["NNN"].Key.ShouldBeSameAs(key);
            set["nnn"].ShouldBe([7]);
            ItemsOf(group).ShouldBe([7]);

            group.Add(8).ShouldBeTrue();
            group.Add(7).ShouldBeFalse();
            set["nnn"].ShouldBe([7, 8]);

            // The group goes with its last item and comes back with the next one that is added through the same view.
            group.Remove(7).ShouldBeTrue();
            group.Remove(8).ShouldBeTrue();
            set.ContainsKey(key).ShouldBeFalse();
            group.Count.ShouldBe(0);

            group.Add(9).ShouldBeTrue();
            set["nnn"].ShouldBe([9]);
            set["nnn"].Key.ShouldBeSameAs(key);
            ItemsOf(group).ShouldBe([9]);
        }
    }

    [TestMethod]
    [DynamicData(nameof(Views))]
    public void AddUsesTheComparersOfTheSet(string view)
    {
        var set = new GroupedSet<string, int>(StringComparer.OrdinalIgnoreCase, new ModuloComparer(100)).With("a", 1).With("b", 2);

        // A view that was asked for with an equal key is a view of the same group, and an equal item is the same item.
        With(view, set, "A", new ComparerTest(set));
    }

    private sealed class ComparerTest(GroupedSet<string, int> set) : ViewTest
    {
        public override void Run<TGroup>(TGroup group)
        {
            group.Key.ShouldBe("a");
            group.Add(101).ShouldBeFalse();
            AddFailures.ShouldThrowItemInOtherGroup(() => group.Add(102));
            group.Add(3).ShouldBeTrue();
            group.Remove(103).ShouldBeTrue();
            group.Remove(102).ShouldBeFalse();
            set["a"].ShouldBe([1]);
            set["b"].ShouldBe([2]);
        }
    }

    [TestMethod]
    public void AddOfANullItemThrows()
    {
        var set = new GroupedSet<string, string>().With("a", "x");

        Should.Throw<ArgumentNullException>(() => set["a"].Add(null!));
        Should.Throw<ArgumentNullException>(() => set["a"].AsCaching().Add(null!));
        Should.Throw<ArgumentNullException>(() => set["a"].Remove(null!));
        Should.Throw<ArgumentNullException>(() => set["a"].AsCaching().Remove(null!));
        Should.Throw<ArgumentNullException>(() => set["a"].UnionWith(null!));
        Should.Throw<ArgumentNullException>(() => set["a"].AsCaching().ExceptWith(null!));
        Should.Throw<ArgumentNullException>(() => set["a"].IntersectWith(null!));
        Should.Throw<ArgumentNullException>(() => set["a"].AsCaching().SymmetricExceptWith(null!));

        set["a"].ShouldBe(["x"]);
    }

    #endregion

    #region Remove and Clear

    [TestMethod]
    [DynamicData(nameof(Views))]
    public void RemoveTakesOnlyAnItemOfTheGroup(string view)
    {
        var set = Create(out var model);
        With(view, set, "a", new RemoveTest(set, model));
        model.ShouldMatch(set);
    }

    private sealed class RemoveTest(GroupedSet<string, int> set, GroupedSetModel<string, int> model) : ViewTest
    {
        public override void Run<TGroup>(TGroup group)
        {
            // What is not in the group stays where it is, and nothing changes.
            using (var groups = set.GetEnumerator())
            {
                groups.MoveNext().ShouldBeTrue();
                group.Remove(3).ShouldBeFalse();
                group.Remove(99).ShouldBeFalse();
                groups.MoveNext().ShouldBeTrue();
            }

            model.ShouldMatch(set);

            group.Remove(2).ShouldBeTrue();
            group.Remove(2).ShouldBeFalse();
            model.Remove(2);
            ItemsOf(group).ShouldBe([1, 4]);
            model.ShouldMatch(set);

            // The group is removed with its last item.
            group.Remove(1).ShouldBeTrue();
            group.Remove(4).ShouldBeTrue();
            model.RemoveGroup("a");
            set.ContainsKey("a").ShouldBeFalse();
            group.Count.ShouldBe(0);
            ItemsOf(group).ShouldBeEmpty();
            group.Remove(4).ShouldBeFalse();
            model.ShouldMatch(set);
        }
    }

    [TestMethod]
    [DynamicData(nameof(Views))]
    public void ClearRemovesTheGroupWithItsItems(string view)
    {
        var set = Create(out var model);
        With(view, set, "a", new ClearTest(set, model));
        model.ShouldMatch(set);
    }

    private sealed class ClearTest(GroupedSet<string, int> set, GroupedSetModel<string, int> model) : ViewTest
    {
        public override void Run<TGroup>(TGroup group)
        {
            group.Clear();
            model.RemoveGroup("a");

            set.ContainsKey("a").ShouldBeFalse();
            set.ContainsItem(1).ShouldBeFalse();
            set.Count.ShouldBe(2);
            set.ItemCount.ShouldBe(3);
            group.Count.ShouldBe(0);
            model.ShouldMatch(set);

            // Clearing a group that is not in the set changes nothing.
            using (var groups = set.GetEnumerator())
            {
                groups.MoveNext().ShouldBeTrue();
                group.Clear();
                groups.MoveNext().ShouldBeTrue();
            }

            // The view is still a view of the group with its key.
            group.Add(1).ShouldBeTrue();
            model.Add("a", 1);
            ItemsOf(group).ShouldBe([1]);
        }
    }

    #endregion

    #region UnionWith

    [TestMethod]
    [DynamicData(nameof(Views))]
    public void UnionWithAddsTheItemsThatTheGroupDoesNotHave(string view)
    {
        foreach (var (name, items) in Forms(10, 2, 11, 10, 1))
        {
            var set = Create(out var model);
            With(view, set, "a", new Change(group => group.UnionWith(items)));

            model.Add("a", 10, 11);
            set["a"].ShouldBe([1, 2, 4, 10, 11]);
            model.ShouldMatch(set);
        }

        // To a group that is not in the set, which is added with the first item.
        var other = Create(out var otherModel);
        With(view, other, "new", new Change(group => group.UnionWith([20, 21, 20])));
        otherModel.Add("new", 20, 21);
        otherModel.ShouldMatch(other);

        // Nothing to add adds no group and changes nothing.
        using var groups = other.GetEnumerator();
        groups.MoveNext().ShouldBeTrue();
        With(view, other, "none", new Change(group => group.UnionWith([])));
        With(view, other, "a", new Change(group => group.UnionWith([1, 2, 4])));
        groups.MoveNext().ShouldBeTrue();
        other.ContainsKey("none").ShouldBeFalse();
        otherModel.ShouldMatch(other);
    }

    [TestMethod]
    [DynamicData(nameof(Views))]
    public void UnionWithAnItemOfAnotherGroupThrowsAndChangesNothing(string view)
    {
        foreach (var (name, items) in Forms(10, 1, 3, 11))
        {
            var set = Create(out var model);

            // 3 is in another group. 10 comes before it and is not added either: an enumeration that is under way goes on.
            using (var groups = set.GetEnumerator())
            {
                groups.MoveNext().ShouldBeTrue();
                With(view, set, "a", new Change(group => AddFailures.ShouldThrowItemInOtherGroup(() => group.UnionWith(items), name)));
                groups.MoveNext().ShouldBeTrue();
            }

            set["a"].ShouldBe([1, 2, 4]);
            set.ContainsItem(10).ShouldBeFalse();
            set.ContainsItem(11).ShouldBeFalse();
            set.GroupKeyOf(3).ShouldBe("b");
            model.ShouldMatch(set);
        }

        // A group that is not in the set is not added by it.
        var other = Create(out var otherModel);
        With(view, other, "new", new Change(group => AddFailures.ShouldThrowItemInOtherGroup(() => group.UnionWith([20, 5]))));
        other.ContainsKey("new").ShouldBeFalse();
        otherModel.ShouldMatch(other);

        // A source that fails while it is read is read before anything is added.
        var unchanged = Create(out var unchangedModel);
        With(view, unchanged, "a", new Change(group => Should.Throw<InvalidOperationException>(() => group.UnionWith(new[] { 10, 11 }.ThenThrow()))));
        unchangedModel.ShouldMatch(unchanged);
    }

    [TestMethod]
    [DynamicData(nameof(Views))]
    public void UnionWithTakesItemsOfTheSetItself(string view)
    {
        // The group itself, which has every item already.
        var set = Create(out var model);
        With(view, set, "a", new Change(group => group.UnionWith(group)));
        With(view, set, "a", new Change(group => group.UnionWith(set["a"])));
        With(view, set, "a", new Change(group => group.UnionWith(set["a"].AsCaching().Where(i => i > 1))));
        With(view, set, "a", new Change(group => group.UnionWith(set["missing"])));
        model.ShouldMatch(set);

        // Another group of the set, whose items are in a different group.
        With(view, set, "a", new Change(group => AddFailures.ShouldThrowItemInOtherGroup(() => group.UnionWith(set["b"]))));
        With(view, set, "a", new Change(group => AddFailures.ShouldThrowItemInOtherGroup(() => group.UnionWith(set.AsReadOnly()["c"]))));
        With(view, set, "a", new Change(group => AddFailures.ShouldThrowItemInOtherGroup(() => group.UnionWith(set.Items))));
        model.ShouldMatch(set);
    }

    #endregion

    #region ExceptWith

    [TestMethod]
    [DynamicData(nameof(Views))]
    public void ExceptWithRemovesTheItemsThatTheGroupHas(string view)
    {
        // 2 and 4 are in the group, 3 is in another one, 99 is nowhere and 2 comes twice.
        foreach (var (name, items) in Forms(2, 3, 99, 4, 2))
        {
            var set = Create(out var model);
            With(view, set, "a", new Change(group => group.ExceptWith(items)));

            model.Remove(2);
            model.Remove(4);
            set["a"].ShouldBe([1]);
            set.GroupKeyOf(3).ShouldBe("b");
            model.ShouldMatch(set);
        }

        // Everything of the group, and more, removes the group. Nothing of it changes nothing.
        var other = Create(out var otherModel);
        With(view, other, "c", new Change(group => group.ExceptWith(other.Items)));
        otherModel.RemoveGroup("c");
        other.ContainsKey("c").ShouldBeFalse();
        otherModel.ShouldMatch(other);

        using var groups = other.GetEnumerator();
        groups.MoveNext().ShouldBeTrue();
        With(view, other, "a", new Change(group => group.ExceptWith([3, 99])));
        With(view, other, "a", new Change(group => group.ExceptWith([])));
        With(view, other, "missing", new Change(group => group.ExceptWith([1, 2])));
        groups.MoveNext().ShouldBeTrue();
        otherModel.ShouldMatch(other);

        // The group itself, which is read before anything is removed.
        With(view, other, "a", new Change(group => group.ExceptWith(group)));
        otherModel.RemoveGroup("a");
        otherModel.ShouldMatch(other);
    }

    #endregion

    #region IntersectWith

    [TestMethod]
    [DynamicData(nameof(Views))]
    public void IntersectWithKeepsTheItemsThatTheCollectionHas(string view)
    {
        // 1 and 4 are in the group, 3 is in another one, 99 is nowhere and 4 comes twice.
        foreach (var (name, items) in Forms(4, 3, 99, 1, 4))
        {
            var set = Create(out var model);
            With(view, set, "a", new Change(group => group.IntersectWith(items)));

            model.Remove(2);
            set["a"].ShouldBe([1, 4]);
            set.GroupKeyOf(3).ShouldBe("b");
            model.ShouldMatch(set);
        }

        // Nothing of the group removes the group, whether the collection is empty, has other items or is another group.
        foreach (var items in new IEnumerable<int>[] { [], [3, 99], new HashSet<int> { 5 } })
        {
            var set = Create(out var model);
            With(view, set, "a", new Change(group => group.IntersectWith(items)));
            model.RemoveGroup("a");
            set.ContainsKey("a").ShouldBeFalse();
            model.ShouldMatch(set);
        }

        // Everything of the group changes nothing, and neither does a group that is not in the set.
        var other = Create(out var otherModel);
        using var groups = other.GetEnumerator();
        groups.MoveNext().ShouldBeTrue();
        With(view, other, "a", new Change(group => group.IntersectWith(group)));
        With(view, other, "a", new Change(group => group.IntersectWith(other.Items)));
        With(view, other, "a", new Change(group => group.IntersectWith(new HashSet<int> { 1, 2, 4, 9 })));
        With(view, other, "missing", new Change(group => group.IntersectWith([1])));
        groups.MoveNext().ShouldBeTrue();
        otherModel.ShouldMatch(other);

        With(view, other, "a", new Change(group => group.IntersectWith(other["c"])));
        otherModel.RemoveGroup("a");
        otherModel.ShouldMatch(other);
    }

    #endregion

    #region SymmetricExceptWith

    [TestMethod]
    [DynamicData(nameof(Views))]
    public void SymmetricExceptWithRemovesTheItemsThatTheGroupHasAndAddsTheOthers(string view)
    {
        // 2 is in the group and 10 and 11 are new. 10 and 2 come twice, and count once.
        foreach (var (name, items) in Forms(10, 2, 11, 10, 2))
        {
            var set = Create(out var model);
            With(view, set, "a", new Change(group => group.SymmetricExceptWith(items)));

            model.Remove(2);
            model.Add("a", 10, 11);
            set["a"].ShouldBe([1, 4, 10, 11]);
            model.ShouldMatch(set);
        }

        // To a group that is not in the set, and with nothing.
        var other = Create(out var otherModel);
        With(view, other, "new", new Change(group => group.SymmetricExceptWith([20, 21])));
        otherModel.Add("new", 20, 21);
        otherModel.ShouldMatch(other);

        using (var groups = other.GetEnumerator())
        {
            groups.MoveNext().ShouldBeTrue();
            With(view, other, "a", new Change(group => group.SymmetricExceptWith([])));
            With(view, other, "none", new Change(group => group.SymmetricExceptWith([])));
            groups.MoveNext().ShouldBeTrue();
        }

        // With all of its items the group is removed, which is what the group itself as the collection does too.
        With(view, other, "new", new Change(group => group.SymmetricExceptWith(new HashSet<int> { 21, 20 })));
        With(view, other, "a", new Change(group => group.SymmetricExceptWith(group)));
        otherModel.RemoveGroup("new");
        otherModel.RemoveGroup("a");
        other.Count.ShouldBe(2);
        otherModel.ShouldMatch(other);
    }

    [TestMethod]
    [DynamicData(nameof(Views))]
    public void SymmetricExceptWithAnItemOfAnotherGroupThrowsAndChangesNothing(string view)
    {
        var set = Create(out var model);

        // 3 is in another group. 10 and 1 come before it, and 10 is not added and 1 not removed: an enumeration that is under way goes on.
        using (var groups = set.GetEnumerator())
        {
            groups.MoveNext().ShouldBeTrue();
            With(view, set, "a", new Change(group => AddFailures.ShouldThrowItemInOtherGroup(() => group.SymmetricExceptWith([10, 1, 3, 11]))));
            With(view, set, "new", new Change(group => AddFailures.ShouldThrowItemInOtherGroup(() => group.SymmetricExceptWith([20, 5]))));
            groups.MoveNext().ShouldBeTrue();
        }

        set["a"].ShouldBe([1, 2, 4]);
        set.ContainsItem(10).ShouldBeFalse();
        set.ContainsItem(11).ShouldBeFalse();
        set.ContainsKey("new").ShouldBeFalse();
        set.GroupKeyOf(3).ShouldBe("b");
        model.ShouldMatch(set);

        // A source that fails while it is read is read before anything is changed.
        With(view, set, "a", new Change(group => Should.Throw<InvalidOperationException>(() => group.SymmetricExceptWith(new[] { 2, 20 }.ThenThrow()))));
        model.ShouldMatch(set);
    }

    #endregion

    #region Null items

    [TestMethod]
    [DynamicData(nameof(Views))]
    public void ANullItemCannotBeAddedAndIsInNoGroup(string view)
    {
        var set = new GroupedSet<int, string>().With(1, "a", "b").With(2, "c");

        switch (view)
        {
            case Struct:
                Run(set[1]);
                break;
            case Caching:
                Run(set[1].AsCaching());
                break;
            case BoxedStruct:
                Run<IKeyedSet<int, string>>(set[1]);
                break;
            case SetDictionary:
                Run(((ISetDictionary<int, string>)set)[1]);
                break;
            default:
                Run((IKeyedSet<int, string>)((ICollectionDictionary<int, string>)set)[1]);
                break;
        }

        void Run<TGroup>(TGroup group) where TGroup : IKeyedSet<int, string>
        {
            // Nothing is added or removed before the null item is found, as with an item of another group.
            Should.Throw<ArgumentException>(() => group.UnionWith(["x", null!, "y"])).ParamName.ShouldBe("other");
            set[1].ShouldBe(["a", "b"]);

            Should.Throw<ArgumentException>(() => group.SymmetricExceptWith(["a", null!])).ParamName.ShouldBe("other");
            set[1].ShouldBe(["a", "b"]);

            // A null item is in no group, so there is nothing to remove for it and nothing to keep.
            group.ExceptWith(["a", null!]);
            set[1].ShouldBe(["b"]);
            group.IntersectWith(["b", null!]);
            set[1].ShouldBe(["b"]);
            set[2].ShouldBe(["c"]);
        }
    }

    #endregion

    [TestMethod]
    public void ViewsOfOneGroupChangeTheSameGroup()
    {
        var set = Create(out var model);
        var group = set["a"];
        var caching = group.AsCaching();
        var fromInterface = ((ISetDictionary<string, int>)set)["a"];
        var readOnly = set.AsReadOnly()["a"];
        var readOnlyCaching = caching.AsReadOnly();

        group.Add(10).ShouldBeTrue();
        caching.Add(10).ShouldBeFalse();
        caching.Add(11).ShouldBeTrue();
        fromInterface.Add(11).ShouldBeFalse();
        fromInterface.Remove(1).ShouldBeTrue();
        group.Remove(1).ShouldBeFalse();
        model.Add("a", 10, 11);
        model.Remove(1);

        foreach (var view in new IEnumerable<int>[] { group, caching, fromInterface, readOnly, readOnlyCaching })
            view.ShouldBe([2, 4, 10, 11]);

        model.ShouldMatch(set);

        caching.Clear();
        group.Count.ShouldBe(0);
        fromInterface.Count.ShouldBe(0);
        readOnly.Count.ShouldBe(0);
        readOnlyCaching.Count.ShouldBe(0);

        fromInterface.UnionWith([7, 8]);
        caching.ShouldBe([7, 8]);
        group.ShouldBe([7, 8]);
        readOnlyCaching.ShouldBe([7, 8]);
    }

    // The same items in every form that a caller may give them in, which are read in different ways.
    private static IEnumerable<(string Name, IEnumerable<int> Items)> Forms(params int[] items)
    {
        yield return ("array", items);
        yield return ("list", new List<int>(items));
        yield return ("queue", new Queue<int>(items));
        yield return ("query", items.Select(i => i));
    }

    private sealed class Change(Action<IKeyedSet<string, int>> change) : ViewTest
    {
        public override void Run<TGroup>(TGroup group) => change(group);
    }
}
