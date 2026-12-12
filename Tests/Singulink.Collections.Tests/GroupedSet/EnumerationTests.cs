using System.Collections;

namespace Singulink.Collections.Tests.GroupedSet;

[PrefixTestClass]
public class EnumerationTests
{
    private static GroupedSet<string, int> Create() => new GroupedSet<string, int>()
        .With("a", 1)
        .With("a", 2)
        .With("b", 3)
        .With("a", 4)
        .With("c", 5);

    public static IEnumerable<object[]> Changes => [
        [new Action<GroupedSet<string, int>>(s => s.Add("a", 99))],
        [new Action<GroupedSet<string, int>>(s => s.Add("new", 99))],
        [new Action<GroupedSet<string, int>>(s => s.TryAdd("b", 99))],
        [new Action<GroupedSet<string, int>>(s => s.TryAdd("b", 99, out _))],
        [new Action<GroupedSet<string, int>>(s => s.AddOrMove("b", 1))],
        [new Action<GroupedSet<string, int>>(s => s.AddOrMove("a", 99))],
        [new Action<GroupedSet<string, int>>(s => s.RemoveItem(1))],
        [new Action<GroupedSet<string, int>>(s => s.RemoveItem(5, out _))],
        [new Action<GroupedSet<string, int>>(s => s.Remove("a", 2))],
        [new Action<GroupedSet<string, int>>(s => s.RemoveGroup("a"))],
        [new Action<GroupedSet<string, int>>(s => s.Clear())],
        [new Action<GroupedSet<string, int>>(s => s.TrimExcess())],
        [new Action<GroupedSet<string, int>>(s => s.TrimExcess(10, 20))],
        [new Action<GroupedSet<string, int>>(s => s.EnsureCapacity(100, 0))],
        [new Action<GroupedSet<string, int>>(s => s.EnsureCapacity(0, 100))],
        [new Action<GroupedSet<string, int>>(s => s.TryAddRange("a", [1, 99]))],
        [new Action<GroupedSet<string, int>>(s => s.TryAddRange("new", new List<int> { 99 }))],
        [new Action<GroupedSet<string, int>>(s => s.AddOrMoveRange("b", [1]))],
        [new Action<GroupedSet<string, int>>(s => s.AddOrMoveRange("new", s["a"]))],
        [new Action<GroupedSet<string, int>>(s => s.MoveGroup("a", "b"))],
        [new Action<GroupedSet<string, int>>(s => s.MoveGroup("a", "new"))],
    ];

    public static IEnumerable<object[]> NonChanges => [
        [new Action<GroupedSet<string, int>>(s => s.TryAdd("b", 1))],
        [new Action<GroupedSet<string, int>>(s => s.TryAdd("b", 1, out _))],
        [new Action<GroupedSet<string, int>>(s => s.AddOrMove("a", 1))],
        [new Action<GroupedSet<string, int>>(s => s.RemoveItem(99))],
        [new Action<GroupedSet<string, int>>(s => s.RemoveItem(99, out _))],
        [new Action<GroupedSet<string, int>>(s => s.Remove("b", 1))],
        [new Action<GroupedSet<string, int>>(s => s.RemoveGroup("missing"))],
        [new Action<GroupedSet<string, int>>(s => s.EnsureCapacity(1, 1))],
        [new Action<GroupedSet<string, int>>(s => s.ContainsItem(1))],
        [new Action<GroupedSet<string, int>>(s => s.TryGetGroup("a", out _))],
        [new Action<GroupedSet<string, int>>(s => _ = s["a"].Count)],
        [new Action<GroupedSet<string, int>>(s => _ = s.AsReadOnly()["a"].Count)],
        [new Action<GroupedSet<string, int>>(s => _ = s.ToLookup())],
        [new Action<GroupedSet<string, int>>(s => s.TryAddRange("a", [3, 1]))],
        [new Action<GroupedSet<string, int>>(s => s.TryAddRange("new", Array.Empty<int>()))],
        [new Action<GroupedSet<string, int>>(s => s.TryAddRange("b", s["a"]))],
        [new Action<GroupedSet<string, int>>(s => s.AddOrMoveRange("a", [1, 2, 4]))],
        [new Action<GroupedSet<string, int>>(s => s.AddOrMoveRange("a", s["a"]))],
        [new Action<GroupedSet<string, int>>(s => s.AddOrMoveRange("b", s["missing"]))],
        [new Action<GroupedSet<string, int>>(s => s.MoveGroup("missing", "a"))],
        [new Action<GroupedSet<string, int>>(s => s.MoveGroup("a", "a"))],
        [new Action<GroupedSet<string, int>>(s => new GroupedSet<string, int>().Clear())],
    ];

    [TestMethod]
    public void ItemsEnumerateEveryItemOnce()
    {
        var set = Create();

        set.Items.OrderBy(i => i).ShouldBe([1, 2, 3, 4, 5]);

        var items = new List<int>();

        foreach (int item in set.Items)
            items.Add(item);

        items.OrderBy(i => i).ShouldBe([1, 2, 3, 4, 5]);

        var untyped = new List<object?>();

        foreach (object? item in (IEnumerable)set.Items)
            untyped.Add(item);

        untyped.Count.ShouldBe(5);
    }

    [TestMethod]
    public void EnumerationSkipsWhatWasRemoved()
    {
        var set = Create();
        set.RemoveItem(2);
        set.RemoveGroup("b");

        set.Items.OrderBy(i => i).ShouldBe([1, 4, 5]);
        set.Keys.OrderBy(k => k).ShouldBe(["a", "c"]);
        set.Groups.Select(g => g.Key).OrderBy(k => k).ShouldBe(["a", "c"]);
        set.Enumerate().Select(g => g.Key).OrderBy(k => k).ShouldBe(["a", "c"]);
    }

    [TestMethod]
    [DynamicData(nameof(Changes))]
    public void ChangeInvalidatesEveryEnumerator(Action<GroupedSet<string, int>> change)
    {
        var set = Create();
        var readOnly = set.AsReadOnly();

        var setEnumerator = set.GetEnumerator();
        var groupsEnumerator = set.Groups.GetEnumerator();
        var keysEnumerator = set.Keys.GetEnumerator();
        var itemsEnumerator = set.Items.GetEnumerator();
        var groupEnumerator = set["a"].GetEnumerator();
        var otherGroupEnumerator = set["c"].GetEnumerator();
        IEnumerator<GroupedSet<string, int>.Group> boxedEnumerator = ((IEnumerable<GroupedSet<string, int>.Group>)set.Groups).GetEnumerator();

        // The read-only wrapper enumerates through the same enumerators of the set.
        using var readOnlyGroupsEnumerator = readOnly.Groups.GetEnumerator();
        using var readOnlyGroupEnumerator = readOnly["a"].GetEnumerator();
        using var readOnlyItemEnumerator = readOnly.GetEnumerator();
        using var readOnlyKeysEnumerator = readOnly.Keys.GetEnumerator();
        using var readOnlyItemsEnumerator = readOnly.Items.GetEnumerator();

        setEnumerator.MoveNext().ShouldBeTrue();
        keysEnumerator.MoveNext().ShouldBeTrue();
        groupEnumerator.MoveNext().ShouldBeTrue();
        groupsEnumerator.MoveNext().ShouldBeTrue();
        readOnlyGroupsEnumerator.MoveNext().ShouldBeTrue();
        readOnlyGroupEnumerator.MoveNext().ShouldBeTrue();

        change(set);

        Throws(ref setEnumerator).ShouldBeTrue();
        Throws(ref groupsEnumerator).ShouldBeTrue();
        Throws(ref keysEnumerator).ShouldBeTrue();
        Throws(ref itemsEnumerator).ShouldBeTrue();
        Throws(ref groupEnumerator).ShouldBeTrue();
        Throws(ref otherGroupEnumerator).ShouldBeTrue();
        Should.Throw<InvalidOperationException>(() => boxedEnumerator.MoveNext());
        Should.Throw<InvalidOperationException>(() => readOnlyGroupsEnumerator.MoveNext());
        Should.Throw<InvalidOperationException>(() => readOnlyGroupEnumerator.MoveNext());
        Should.Throw<InvalidOperationException>(() => readOnlyItemEnumerator.MoveNext());
        Should.Throw<InvalidOperationException>(() => readOnlyKeysEnumerator.MoveNext());
        Should.Throw<InvalidOperationException>(() => readOnlyItemsEnumerator.MoveNext());

        // And keeps throwing.
        Throws(ref setEnumerator).ShouldBeTrue();
        Throws(ref itemsEnumerator).ShouldBeTrue();
    }

    [TestMethod]
    [DynamicData(nameof(NonChanges))]
    public void OperationThatChangesNothingKeepsEnumeratorsValid(Action<GroupedSet<string, int>> operation)
    {
        var set = Create();

        var setEnumerator = set.GetEnumerator();
        var groupsEnumerator = set.Groups.GetEnumerator();
        var keysEnumerator = set.Keys.GetEnumerator();
        var itemsEnumerator = set.Items.GetEnumerator();
        var groupEnumerator = set["a"].GetEnumerator();
        using var readOnlyGroupsEnumerator = set.AsReadOnly().Groups.GetEnumerator();

        setEnumerator.MoveNext().ShouldBeTrue();

        operation(set);

        Throws(ref setEnumerator).ShouldBeFalse();
        Throws(ref groupsEnumerator).ShouldBeFalse();
        Throws(ref keysEnumerator).ShouldBeFalse();
        Throws(ref itemsEnumerator).ShouldBeFalse();
        Throws(ref groupEnumerator).ShouldBeFalse();
        readOnlyGroupsEnumerator.MoveNext().ShouldBeTrue();
    }

    [TestMethod]
    public void EnumeratorsCreatedAfterAChangeWork()
    {
        var set = Create();
        var stale = set.Items.GetEnumerator();

        set.Add("a", 6);

        Throws(ref stale).ShouldBeTrue();
        set.Items.OrderBy(i => i).ShouldBe([1, 2, 3, 4, 5, 6]);
        set["a"].ShouldBe([1, 2, 4, 6]);
        set.Enumerate().Select(g => g.Key).OrderBy(k => k).ShouldBe(["a", "b", "c"]);
    }

    [TestMethod]
    public void EnumeratorsEndAndStayEnded()
    {
        var set = new GroupedSet<string, int>().With("a", 1);

        using var items = set.Items.GetEnumerator();
        items.MoveNext().ShouldBeTrue();
        items.Current.ShouldBe(1);
        items.MoveNext().ShouldBeFalse();
        items.MoveNext().ShouldBeFalse();
        items.Current.ShouldBe(0);

        using var keys = set.Keys.GetEnumerator();
        keys.MoveNext().ShouldBeTrue();
        keys.Current.ShouldBe("a");
        keys.MoveNext().ShouldBeFalse();
        keys.MoveNext().ShouldBeFalse();
        keys.Current.ShouldBeNull();

        using var groups = set.GetEnumerator();
        groups.MoveNext().ShouldBeTrue();
        groups.Current.Key.ShouldBe("a");
        groups.Current.ShouldBe([1]);
        groups.MoveNext().ShouldBeFalse();
        groups.MoveNext().ShouldBeFalse();
        (groups.Current == default).ShouldBeTrue();

        IEnumerator untypedItems = set.Items.GetEnumerator();
        untypedItems.MoveNext().ShouldBeTrue();
        untypedItems.Current.ShouldBe(1);
        Should.Throw<NotSupportedException>(untypedItems.Reset);

        IEnumerator untypedGroups = set.GetEnumerator();
        untypedGroups.MoveNext().ShouldBeTrue();
        untypedGroups.Current.ShouldBeOfType<GroupedSet<string, int>.Group>();
        Should.Throw<NotSupportedException>(untypedGroups.Reset);
    }

    [TestMethod]
    public void ItemCollection()
    {
        var set = Create();
        var items = set.Items;

        items.ShouldBeSameAs(set.Items);
        items.Count.ShouldBe(5);
        items.Contains(3).ShouldBeTrue();
        items.Contains(99).ShouldBeFalse();

        int[] exact = new int[5];
        items.CopyTo(exact);
        exact.OrderBy(i => i).ShouldBe([1, 2, 3, 4, 5]);

        int[] offset = new int[7];
        items.CopyTo(offset, 2);
        offset.Take(2).ShouldBe([0, 0]);
        offset.Skip(2).OrderBy(i => i).ShouldBe([1, 2, 3, 4, 5]);

        Should.Throw<ArgumentException>(() => items.CopyTo(new int[4]));
        Should.Throw<ArgumentException>(() => items.CopyTo(new int[6], 2));
        Should.Throw<ArgumentOutOfRangeException>(() => items.CopyTo(new int[6], -1));
        Should.Throw<ArgumentOutOfRangeException>(() => items.CopyTo(new int[6], 7));

        // The collection is a view of the set.
        set.Add("d", 6);
        set.RemoveGroup("a");
        items.Count.ShouldBe(3);
        items.OrderBy(i => i).ShouldBe([3, 5, 6]);

        items.TryGetValue(6, out int actual).ShouldBeTrue();
        actual.ShouldBe(6);
        items.TryGetValue(1, out actual).ShouldBeFalse();
        actual.ShouldBe(0);
    }

    [TestMethod]
    public void ItemCollectionCannotBeChanged()
    {
        var set = Create();

        ISet<int> items = set.Items;
        items.IsReadOnly.ShouldBeTrue();
        items.Count.ShouldBe(5);
        items.Contains(1).ShouldBeTrue();
        items.SetEquals([1, 2, 3, 4, 5]).ShouldBeTrue();
        items.IsSubsetOf([1, 2, 3, 4, 5, 6]).ShouldBeTrue();
        items.Overlaps([5, 6]).ShouldBeTrue();

        Should.Throw<NotSupportedException>(() => items.Add(6));
        Should.Throw<NotSupportedException>(() => ((ICollection<int>)items).Add(6));
        Should.Throw<NotSupportedException>(() => items.Remove(1));
        Should.Throw<NotSupportedException>(() => items.Clear());
        Should.Throw<NotSupportedException>(() => items.UnionWith([6]));
        Should.Throw<NotSupportedException>(() => items.ExceptWith([1]));
        Should.Throw<NotSupportedException>(() => items.IntersectWith([1]));
        Should.Throw<NotSupportedException>(() => items.SymmetricExceptWith([1, 6]));

        set.ItemCount.ShouldBe(5);
        set.ContainsItem(6).ShouldBeFalse();

        int[] copy = new int[5];
        items.CopyTo(copy, 0);
        copy.OrderBy(i => i).ShouldBe([1, 2, 3, 4, 5]);

#if !TESTING_NETSTANDARD21
        // The name is ambiguous where the library's own IReadOnlySet<T> for .NET Standard is used on a runtime that has the type.
        IReadOnlySet<int> readOnly = set.Items;
        readOnly.Count.ShouldBe(5);
        readOnly.Contains(5).ShouldBeTrue();
        readOnly.IsProperSupersetOf([1, 2]).ShouldBeTrue();
#endif
    }

    [TestMethod]
    public void KeyCollection()
    {
        var set = Create();
        var keys = set.Keys;

        keys.ShouldBeSameAs(set.Keys);
        keys.Count.ShouldBe(3);
        keys.Contains("a").ShouldBeTrue();
        keys.Contains("missing").ShouldBeFalse();
        keys.OrderBy(k => k).ShouldBe(["a", "b", "c"]);

        string[] array = new string[4];
        keys.CopyTo(array, 1);
        array[0].ShouldBeNull();
        array.Skip(1).OrderBy(k => k).ShouldBe(["a", "b", "c"]);

        Should.Throw<ArgumentException>(() => keys.CopyTo(new string[2], 0));
        Should.Throw<ArgumentOutOfRangeException>(() => keys.CopyTo(new string[4], -1));

        // The collection is a view of the set.
        set.Add("d", 6);
        set.RemoveGroup("a");
        keys.Count.ShouldBe(3);
        keys.OrderBy(k => k).ShouldBe(["b", "c", "d"]);

        ICollection<string> collection = keys;
        collection.IsReadOnly.ShouldBeTrue();
        Should.Throw<NotSupportedException>(() => collection.Add("x"));
        Should.Throw<NotSupportedException>(() => collection.Remove("b"));
        Should.Throw<NotSupportedException>(() => collection.Clear());

        IEnumerator untyped = ((IEnumerable)keys).GetEnumerator();
        untyped.MoveNext().ShouldBeTrue();
        untyped.Current.ShouldBeOfType<string>();
        Should.Throw<NotSupportedException>(untyped.Reset);
    }

    [TestMethod]
    public void KeysGroupsAndItemsComeInOneOrder()
    {
        // Keys, Groups and the set itself walk the same entries, so they agree on the order of the groups whatever was added and removed.
        var set = Create();
        set.RemoveGroup("b");
        set.AddAll("x", 10, 11);
        set.Add("y", 12);
        set.RemoveItem(5);
        set.Add("z", 13);

        string[] keys = set.Keys.ToArray();
        set.Groups.Select(g => g.Key).ShouldBe(keys);
        set.Enumerate().Select(g => g.Key).ShouldBe(keys);
        set.AsReadOnly().Groups.Select(g => g.Key).ShouldBe(keys);
        set.AsReadOnly().Enumerate().Select(g => g.Key).ShouldBe(keys);

        int[] copied = new int[set.ItemCount];
        set.Items.CopyTo(copied);
        copied.ShouldBe(set.Items.ToArray());
    }

    private static bool Throws<TEnumerator>(ref TEnumerator enumerator) where TEnumerator : IEnumerator
    {
        try
        {
            enumerator.MoveNext();
            return false;
        }
        catch (InvalidOperationException)
        {
            return true;
        }
    }
}
