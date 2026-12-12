namespace Singulink.Collections.Tests.GroupedSet;

[PrefixTestClass]
public class OperationTests
{
    private static GroupedSet<string, int> Create(out GroupedSetModel<string, int> model)
    {
        var set = new GroupedSet<string, int>();
        model = new GroupedSetModel<string, int>();

        foreach (var (group, item) in new[] { ("a", 1), ("a", 2), ("b", 3), ("a", 4), ("c", 5), ("b", 6) })
        {
            set.Add(group, item);
            model.Add(group, item);
        }

        model.ShouldMatch(set);
        return set;
    }

    [TestMethod]
    public void NewSetIsEmpty()
    {
        var set = new GroupedSet<string, int>();

        set.ItemCount.ShouldBe(0);
        set.Count.ShouldBe(0);
        set.GroupCapacity.ShouldBe(0);
        set.ItemCapacity.ShouldBe(0);
        set.ItemCount.ShouldBe(0);
        set.Keys.ShouldBeEmpty();
        set.Groups.ShouldBeEmpty();
        set.Items.ShouldBeEmpty();
        set.Enumerate().ShouldBeEmpty();
        set.ContainsItem(1).ShouldBeFalse();
        set.ContainsKey("a").ShouldBeFalse();
        set.Contains("a", 1).ShouldBeFalse();
        set.GetItemCount("a").ShouldBe(0);
        set["a"].Count.ShouldBe(0);
        set.TryGetGroupKey(1, out string? key).ShouldBeFalse();
        key.ShouldBeNull();
        set.TryGetGroup("a", out var group).ShouldBeFalse();
        (group == default).ShouldBeTrue();
        set.RemoveItem(1).ShouldBeFalse();
        set.RemoveItem(1, out key).ShouldBeFalse();
        set.Remove("a", 1).ShouldBeFalse();
        set.RemoveGroup("a").ShouldBeFalse();
        set.Clear();

        new GroupedSetModel<string, int>().ShouldMatch(set);
    }

    [TestMethod]
    public void AddPutsItemsInGroupsInOrder()
    {
        var set = Create(out _);

        set.ItemCount.ShouldBe(6);
        set.Count.ShouldBe(3);
        set["a"].ShouldBe([1, 2, 4]);
        set["b"].ShouldBe([3, 6]);
        set["c"].ShouldBe([5]);
        set.GroupKeyOf(4).ShouldBe("a");
        set.GroupKeyOf(6).ShouldBe("b");
    }

    [TestMethod]
    public void TryAddExistingItemReturnsFalseAndLeavesSetUnchanged()
    {
        var set = Create(out var model);

        set.TryAdd("a", 1).ShouldBeFalse();
        set.TryAdd("b", 1).ShouldBeFalse();
        set.TryAdd("new", 1).ShouldBeFalse();

        set.ContainsKey("new").ShouldBeFalse();
        set.GroupKeyOf(1).ShouldBe("a");
        model.ShouldMatch(set);
    }

    [TestMethod]
    public void AddExistingItemLeavesSetUnchangedAndThrowsIfItIsInAnotherGroup()
    {
        var set = Create(out var model);
        int groupCapacity = set.GroupCapacity;
        int itemCapacity = set.ItemCapacity;
        var enumerator = set.GetEnumerator();

        // False says that the item is in that very group, which it only ever does.
        set.Add("a", 1).ShouldBeFalse();
        set.Add("a", 4).ShouldBeFalse();
        AddFailures.ShouldThrowItemInOtherGroup(() => set.Add("b", 1));
        AddFailures.ShouldThrowItemInOtherGroup(() => set.Add("new", 1));

        // Nothing changed, so enumerators that were taken before still work.
        enumerator.MoveNext().ShouldBeTrue();
        set.ContainsKey("new").ShouldBeFalse();
        set.GroupKeyOf(1).ShouldBe("a");
        set.GroupCapacity.ShouldBe(groupCapacity);
        set.ItemCapacity.ShouldBe(itemCapacity);
        model.ShouldMatch(set);
    }

    [TestMethod]
    public void AddExistingItemToAFullSetDoesNotGrowIt()
    {
        var set = new GroupedSet<string, int>(1, 1).With("a", 1);
        set.GroupCapacity.ShouldBe(1);
        set.ItemCapacity.ShouldBe(1);

        set.Add("a", 1).ShouldBeFalse();
        AddFailures.ShouldThrowItemInOtherGroup(() => set.Add("b", 1));
        set.TryAdd("b", 1).ShouldBeFalse();

        set.GroupCapacity.ShouldBe(1);
        set.ItemCapacity.ShouldBe(1);
        set.GroupKeyOf(1).ShouldBe("a");
    }

    [TestMethod]
    public void TryAddNewItemReturnsTrue()
    {
        var set = Create(out var model);

        set.TryAdd("a", 7).ShouldBeTrue();
        set.TryAdd("new", 8).ShouldBeTrue();
        model.Add("a", 7);
        model.Add("new", 8);

        set["a"].ShouldBe([1, 2, 4, 7]);
        set["new"].ShouldBe([8]);
        model.ShouldMatch(set);
    }

    [TestMethod]
    public void TryAddGetsTheGroupOfAnItemInTheSet()
    {
        var set = new GroupedSet<string, int>(StringComparer.OrdinalIgnoreCase, null);
        var model = new GroupedSetModel<string, int>(StringComparer.OrdinalIgnoreCase);
        string stored = "Group";
        string other = "Other";
        set.Add(stored, 1);
        set.Add(other, 2);
        model.Add(stored, 1);
        model.Add(other, 2);

        // A group that is equal to the one the set holds gives the instance that the set holds, whether the item is added or not.
        set.TryAdd("GROUP", 3, out string actualGroup).ShouldBeTrue();
        actualGroup.ShouldBeSameAs(stored);
        model.Add(stored, 3);

        set.TryAdd("GROUP", 1, out actualGroup).ShouldBeFalse();
        actualGroup.ShouldBeSameAs(stored);

        set.TryAdd("other", 1, out actualGroup).ShouldBeFalse();
        actualGroup.ShouldBeSameAs(stored);

        set.TryAdd("new", 2, out actualGroup).ShouldBeFalse();
        actualGroup.ShouldBeSameAs(other);
        set.ContainsKey("new").ShouldBeFalse();
        model.ShouldMatch(set);

        // A new group is the instance that was passed in.
        string fresh = new('n', 3);
        set.TryAdd(fresh, 5, out actualGroup).ShouldBeTrue();
        actualGroup.ShouldBeSameAs(fresh);
        model.Add(fresh, 5);

        set.TryAdd("OTHER", 6, out actualGroup).ShouldBeTrue();
        actualGroup.ShouldBeSameAs(other);
        model.Add(other, 6);
        model.ShouldMatch(set);
    }

    [TestMethod]
    public void TryGetGroupKey()
    {
        var set = Create(out _);

        set.TryGetGroupKey(3, out string? key).ShouldBeTrue();
        key.ShouldBe("b");

        set.TryGetGroupKey(99, out key).ShouldBeFalse();
        key.ShouldBeNull();
    }

    [TestMethod]
    public void TryGetValueGivesTheItemInTheSet()
    {
        var set = new GroupedSet<int, string>(null, StringComparer.OrdinalIgnoreCase);
        set.Add(1, "Item");

        set.Items.TryGetValue("ITEM", out string? actual).ShouldBeTrue();
        actual.ShouldBe("Item");

        set.Items.TryGetValue("other", out actual).ShouldBeFalse();
        actual.ShouldBeNull();
    }

    [TestMethod]
    public void ContainsWithGroupOnlyMatchesTheItemsGroup()
    {
        var set = Create(out _);

        set.Contains("a", 1).ShouldBeTrue();
        set.Contains("b", 1).ShouldBeFalse();
        set.Contains("missing", 1).ShouldBeFalse();
        set.Contains("a", 99).ShouldBeFalse();
    }

    [TestMethod]
    public void RemoveItemFromMiddleStartAndEndOfGroup()
    {
        var set = Create(out var model);
        set.Add("a", 7);
        set.Add("a", 8);
        model.Add("a", 7);
        model.Add("a", 8);

        // Middle
        set.RemoveItem(2).ShouldBeTrue();
        model.Remove(2);
        set["a"].ShouldBe([1, 4, 7, 8]);
        model.ShouldMatch(set);

        // Start
        set.RemoveItem(1).ShouldBeTrue();
        model.Remove(1);
        set["a"].ShouldBe([4, 7, 8]);
        model.ShouldMatch(set);

        // End
        set.RemoveItem(8).ShouldBeTrue();
        model.Remove(8);
        set["a"].ShouldBe([4, 7]);
        model.ShouldMatch(set);

        set.RemoveItem(8).ShouldBeFalse();
        set.RemoveItem(99).ShouldBeFalse();
        model.ShouldMatch(set);

        // Items added after removals still go to the end.
        set.Add("a", 9);
        set["a"].ShouldBe([4, 7, 9]);
    }

    [TestMethod]
    public void RemovingLastItemRemovesGroup()
    {
        var set = Create(out var model);

        set.RemoveItem(5).ShouldBeTrue();
        model.Remove(5);

        set.ContainsKey("c").ShouldBeFalse();
        set.Count.ShouldBe(2);
        set["c"].Count.ShouldBe(0);
        model.ShouldMatch(set);
    }

    [TestMethod]
    public void RemoveGivesTheGroup()
    {
        var set = Create(out var model);

        set.RemoveItem(3, out string? group).ShouldBeTrue();
        group.ShouldBe("b");
        model.Remove(3);
        model.ShouldMatch(set);

        set.RemoveItem(3, out group).ShouldBeFalse();
        group.ShouldBeNull();
        model.ShouldMatch(set);
    }

    [TestMethod]
    public void RemoveWithGroupOnlyRemovesFromThatGroup()
    {
        var set = Create(out var model);

        set.Remove("b", 1).ShouldBeFalse();
        set.Remove("missing", 1).ShouldBeFalse();
        set.Remove("a", 99).ShouldBeFalse();
        model.ShouldMatch(set);

        set.Remove("a", 1).ShouldBeTrue();
        model.Remove(1);
        model.ShouldMatch(set);

        set.Remove("a", 1).ShouldBeFalse();
    }

    [TestMethod]
    public void RemoveGroupRemovesAllItsItems()
    {
        var set = Create(out var model);

        set.RemoveGroup("a").ShouldBeTrue();
        model.RemoveGroup("a");

        set.ItemCount.ShouldBe(3);
        set.Count.ShouldBe(2);
        set.ContainsItem(1).ShouldBeFalse();
        set.ContainsItem(2).ShouldBeFalse();
        set.ContainsItem(4).ShouldBeFalse();
        set.ContainsKey("a").ShouldBeFalse();
        model.ShouldMatch(set);

        set.RemoveGroup("a").ShouldBeFalse();
        set.RemoveGroup("missing").ShouldBeFalse();
        model.ShouldMatch(set);

        // The items can be added again, to any group.
        set.Add("b", 1);
        set.Add("a", 2);
        model.Add("b", 1);
        model.Add("a", 2);
        model.ShouldMatch(set);
    }

    [TestMethod]
    public void RemoveEveryGroupLeavesAnEmptySetThatWorks()
    {
        var set = Create(out var model);

        foreach (string group in set.Keys.ToArray())
        {
            set.RemoveGroup(group).ShouldBeTrue();
            model.RemoveGroup(group);
            model.ShouldMatch(set);
        }

        set.ItemCount.ShouldBe(0);
        set.Count.ShouldBe(0);

        set.Add("z", 1);
        model.Add("z", 1);
        model.ShouldMatch(set);
    }

    [TestMethod]
    public void AddOrMoveAddsMissingItem()
    {
        var set = Create(out var model);

        set.AddOrMove("a", 10);
        set.AddOrMove("new", 11);
        model.Add("a", 10);
        model.Add("new", 11);

        set["a"].ShouldBe([1, 2, 4, 10]);
        set["new"].ShouldBe([11]);
        model.ShouldMatch(set);
    }

    [TestMethod]
    public void AddOrMoveMovesItemToTheEndOfAnotherGroup()
    {
        var set = Create(out var model);

        set.AddOrMove("b", 2);
        model.AddOrMove("b", 2);

        set["a"].ShouldBe([1, 4]);
        set["b"].ShouldBe([3, 6, 2]);
        set.GroupKeyOf(2).ShouldBe("b");
        model.ShouldMatch(set);
    }

    [TestMethod]
    public void AddOrMoveWithinTheSameGroupChangesNothing()
    {
        var set = Create(out var model);

        using var enumerator = set.GetEnumerator();
        set.AddOrMove("a", 1);

        set["a"].ShouldBe([1, 2, 4]);
        model.ShouldMatch(set);

        // Nothing changed, so enumerators stay valid.
        enumerator.MoveNext().ShouldBeTrue();
    }

    [TestMethod]
    public void AddOrMoveLastItemRemovesTheOldGroup()
    {
        var set = Create(out var model);

        set.AddOrMove("a", 5);
        model.AddOrMove("a", 5);

        set.ContainsKey("c").ShouldBeFalse();
        set["a"].ShouldBe([1, 2, 4, 5]);
        model.ShouldMatch(set);
    }

    [TestMethod]
    public void AddOrMoveLastItemToNewGroup()
    {
        var set = Create(out var model);

        set.AddOrMove("d", 5);
        model.AddOrMove("d", 5);

        set.ContainsKey("c").ShouldBeFalse();
        set["d"].ShouldBe([5]);
        set.Count.ShouldBe(3);
        model.ShouldMatch(set);
    }

    [TestMethod]
    public void AddOrMoveToNewGroupWhenGroupTableIsFull()
    {
        var set = new GroupedSet<int, int>(2, 8);
        var model = new GroupedSetModel<int, int>();

        foreach (var (group, item) in new[] { (1, 10), (1, 11), (2, 20), (2, 21) })
        {
            set.Add(group, item);
            model.Add(group, item);
        }

        set.GroupCapacity.ShouldBe(2);

        // The old group keeps an item, so the new group needs a third entry.
        set.AddOrMove(3, 10);
        model.AddOrMove(3, 10);

        set.GroupCapacity.ShouldBeGreaterThan(2);
        model.ShouldMatch(set);
    }

    [TestMethod]
    public void ClearRemovesEverything()
    {
        var set = Create(out var model);
        int groupCapacity = set.GroupCapacity;
        int itemCapacity = set.ItemCapacity;

        set.Clear();
        model.Clear();

        set.ItemCount.ShouldBe(0);
        set.Count.ShouldBe(0);
        set.GroupCapacity.ShouldBe(groupCapacity);
        set.ItemCapacity.ShouldBe(itemCapacity);
        model.ShouldMatch(set);

        set.Add("a", 1);
        model.Add("a", 1);
        model.ShouldMatch(set);
    }

    [TestMethod]
    public void KeyAndItemOfTheSameTypeDoNotMixUp()
    {
        var set = new GroupedSet<int, int>();
        var model = new GroupedSetModel<int, int>();

        foreach (var (group, item) in new[] { (1, 2), (2, 1), (1, 3), (3, 4) })
        {
            set.Add(group, item);
            model.Add(group, item);
        }

        set.ContainsItem(1).ShouldBeTrue();
        set.ContainsKey(4).ShouldBeFalse();
        set.GroupKeyOf(1).ShouldBe(2);
        set[1].ShouldBe([2, 3]);

        set.RemoveItem(1).ShouldBeTrue();
        model.Remove(1);
        set.ContainsKey(2).ShouldBeFalse();
        set.ContainsKey(1).ShouldBeTrue();
        model.ShouldMatch(set);

        set.RemoveGroup(1).ShouldBeTrue();
        model.RemoveGroup(1);
        model.ShouldMatch(set);
    }

    [TestMethod]
    public void NullKeyOrItemThrows()
    {
        var set = new GroupedSet<string, string>();
        set.Add("a", "x");

        string nothing = null!;

        Should.Throw<ArgumentNullException>(() => set.Add(nothing, "y")).ParamName.ShouldBe("key");
        Should.Throw<ArgumentNullException>(() => set.Add("a", nothing)).ParamName.ShouldBe("item");
        Should.Throw<ArgumentNullException>(() => set.Add(nothing, "x")).ParamName.ShouldBe("key");
        Should.Throw<ArgumentNullException>(() => set.TryAdd(nothing, "y")).ParamName.ShouldBe("key");
        Should.Throw<ArgumentNullException>(() => set.TryAdd("a", nothing)).ParamName.ShouldBe("item");
        Should.Throw<ArgumentNullException>(() => set.TryAdd(nothing, "y", out _)).ParamName.ShouldBe("key");
        Should.Throw<ArgumentNullException>(() => set.AddOrMove(nothing, "y"));
        Should.Throw<ArgumentNullException>(() => set.AddOrMove("a", nothing));
        Should.Throw<ArgumentNullException>(() => set.ContainsItem(nothing));
        Should.Throw<ArgumentNullException>(() => set.Contains(nothing, "x"));
        Should.Throw<ArgumentNullException>(() => set.Contains("a", nothing));
        Should.Throw<ArgumentNullException>(() => set.ContainsKey(nothing));
        Should.Throw<ArgumentNullException>(() => set.GetItemCount(nothing));
        Should.Throw<ArgumentNullException>(() => set.RemoveItem(nothing));
        Should.Throw<ArgumentNullException>(() => set.RemoveItem(nothing, out _));
        Should.Throw<ArgumentNullException>(() => set.Remove(nothing, "x"));
        Should.Throw<ArgumentNullException>(() => set.Remove("a", nothing));
        Should.Throw<ArgumentNullException>(() => set.RemoveGroup(nothing));
        Should.Throw<ArgumentNullException>(() => set.TryGetGroupKey(nothing, out _));
        Should.Throw<ArgumentNullException>(() => set.TryGetGroup(nothing, out _));
        Should.Throw<ArgumentNullException>(() => _ = set[nothing]);
        Should.Throw<ArgumentNullException>(() => set.TryAddRange(nothing, ["y"]));
        Should.Throw<ArgumentNullException>(() => set.TryAddRange("a", null!));
        Should.Throw<ArgumentNullException>(() => set.AddOrMoveRange(nothing, ["y"]));
        Should.Throw<ArgumentNullException>(() => set.AddOrMoveRange("a", null!));
        Should.Throw<ArgumentNullException>(() => set.MoveGroup(nothing, "a"));
        Should.Throw<ArgumentNullException>(() => set["a"].Contains(nothing));
        Should.Throw<ArgumentNullException>(() => set.Items.Contains(nothing));
        Should.Throw<ArgumentNullException>(() => set.Keys.Contains(nothing));

        set.ItemCount.ShouldBe(1);
        set.Count.ShouldBe(1);
    }

    [TestMethod]
    public void NegativeCapacitiesThrow()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => new GroupedSet<int, int>(-1, 0)).ParamName.ShouldBe("groupCapacity");
        Should.Throw<ArgumentOutOfRangeException>(() => new GroupedSet<int, int>(0, -1)).ParamName.ShouldBe("itemCapacity");
        Should.Throw<ArgumentOutOfRangeException>(() => new GroupedSet<int, int>(-1, 0, null, null)).ParamName.ShouldBe("groupCapacity");
    }

    private sealed class ThrowOnValueComparer(int value) : IEqualityComparer<int>
    {
        public bool Equals(int x, int y) => x == y;

        public int GetHashCode(int obj) => obj == value ? throw new InvalidTimeZoneException() : obj;
    }
}
