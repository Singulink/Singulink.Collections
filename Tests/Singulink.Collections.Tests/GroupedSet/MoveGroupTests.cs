namespace Singulink.Collections.Tests.GroupedSet;

[PrefixTestClass]
public class MoveGroupTests
{
    // a: [1, 2, 4], b: [3], c: [5, 6], with keys that are compared without regard to case.
    private static GroupedSet<string, int> Create(out GroupedSetModel<string, int> model)
    {
        var set = new GroupedSet<string, int>(StringComparer.OrdinalIgnoreCase, null);
        model = new GroupedSetModel<string, int>(StringComparer.OrdinalIgnoreCase);

        foreach (var (key, item) in new[] { ("a", 1), ("a", 2), ("b", 3), ("a", 4), ("c", 5), ("c", 6) })
        {
            set.Add(key, item);
            model.Add(key, item);
        }

        return set;
    }

    [TestMethod]
    public void FromAKeyThatIsNotInTheSetChangesNothing()
    {
        var set = Create(out var model);
        using var enumerator = set.GetEnumerator();
        using var items = set["a"].GetEnumerator();

        set.MoveGroup("missing", "a").ShouldBe(0);
        set.MoveGroup("missing", "other").ShouldBe(0);
        set.MoveGroup("missing", "missing").ShouldBe(0);

        model.ShouldMatch(set);
        set.ContainsKey("other").ShouldBeFalse();

        // Nothing changed, so what was enumerating goes on.
        enumerator.MoveNext().ShouldBeTrue();
        items.MoveNext().ShouldBeTrue();

        // The same on a set with nothing in it.
        var empty = new GroupedSet<string, int>();
        empty.MoveGroup("a", "b").ShouldBe(0);
        empty.Count.ShouldBe(0);
        new GroupedSetModel<string, int>().ShouldMatch(empty);
    }

    [TestMethod]
    public void ToTheSameKeyChangesNothing()
    {
        string stored = new('k', 2);
        var set = new GroupedSet<string, int>(StringComparer.OrdinalIgnoreCase, null).With(stored, 1, 2).With("b", 3);
        using var enumerator = set.GetEnumerator();
        using var items = set[stored].GetEnumerator();

        set.MoveGroup(stored, stored).ShouldBe(0);
        set.MoveGroup("kk", "KK").ShouldBe(0);
        set.MoveGroup("KK", new string('k', 2)).ShouldBe(0);

        // The key that the set holds is not replaced by the equal one that was given.
        set["KK"].Key.ShouldBeSameAs(stored);
        set.GroupKeyOf(1).ShouldBeSameAs(stored);
        set["kk"].ShouldBe([1, 2]);
        set.Count.ShouldBe(2);

        enumerator.MoveNext().ShouldBeTrue();
        items.MoveNext().ShouldBeTrue();

        var model = new GroupedSetModel<string, int>(StringComparer.OrdinalIgnoreCase);
        model.Add(stored, 1, 2);
        model.Add("b", 3);
        model.ShouldMatch(set);
    }

    [TestMethod]
    public void ToAKeyThatIsNotInTheSetGivesTheGroupThatKey()
    {
        var set = Create(out var model);
        string newKey = new('n', 3);
        int groupCapacity = set.GroupCapacity;
        int itemCapacity = set.ItemCapacity;

        set.MoveGroup("A", newKey).ShouldBe(3);
        model.MoveGroup("A", newKey).ShouldBe(3);

        // The items are in the group of the new key, in the order they had, and the key that the set holds is the one that was given.
        set[newKey].ShouldBe([1, 2, 4]);
        set["NNN"].Key.ShouldBeSameAs(newKey);
        set.GroupKeyOf(2).ShouldBeSameAs(newKey);
        set.TryGetGroup("nnn", out var group).ShouldBeTrue();
        group.Key.ShouldBeSameAs(newKey);
        set.TryGetGroup("a", out _).ShouldBeFalse();

        set.ContainsKey("a").ShouldBeFalse();
        set.GetItemCount("a").ShouldBe(0);
        set["a"].Count.ShouldBe(0);
        set.Contains("a", 1).ShouldBeFalse();
        set.Contains("nnn", 1).ShouldBeTrue();
        set.Count.ShouldBe(3);
        set.ItemCount.ShouldBe(6);
        set.Keys.OrderBy(k => k).ShouldBe(["b", "c", "nnn"]);
        set.GroupCapacity.ShouldBe(groupCapacity);
        set.ItemCapacity.ShouldBe(itemCapacity);
        model.ShouldMatch(set);

        // The old key is free for a new group, and the moved group goes on as any other.
        set.Add("a", 7);
        set.Add("nnn", 8);
        model.Add("a", 7);
        model.Add("nnn", 8);
        set["a"].ShouldBe([7]);
        set[newKey].ShouldBe([1, 2, 4, 8]);
        model.ShouldMatch(set);

        // And it can be moved back, and on.
        set.MoveGroup("nnn", "back").ShouldBe(4);
        set.MoveGroup("BACK", "on").ShouldBe(4);
        model.MoveGroup("nnn", "back");
        model.MoveGroup("BACK", "on");
        set["on"].ShouldBe([1, 2, 4, 8]);
        model.ShouldMatch(set);
    }

    [TestMethod]
    public void ToAKeyThatIsInTheSetAppendsTheItemsAndRemovesTheGroup()
    {
        var set = Create(out var model);
        string stored = set["c"].Key;

        set.MoveGroup("a", "C").ShouldBe(3);
        model.MoveGroup("a", "C").ShouldBe(3);

        // The items come after the ones that the group had, in the order they had, and the group keeps the key that the set held for it.
        set["c"].ShouldBe([5, 6, 1, 2, 4]);
        set["C"].Key.ShouldBeSameAs(stored);
        set.GroupKeyOf(1).ShouldBeSameAs(stored);
        set.GroupKeyOf(5).ShouldBeSameAs(stored);

        set.ContainsKey("a").ShouldBeFalse();
        set["a"].Count.ShouldBe(0);
        set.Contains("c", 2).ShouldBeTrue();
        set.Contains("a", 2).ShouldBeFalse();
        set.Count.ShouldBe(2);
        set.ItemCount.ShouldBe(6);
        model.ShouldMatch(set);

        // Both groups go on as any other: items are added at the end and removed from anywhere.
        set.Add("c", 7);
        set.RemoveItem(6);
        set.RemoveItem(1);
        set.Add("a", 8);
        model.Add("c", 7);
        model.Remove(6);
        model.Remove(1);
        model.Add("a", 8);
        set["c"].ShouldBe([5, 2, 4, 7]);
        model.ShouldMatch(set);

        // A group of one item into another, and everything into one group.
        set.MoveGroup("b", "a").ShouldBe(1);
        set.MoveGroup("c", "a").ShouldBe(4);
        model.MoveGroup("b", "a");
        model.MoveGroup("c", "a");
        set["a"].ShouldBe([8, 3, 5, 2, 4, 7]);
        set.Count.ShouldBe(1);
        model.ShouldMatch(set);
    }

    [TestMethod]
    public void ViewsOfBothKeysKeepWorking()
    {
        // To a key that is not in the set.
        var set = Create(out var model);
        var from = set["a"];
        var to = set["new"];

        set.MoveGroup("a", "new");
        model.MoveGroup("a", "new");

        from.Count.ShouldBe(0);
        from.ToArray().ShouldBeEmpty();
        from.Contains(1).ShouldBeFalse();
        to.Count.ShouldBe(3);
        to.ShouldBe([1, 2, 4]);
        to.Contains(1).ShouldBeTrue();
        (to == set["new"]).ShouldBeTrue();

        // What is added with the old key makes a group with that key again, which its view shows, and does not go to the group that has moved.
        set.Add("a", 9);
        set.Add("new", 10);
        model.Add("a", 9);
        model.Add("new", 10);
        from.ShouldBe([9]);
        to.ShouldBe([1, 2, 4, 10]);
        model.ShouldMatch(set);

        // To a key that is in the set.
        var other = Create(out var otherModel);
        var source = other["a"];
        var target = other["c"];

        other.MoveGroup("a", "c");
        otherModel.MoveGroup("a", "c");

        source.Count.ShouldBe(0);
        source.ToArray().ShouldBeEmpty();
        target.ShouldBe([5, 6, 1, 2, 4]);
        other.Remove("c", 1).ShouldBeTrue();
        other.Remove("a", 2).ShouldBeFalse();
        other.Add("a", 11);
        otherModel.Remove(1);
        otherModel.Add("a", 11);
        target.ShouldBe([5, 6, 2, 4]);
        source.ShouldBe([11]);
        otherModel.ShouldMatch(other);

        // The read-only wrapper and its groups show the same.
        var readOnly = other.AsReadOnly();
        var readOnlySource = readOnly["a"];
        other.MoveGroup("a", "z").ShouldBe(1);
        readOnlySource.Count.ShouldBe(0);
        readOnly["z"].ShouldBe([11]);
    }

    [TestMethod]
    [DataRow("new")]
    [DataRow("c")]
    public void InvalidatesEnumerators(string toKey)
    {
        var set = Create(out _);

        using var groups = set.GetEnumerator();
        using var groupCollection = set.Groups.GetEnumerator();
        using var keys = set.Keys.GetEnumerator();
        using var items = set.Items.GetEnumerator();
        using var fromItems = set["a"].GetEnumerator();
        using var toItems = set[toKey].GetEnumerator();
        using var otherItems = set["b"].GetEnumerator();
        using var readOnlyGroups = set.AsReadOnly().GetEnumerator();
        using var started = set["a"].GetEnumerator();
        started.MoveNext().ShouldBeTrue();

        set.MoveGroup("a", toKey).ShouldBe(3);

        Should.Throw<InvalidOperationException>(() => groups.MoveNext());
        Should.Throw<InvalidOperationException>(() => groupCollection.MoveNext());
        Should.Throw<InvalidOperationException>(() => keys.MoveNext());
        Should.Throw<InvalidOperationException>(() => items.MoveNext());
        Should.Throw<InvalidOperationException>(() => fromItems.MoveNext());
        Should.Throw<InvalidOperationException>(() => toItems.MoveNext());
        Should.Throw<InvalidOperationException>(() => otherItems.MoveNext());
        Should.Throw<InvalidOperationException>(() => readOnlyGroups.MoveNext());
        Should.Throw<InvalidOperationException>(() => started.MoveNext());
    }

    [TestMethod]
    public void NullKeyThrows()
    {
        var set = Create(out var model);

        Should.Throw<ArgumentNullException>(() => set.MoveGroup(null!, "a")).ParamName.ShouldBe("fromKey");
        Should.Throw<ArgumentNullException>(() => set.MoveGroup("a", null!)).ParamName.ShouldBe("toKey");
        Should.Throw<ArgumentNullException>(() => set.MoveGroup("missing", null!)).ParamName.ShouldBe("toKey");
        model.ShouldMatch(set);
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(4)]
    [DataRow(1000)]
    public void GroupsThatShareABucketAreMovedFromAnywhereInIt(int hashCodes)
    {
        // With one hash code every group is in one bucket, and the group that changes its key is taken out of the chain of that bucket wherever in it
        // the group is. With more of them the group also changes buckets.
        var comparer = new ModuloHashComparer(hashCodes);
        var set = new GroupedSet<int, int>(comparer, null);
        var model = new GroupedSetModel<int, int>(comparer);

        for (int key = 0; key < 8; key++)
        {
            for (int i = 0; i < 3; i++)
            {
                set.Add(key, (key * 10) + i);
                model.Add(key, (key * 10) + i);
            }
        }

        // The last, the first and one in the middle of what was added, to new keys, then some of those again and into each other.
        foreach (var (from, to) in new[] { (7, 100), (0, 101), (3, 102), (100, 7), (102, 200), (101, 200), (5, 6), (6, 300), (1, 300), (2, 2), (9, 4) })
        {
            int expected = model.MoveGroup(from, to);
            set.MoveGroup(from, to).ShouldBe(expected, $"MoveGroup({from}, {to})");
            model.ShouldMatch(set);
        }

        set[200].ShouldBe([30, 31, 32, 0, 1, 2]);
        set[300].ShouldBe([60, 61, 62, 50, 51, 52, 10, 11, 12]);
        set.ContainsKey(101).ShouldBeFalse();

        // Every group that is left is found by its key, and trimming, which puts every entry in a new place, leaves them as they are.
        set.TrimExcess();
        model.ShouldMatch(set);

        foreach (int key in model.Groups.Keys.ToArray())
        {
            int expected = model.MoveGroup(key, key + 1000);
            set.MoveGroup(key, key + 1000).ShouldBe(expected);
            model.ShouldMatch(set);
        }
    }

    [TestMethod]
    public void MovingTheOnlyGroupAndEveryGroup()
    {
        var set = new GroupedSet<string, int>().With("only", 1, 2, 3);
        var model = new GroupedSetModel<string, int>();
        model.Add("only", 1, 2, 3);

        set.MoveGroup("only", "other").ShouldBe(3);
        model.MoveGroup("only", "other");
        set.Count.ShouldBe(1);
        set["other"].ShouldBe([1, 2, 3]);
        model.ShouldMatch(set);

        // Once the group is removed the set is empty, and starts over as an empty set does.
        set.RemoveGroup("other").ShouldBeTrue();
        model.RemoveGroup("other");
        set.MoveGroup("other", "only").ShouldBe(0);
        model.ShouldMatch(set);

        set.Add("x", 1);
        set.Add("y", 2);
        set.MoveGroup("x", "y").ShouldBe(1);
        set.MoveGroup("y", "x").ShouldBe(2);
        model.Add("x", 2);
        model.Add("x", 1);
        set["x"].ShouldBe([2, 1]);
        model.ShouldMatch(set);
    }

    // Integers by their value, with as many hash codes as it is told.
    private sealed class ModuloHashComparer(int hashCodes) : IEqualityComparer<int>
    {
        public bool Equals(int x, int y) => x == y;

        public int GetHashCode(int obj) => obj % hashCodes;
    }
}
