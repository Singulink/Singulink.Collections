using System.Runtime.CompilerServices;

namespace Singulink.Collections.Tests.GroupedSet;

[PrefixTestClass]
public class ComparerTests
{
    [TestMethod]
    public void DefaultComparersAreReported()
    {
        var set = new GroupedSet<string, int>();
        set.KeyComparer.ShouldBeSameAs(EqualityComparer<string>.Default);
        set.ItemComparer.ShouldBeSameAs(EqualityComparer<int>.Default);

        var nullComparers = new GroupedSet<int, string>(null, null);
        nullComparers.KeyComparer.ShouldBeSameAs(EqualityComparer<int>.Default);
        nullComparers.ItemComparer.ShouldBeSameAs(EqualityComparer<string>.Default);

        var explicitDefaults = new GroupedSet<int, int>(EqualityComparer<int>.Default, EqualityComparer<int>.Default);
        explicitDefaults.KeyComparer.ShouldBeSameAs(EqualityComparer<int>.Default);
        explicitDefaults.Add(1, 2);
        explicitDefaults.Contains(1, 2).ShouldBeTrue();
    }

    [TestMethod]
    public void CustomComparersAreReportedAndUsed()
    {
        var set = new GroupedSet<string, string>(StringComparer.OrdinalIgnoreCase, StringComparer.OrdinalIgnoreCase);
        set.KeyComparer.ShouldBeSameAs(StringComparer.OrdinalIgnoreCase);
        set.ItemComparer.ShouldBeSameAs(StringComparer.OrdinalIgnoreCase);

        set.TryAdd("Group", "Item").ShouldBeTrue();
        set.TryAdd("GROUP", "ITEM").ShouldBeFalse();
        set.TryAdd("GROUP", "other").ShouldBeTrue();
        set.TryAdd("else", "item").ShouldBeFalse();
        set.Add("GROUP", "ITEM").ShouldBeFalse();
        AddFailures.ShouldThrowItemInOtherGroup(() => set.Add("else", "item"));

        set.Count.ShouldBe(1);
        set.ItemCount.ShouldBe(2);

        // The group and item that were added first are the ones that the set holds.
        set.Keys.Single().ShouldBe("Group");
        set.GroupKeyOf("ITEM").ShouldBe("Group");
        set["group"].ShouldBe(["Item", "other"]);
        set["group"].Key.ShouldBe("Group");

        set.ContainsItem("item").ShouldBeTrue();
        set.Contains("GROUP", "item").ShouldBeTrue();
        set.ContainsKey("gROUP").ShouldBeTrue();
        set.GetItemCount("GROUP").ShouldBe(2);
        set["GROUP"].Contains("OTHER").ShouldBeTrue();

        set.Remove("group", "ITEM").ShouldBeTrue();
        set.RemoveGroup("GROUP").ShouldBeTrue();
        set.ItemCount.ShouldBe(0);
    }

    [TestMethod]
    public void AddOrMoveKeepsTheItemAndGroupThatTheSetHolds()
    {
        var set = new GroupedSet<string, string>(StringComparer.OrdinalIgnoreCase, StringComparer.OrdinalIgnoreCase)
            .With("a", "Item")
            .With("b", "Other");

        set.AddOrMove("B", "ITEM");

        set["b"].ShouldBe(["Other", "Item"]);
        set.Keys.Single().ShouldBe("b");
        set.ContainsKey("a").ShouldBeFalse();
    }

    [TestMethod]
    public void ValueTypeItemsWithACustomComparer()
    {
        var set = new GroupedSet<int, int>(new ModuloComparer(1000), new ModuloComparer(100));
        var model = new GroupedSetModel<int, int>(new ModuloComparer(1000), new ModuloComparer(100));

        set.TryAdd(1, 5).ShouldBeTrue();
        set.TryAdd(1001, 105).ShouldBeFalse();
        set.TryAdd(1001, 6).ShouldBeTrue();
        set.Add(2001, 205).ShouldBeFalse();
        AddFailures.ShouldThrowItemInOtherGroup(() => set.Add(2, 205));
        model.Add(1, 5);
        model.Add(1001, 6);

        set.Count.ShouldBe(1);
        set.ContainsItem(205).ShouldBeTrue();
        set.Contains(2001, 306).ShouldBeTrue();
        set.GroupKeyOf(905).ShouldBe(1);
        model.ShouldMatch(set);
    }

    [TestMethod]
    public void EveryGroupAndItemInOneBucketStillWorks()
    {
        // All hash codes are equal, so every lookup has to walk one long chain and tell the entries apart with Equals.
        var comparer = new ConstantHashComparer();
        var set = new GroupedSet<int, int>(comparer, comparer);
        var model = new GroupedSetModel<int, int>(comparer, comparer);

        for (int i = 0; i < 300; i++)
        {
            set.Add(i % 20, i);
            model.Add(i % 20, i);
        }

        model.ShouldMatch(set);

        for (int i = 0; i < 300; i += 3)
        {
            set.RemoveItem(i).ShouldBeTrue();
            model.Remove(i);
        }

        for (int group = 0; group < 20; group += 4)
        {
            set.RemoveGroup(group).ShouldBeTrue();
            model.RemoveGroup(group);
        }

        model.ShouldMatch(set);

        for (int i = 1000; i < 1100; i++)
        {
            set.Add(i % 30, i);
            model.Add(i % 30, i);
        }

        set.TrimExcess();
        model.ShouldMatch(set);
    }

    [TestMethod]
    public void GroupsComparedByReference()
    {
        var comparer = new ReferenceComparer<Holder>();
        var set = new GroupedSet<Holder, Guid>(comparer, null);

        // The holders are equal by value, which the set must not look at.
        var first = new Holder("same");
        var second = new Holder("same");
        var firstItem = Guid.NewGuid();
        var secondItem = Guid.NewGuid();

        set.TryAdd(first, firstItem).ShouldBeTrue();
        set.TryAdd(second, secondItem).ShouldBeTrue();
        set.TryAdd(second, firstItem).ShouldBeFalse();
        AddFailures.ShouldThrowItemInOtherGroup(() => set.Add(second, firstItem));

        set.Count.ShouldBe(2);
        set.GroupKeyOf(firstItem).ShouldBeSameAs(first);
        set.GroupKeyOf(secondItem).ShouldBeSameAs(second);
        set.Contains(second, firstItem).ShouldBeFalse();
        set.Remove(second, firstItem).ShouldBeFalse();
        set.ContainsKey(new Holder("same")).ShouldBeFalse();

        set.RemoveGroup(first).ShouldBeTrue();
        set.ContainsItem(firstItem).ShouldBeFalse();
        set.GroupKeyOf(secondItem).ShouldBeSameAs(second);
    }

    [TestMethod]
    public void ComparerThatThrowsLeavesTheSetUnchanged()
    {
        var keyComparer = new ThrowingComparer();
        var itemComparer = new ThrowingComparer();
        var set = new GroupedSet<int, int>(keyComparer, itemComparer);
        var model = new GroupedSetModel<int, int>();

        for (int i = 0; i < 20; i++)
        {
            set.Add(i % 4, i);
            model.Add(i % 4, i);
        }

        keyComparer.Throw = true;

        Should.Throw<InvalidTimeZoneException>(() => set.Add(1, 100));
        Should.Throw<InvalidTimeZoneException>(() => set.Add(99, 100));
        Should.Throw<InvalidTimeZoneException>(() => set.Add(2, 1));
        Should.Throw<InvalidTimeZoneException>(() => set.TryAdd(1, 100));
        Should.Throw<InvalidTimeZoneException>(() => set.AddOrMove(2, 1));
        Should.Throw<InvalidTimeZoneException>(() => set.AddOrMove(99, 100));
        Should.Throw<InvalidTimeZoneException>(() => set.RemoveGroup(1));

        keyComparer.Throw = false;
        itemComparer.Throw = true;

        Should.Throw<InvalidTimeZoneException>(() => set.Add(1, 100));
        Should.Throw<InvalidTimeZoneException>(() => set.TryAdd(1, 1));
        Should.Throw<InvalidTimeZoneException>(() => set.AddOrMove(2, 1));
        Should.Throw<InvalidTimeZoneException>(() => set.RemoveItem(1));
        Should.Throw<InvalidTimeZoneException>(() => set.Remove(1, 1));

        // Removing a group does not use the item comparer at all, since each entry keeps its hash code.
        set.RemoveGroup(3).ShouldBeTrue();
        model.RemoveGroup(3);

        itemComparer.Throw = false;
        model.ShouldMatch(set);

        // Neither does growing.
        itemComparer.Throw = true;
        keyComparer.Throw = true;
        set.EnsureCapacity(1000, 1000);
        set.TrimExcess();
        itemComparer.Throw = false;
        keyComparer.Throw = false;

        model.ShouldMatch(set);
    }

    [TestMethod]
    public void ComparerThatChangesTheSetDuringAnOperationMakesTheOperationThrow()
    {
        var keyComparer = new ReentrantComparer();
        var itemComparer = new ReentrantComparer();
        var set = new GroupedSet<int, int>(keyComparer, itemComparer);
        var model = new GroupedSetModel<int, int>();

        set.Add(1, 10);
        set.Add(2, 20);
        model.Add(1, 10);
        model.Add(2, 20);

        // The change that the comparer makes stands, and the operation that was looking things up when it happened does nothing.
        keyComparer.OnEquals = () => set.RemoveItem(20);
        Should.Throw<InvalidOperationException>(() => set.Add(2, 30));
        model.Remove(20);
        model.ShouldMatch(set);

        set.Add(2, 20);
        model.Add(2, 20);

        keyComparer.OnEquals = () => set.RemoveItem(20);
        Should.Throw<InvalidOperationException>(() => set.AddOrMove(2, 10));
        model.Remove(20);
        model.ShouldMatch(set);

        set.Add(2, 20);
        model.Add(2, 20);

        keyComparer.OnEquals = () => set.Add(3, 30);
        Should.Throw<InvalidOperationException>(() => set.Remove(2, 20));
        model.Add(3, 30);
        model.ShouldMatch(set);

        itemComparer.OnEquals = () => set.Add(4, 40);
        Should.Throw<InvalidOperationException>(() => set.RemoveItem(10));
        model.Add(4, 40);
        model.ShouldMatch(set);

        keyComparer.OnEquals = () => set.Add(5, 50);
        Should.Throw<InvalidOperationException>(() => set.RemoveGroup(1));
        model.Add(5, 50);
        model.ShouldMatch(set);

        // An add of an item that is in the set reports the change rather than the item, whichever lookup the change happened in.
        keyComparer.OnEquals = () => set.Add(6, 60);
        Should.Throw<InvalidOperationException>(() => set.Add(2, 20));
        model.Add(6, 60);
        model.ShouldMatch(set);

        itemComparer.OnEquals = () => set.Add(7, 70);
        Should.Throw<InvalidOperationException>(() => set.Add(1, 20));
        model.Add(7, 70);
        model.ShouldMatch(set);

        keyComparer.OnEquals = () => set.Add(8, 80);
        Should.Throw<InvalidOperationException>(() => set.TryAdd(1, 11));
        model.Add(8, 80);
        model.ShouldMatch(set);

        itemComparer.OnEquals = () => set.RemoveItem(80);
        Should.Throw<InvalidOperationException>(() => set.TryAdd(1, 20, out _));
        model.Remove(80);
        model.ShouldMatch(set);

        keyComparer.OnEquals = () => set.Add(9, 90);
        Should.Throw<InvalidOperationException>(() => set.TryAdd(1, 12, out _));
        model.Add(9, 90);
        model.ShouldMatch(set);

        // Without a change in between, everything works as usual.
        set.RemoveItem(10).ShouldBeTrue();
        set.RemoveGroup(2).ShouldBeTrue();
        model.Remove(10);
        model.RemoveGroup(2);
        model.ShouldMatch(set);
    }

    private sealed class Holder(string name)
    {
        public string Name => name;

        public override bool Equals(object? obj) => obj is Holder other && other.Name == Name;

        public override int GetHashCode() => Name.GetHashCode();
    }

    private sealed class ReferenceComparer<T> : IEqualityComparer<T> where T : class
    {
        public bool Equals(T? x, T? y) => ReferenceEquals(x, y);

        public int GetHashCode(T obj) => RuntimeHelpers.GetHashCode(obj);
    }

    private sealed class ConstantHashComparer : IEqualityComparer<int>
    {
        public bool Equals(int x, int y) => x == y;

        public int GetHashCode(int obj) => 42;
    }

    private sealed class ThrowingComparer : IEqualityComparer<int>
    {
        public bool Throw { get; set; }

        public bool Equals(int x, int y) => Throw ? throw new InvalidTimeZoneException() : x == y;

        public int GetHashCode(int obj) => Throw ? throw new InvalidTimeZoneException() : obj;
    }

    private sealed class ReentrantComparer : IEqualityComparer<int>
    {
        // Called by the next comparison, once.
        public Action? OnEquals { get; set; }

        public bool Equals(int x, int y)
        {
            var action = OnEquals;
            OnEquals = null;
            action?.Invoke();

            return x == y;
        }

        public int GetHashCode(int obj) => obj;
    }
}
