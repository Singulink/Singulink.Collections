using System.Collections;
using System.Reflection;

namespace Singulink.Collections.Tests.GroupedSet;

[PrefixTestClass]
public class GroupTests
{
    // a: [1, 2, 4], b: [3].
    private static GroupedSet<string, int> Create() => new GroupedSet<string, int>()
        .With("a", 1)
        .With("a", 2)
        .With("b", 3)
        .With("a", 4);

    [TestMethod]
    public void ReportsKeyCountAndItems()
    {
        var set = Create();
        var group = set["a"];

        group.Key.ShouldBe("a");
        group.Count.ShouldBe(3);
        group.ShouldBe([1, 2, 4]);
        group.Contains(2).ShouldBeTrue();
        group.Contains(3).ShouldBeFalse();
        group.Contains(99).ShouldBeFalse();

        set["b"].ShouldBe([3]);
        set["b"].Count.ShouldBe(1);
    }

    [TestMethod]
    public void KeyIsTheStoredKeyOfAGroupThatIsInTheSet()
    {
        string stored = new('A', 1);
        var set = new GroupedSet<string, int>(StringComparer.OrdinalIgnoreCase, null).With(stored, 1);

        // A group that is in the set has the key that the set holds, whichever equal key it was asked for with.
        string asked = new('a', 1);
        var group = set[asked];
        group.Key.ShouldBeSameAs(stored);
        set.TryGetGroup(asked, out var found).ShouldBeTrue();
        found.Key.ShouldBeSameAs(stored);

        // A group that is not in the set has the key that it was asked for with.
        string missing = new('m', 2);
        var absent = set[missing];
        absent.Key.ShouldBeSameAs(missing);

        // The view keeps the key that it was created with: the group is added with another instance, and removed and added with another one again.
        string added = new('M', 2);
        set.Add(added, 5);
        absent.Key.ShouldBeSameAs(missing);
        absent.ShouldBe([5]);
        set["mm"].Key.ShouldBeSameAs(added);

        set.RemoveGroup("a");
        set.Add(asked, 6);
        group.Key.ShouldBeSameAs(stored);
        group.ShouldBe([6]);
        set["A"].Key.ShouldBeSameAs(asked);
        (group == set["A"]).ShouldBeTrue();
    }

    [TestMethod]
    public void StaysCurrentAsItsGroupChanges()
    {
        var set = Create();
        var group = set["a"];

        set.Add("a", 5);
        group.Count.ShouldBe(4);
        group.ShouldBe([1, 2, 4, 5]);

        set.RemoveItem(2);
        set.AddOrMove("a", 3);
        group.ShouldBe([1, 4, 5, 3]);
        group.Contains(2).ShouldBeFalse();
        group.Contains(3).ShouldBeTrue();

        set.AddOrMove("z", 1);
        group.ShouldBe([4, 5, 3]);
        set.TryAddRange("a", [7, 8]);
        group.ShouldBe([4, 5, 3, 7, 8]);
    }

    [TestMethod]
    public void IsEmptyWhileItsGroupIsNotInTheSet()
    {
        var set = Create();
        var missing = set["missing"];
        var a = set["a"];

        missing.Key.ShouldBe("missing");
        missing.Count.ShouldBe(0);
        missing.ToArray().ShouldBeEmpty();
        missing.Contains(1).ShouldBeFalse();
        missing.CopyTo([], 0);
        set.ContainsKey("missing").ShouldBeFalse();

        // Getting the view of a key did not add anything.
        set.Count.ShouldBe(2);

        // It gets the items once the group is added.
        set.Add("missing", 10);
        missing.ShouldBe([10]);
        missing.Contains(10).ShouldBeTrue();

        // A view of a group whose items are all removed reads as empty, and has the items of the group that is added with its key afterwards.
        set.RemoveGroup("a");
        a.Count.ShouldBe(0);
        a.ToArray().ShouldBeEmpty();
        a.Contains(1).ShouldBeFalse();

        foreach (int item in a)
            throw new ShouldAssertException($"Unexpected item {item}.");

        set.Add("a", 20);
        a.ShouldBe([20]);
    }

    [TestMethod]
    public void ViewThatWasTakenEarlierReadsAsOneThatIsTakenNow()
    {
        // Each of these changes which groups the set has or where their entries are.
        var changes = new Action<GroupedSet<string, int>>[] {
            s => s.Add("zzz", 1000),
            s => s.RemoveGroup("b"),
            s => {
                s.RemoveGroup("a");
                s.Add("first", 500);
                s.AddAll("a", 1, 2, 4);
            },
            s => {
                s.Add("b", 501);
                s.TrimExcess();
            },
            s => {
                s.Clear();
                s.Add("b", 3);
                s.AddAll("a", 1, 2, 4);
            },
            s => s.EnsureCapacity(100, 1000),
            s => s.MoveGroup("a", "moved"),
            s => {
                s.MoveGroup("b", "a");
                s.MoveGroup("a", "b");
                s.MoveGroup("b", "a");
            },
        };

        foreach (var change in changes)
        {
            var set = Create();
            var held = new[] { set["a"], set["b"], set["missing"], set["moved"] };

            change(set);

            foreach (var group in held)
            {
                var current = set[group.Key];

                group.Count.ShouldBe(current.Count);
                group.ToArray().ShouldBe(current.ToArray());
                (group == current).ShouldBeTrue();
                group.Contains(1).ShouldBe(current.Contains(1));
                group.Contains(3).ShouldBe(current.Contains(3));
                group.SetEquals(current.ToArray()).ShouldBeTrue();

                int[] copy = new int[current.Count];
                group.CopyTo(copy);
                copy.ShouldBe(current.ToArray());
            }
        }
    }

    [TestMethod]
    public void TryGetGroupGivesTheGroupOfAKeyThatIsInTheSet()
    {
        var set = Create();

        set.TryGetGroup("a", out var group).ShouldBeTrue();
        group.Key.ShouldBe("a");
        group.ShouldBe([1, 2, 4]);
        (group == set["a"]).ShouldBeTrue();

        // It is the same live view as the indexer gives.
        set.Add("a", 5);
        group.ShouldBe([1, 2, 4, 5]);

        // A key that is not in the set gives the default value, which is not a view of the set.
        set.TryGetGroup("missing", out var missing).ShouldBeFalse();
        (missing == default).ShouldBeTrue();
        (missing == set["missing"]).ShouldBeFalse();
        set.Add("missing", 9);
        missing.Count.ShouldBe(0);

        set.RemoveGroup("b");
        set.TryGetGroup("b", out _).ShouldBeFalse();
        set.Count.ShouldBe(2);

        Should.Throw<ArgumentNullException>(() => set.TryGetGroup(null!, out _));
    }

    [TestMethod]
    public void DefaultValueIsEmpty()
    {
        GroupedSet<string, int>.Group group = default;

        group.Count.ShouldBe(0);
        group.Key.ShouldBeNull();
        group.Contains(1).ShouldBeFalse();
        group.ToArray().ShouldBeEmpty();
        group.SetEquals([]).ShouldBeTrue();
        group.IsSubsetOf([1]).ShouldBeTrue();
        group.Overlaps([1]).ShouldBeFalse();
        group.CopyTo([], 0);
        group.CopyTo([]);

        foreach (int item in group)
            throw new ShouldAssertException($"Unexpected item {item}.");

        using var enumerator = group.GetEnumerator();
        enumerator.MoveNext().ShouldBeFalse();

        ((ICollection<int>)group).Count.ShouldBe(0);
    }

    [TestMethod]
    public void DefaultValueCannotBeChangedOrGivenAsACachingGroup()
    {
        // It belongs to no set, so there is nothing that an item could be added to or removed from.
        GroupedSet<string, int>.Group group = default;

        Should.Throw<InvalidOperationException>(() => group.Add(1));
        Should.Throw<InvalidOperationException>(() => group.Remove(1));
        Should.Throw<InvalidOperationException>(() => group.Clear());
        Should.Throw<InvalidOperationException>(() => group.UnionWith([1]));
        Should.Throw<InvalidOperationException>(() => group.ExceptWith([1]));
        Should.Throw<InvalidOperationException>(() => group.IntersectWith([1]));
        Should.Throw<InvalidOperationException>(() => group.SymmetricExceptWith([1]));
        Should.Throw<InvalidOperationException>(() => ((ICollection<int>)group).Add(1));
        Should.Throw<InvalidOperationException>(() => group.AsCaching());
        Should.Throw<InvalidOperationException>(() => group.AsReadOnlyCaching());
        Should.Throw<InvalidOperationException>(() => default(GroupedSet<string, int>.ReadOnlyGroup).AsCaching());

        // A collection expression or an initializer creates the default value and adds to it, which is the same.
        Should.Throw<InvalidOperationException>(() => { GroupedSet<string, int>.Group created = [1, 2]; });
        Should.Throw<InvalidOperationException>(() => _ = new GroupedSet<string, int>.Group { 1 });

        group.Count.ShouldBe(0);
    }

    [TestMethod]
    public void AsReadOnlyGivesAReadOnlyViewOfTheSameGroup()
    {
        var set = new GroupedSet<string, int>().With("a", 1, 2).With("b", 3);
        var group = set["a"];
        var readOnly = group.AsReadOnly();

        readOnly.Key.ShouldBe("a");
        readOnly.ShouldBe([1, 2]);
        (readOnly == set.AsReadOnly()["a"]).ShouldBeTrue();

        // It is a view of the group and not a copy, also of a group that is not in the set yet.
        group.Add(4);
        readOnly.ShouldBe([1, 2, 4]);

        var missing = set["missing"].AsReadOnly();
        missing.Count.ShouldBe(0);
        set.Add("missing", 9);
        missing.ShouldBe([9]);

        // The grouped set cannot be changed through it.
        Should.Throw<NotSupportedException>(() => ((ICollection<int>)readOnly).Add(5));
        ((ICollection<int>)readOnly).IsReadOnly.ShouldBeTrue();

        // The default value gives the default value.
        default(GroupedSet<string, int>.Group).AsReadOnly().ShouldBe(default(GroupedSet<string, int>.ReadOnlyGroup));
    }

    [TestMethod]
    public void AsReadOnlyCachingGivesAReadOnlyCachingGroupOfTheSameGroup()
    {
        var set = new GroupedSet<string, int>().With("a", 1, 2).With("b", 3);
        var group = set["a"];
        var readOnly = group.AsReadOnlyCaching();

        readOnly.ShouldBeOfType<GroupedSet<string, int>.ReadOnlyCachingGroup>();
        readOnly.Key.ShouldBe("a");
        readOnly.ShouldBe([1, 2]);
        (readOnly == set.AsReadOnly()["a"].AsCaching()).ShouldBeTrue();
        readOnly.ShouldNotBeSameAs(group.AsReadOnlyCaching());

        // It is a view of the group and not a copy, also of a group that is not in the set yet.
        group.Add(4);
        readOnly.ShouldBe([1, 2, 4]);

        var missing = set["missing"].AsReadOnlyCaching();
        missing.Count.ShouldBe(0);
        set.Add("missing", 9);
        missing.ShouldBe([9]);

        // The grouped set cannot be changed through it.
        Should.Throw<NotSupportedException>(() => ((ICollection<int>)readOnly).Add(5));
        ((ICollection<int>)readOnly).IsReadOnly.ShouldBeTrue();
    }

    [TestMethod]
    public void HoldsOnlyTheSetAndTheKey()
    {
        // A group is the set and the key and nothing else: what it has about its group it looks up when it is asked.
        var fields = typeof(GroupedSet<string, int>.Group).GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        fields.Select(f => f.FieldType).ShouldBe([typeof(GroupedSet<string, int>), typeof(string)], ignoreOrder: true);

        var readOnlyFields = typeof(GroupedSet<string, int>.ReadOnlyGroup).GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        readOnlyFields.Select(f => f.FieldType).ShouldBe([typeof(GroupedSet<string, int>), typeof(string)], ignoreOrder: true);

        System.Runtime.CompilerServices.Unsafe.SizeOf<GroupedSet<string, int>.Group>().ShouldBe(System.Runtime.CompilerServices.Unsafe.SizeOf<nint>() * 2);
        System.Runtime.CompilerServices.Unsafe.SizeOf<GroupedSet<object, object>.ReadOnlyGroup>().ShouldBe(System.Runtime.CompilerServices.Unsafe.SizeOf<nint>() * 2);
        System.Runtime.CompilerServices.Unsafe.SizeOf<GroupedSet<int, string>.Group>().ShouldBe(System.Runtime.CompilerServices.Unsafe.SizeOf<nint>() * 2);

        var type = typeof(GroupedSet<string, int>.Group);
        type.GetConstructors(BindingFlags.Public | BindingFlags.Instance).ShouldBeEmpty();
        type.GetFields(BindingFlags.Public | BindingFlags.Instance).ShouldBeEmpty();
        type.GetProperties(BindingFlags.Public | BindingFlags.Instance).Select(p => p.Name).OrderBy(n => n).ShouldBe(["Count", "Key"]);

        // It is a set that can be changed.
        type.GetInterfaces().ShouldContain(typeof(IKeyedSet<string, int>));
        ((ICollection<int>)Create()["a"]).IsReadOnly.ShouldBeFalse();
        ((ICollection<int>)default(GroupedSet<string, int>.Group)).IsReadOnly.ShouldBeFalse();
    }

    [TestMethod]
    public void DefaultValuesArraysAndQueries()
    {
        var set = Create();

        // Default values, in every way that the language has of writing one.
        GroupedSet<string, int>.Group none = default;
        var alsoNone = default(GroupedSet<string, int>.Group);
        GroupedSet<string, int>.Group? nullable = null;
        var array = new GroupedSet<string, int>.Group[2];
        var created = (GroupedSet<string, int>.Group)Activator.CreateInstance(typeof(GroupedSet<string, int>.Group))!;

        (none == alsoNone).ShouldBeTrue();
        (nullable.GetValueOrDefault() == none).ShouldBeTrue();
        (array[1] == none).ShouldBeTrue();
        (created == none).ShouldBeTrue();

        // Groups in arrays and lists, and through foreach and the query operators.
        array[0] = set["a"];
        GroupedSet<string, int>.Group[] groups = [set["a"], set["b"]];
        List<GroupedSet<string, int>.Group> list = [.. set.Groups];

        (groups[0] == array[0]).ShouldBeTrue();
        list.Count.ShouldBe(set.Count);
        list.Select(g => g.Key).ShouldBe(set.Keys);
        set.Groups.ToArray().Select(g => g.Key).ShouldBe(set.Keys);
        set.Groups.Count().ShouldBe(set.Count);
        set.Groups.SelectMany(g => g).OrderBy(i => i).ShouldBe(set.Items.OrderBy(i => i));
        set.Groups.Single(g => g.Key == "b").ToArray().ShouldBe(set["b"].ToArray());
        (set.Groups.FirstOrDefault(g => g.Key == "missing") == none).ShouldBeTrue();
        set.Groups.ToDictionary(g => g.Key, g => g.Count)["a"].ShouldBe(set.GetItemCount("a"));

        int count = 0;

        foreach (var group in set)
        {
            foreach (int item in group)
                count++;
        }

        count.ShouldBe(set.ItemCount);
    }

    [TestMethod]
    public void EqualityIsBySetAndKey()
    {
        var set = new GroupedSet<string, int>(StringComparer.OrdinalIgnoreCase, null).With("a", 1).With("b", 2);
        var other = new GroupedSet<string, int>(StringComparer.OrdinalIgnoreCase, null).With("a", 1);
        var a = set["a"];

        // Views of one set with keys that its comparer considers equal.
        (a == set["A"]).ShouldBeTrue();
        (a != set["A"]).ShouldBeFalse();
        a.Equals(set["A"]).ShouldBeTrue();
        a.Equals((object)set["A"]).ShouldBeTrue();
        a.GetHashCode().ShouldBe(set["A"].GetHashCode());

        set.TryGetGroup("A", out var found).ShouldBeTrue();
        (a == found).ShouldBeTrue();

        (a == set["b"]).ShouldBeFalse();
        (a != set["b"]).ShouldBeTrue();
        a.Equals(set["b"]).ShouldBeFalse();
        a.Equals("a").ShouldBeFalse();
        a.Equals(null).ShouldBeFalse();

        // The same key in another set is another group.
        (a == other["a"]).ShouldBeFalse();
        (a != other["a"]).ShouldBeTrue();
        a.GetHashCode().ShouldNotBe(other["a"].GetHashCode());

        // The same group from the set and from its group collection.
        (a == set.Groups.Single(g => g.Key == "a")).ShouldBeTrue();

        // A read-only group is another type: it is equal to the read-only groups of the same set and key, and to nothing else.
        var readOnlyA = set.AsReadOnly()["A"];
        (readOnlyA == new ReadOnlyGroupedSet<string, int>(set)["a"]).ShouldBeTrue();
        (readOnlyA != set.AsReadOnly()["b"]).ShouldBeTrue();
        readOnlyA.Equals(new ReadOnlyGroupedSet<string, int>(set)["a"]).ShouldBeTrue();
        readOnlyA.Equals((object)set.AsReadOnly()["a"]).ShouldBeTrue();
        readOnlyA.Equals((object)a).ShouldBeFalse();
        a.Equals((object)readOnlyA).ShouldBeFalse();
        readOnlyA.GetHashCode().ShouldBe(set.AsReadOnly()["a"].GetHashCode());
        (readOnlyA == other.AsReadOnly()["a"]).ShouldBeFalse();
        (default(GroupedSet<string, int>.ReadOnlyGroup) == default).ShouldBeTrue();
        (readOnlyA == default).ShouldBeFalse();
        default(GroupedSet<string, int>.ReadOnlyGroup).GetHashCode().ShouldBe(0);

        // Two views of a key that is not in the set are equal too, and stay so whether the group is added or not.
        var missing = set["missing"];
        (missing == set["MISSING"]).ShouldBeTrue();
        missing.GetHashCode().ShouldBe(set["MISSING"].GetHashCode());
        (missing == a).ShouldBeFalse();
        set.Add("Missing", 9);
        (missing == set["MISSING"]).ShouldBeTrue();

        // The default value is equal to itself only.
        GroupedSet<string, int>.Group none = default;
        (none == default).ShouldBeTrue();
        none.Equals(default).ShouldBeTrue();
        none.GetHashCode().ShouldBe(default(GroupedSet<string, int>.Group).GetHashCode());
        (none == a).ShouldBeFalse();
        (a == none).ShouldBeFalse();
        (none == set["unknown"]).ShouldBeFalse();
    }

    [TestMethod]
    public void CopyTo()
    {
        var set = Create();
        var group = set["a"];

        int[] exact = new int[3];
        group.CopyTo(exact);
        exact.ShouldBe([1, 2, 4]);

        int[] offset = new int[5];
        group.CopyTo(offset, 1);
        offset.ShouldBe([0, 1, 2, 4, 0]);

        Should.Throw<ArgumentException>(() => group.CopyTo(new int[2]));
        Should.Throw<ArgumentException>(() => group.CopyTo(new int[4], 2));
        Should.Throw<ArgumentOutOfRangeException>(() => group.CopyTo(new int[4], -1));
        Should.Throw<ArgumentOutOfRangeException>(() => group.CopyTo(new int[4], 5));
        Should.Throw<ArgumentNullException>(() => group.CopyTo(null!));

        // A group that is not in the set copies nothing.
        set["missing"].CopyTo(offset, 5);
        offset.ShouldBe([0, 1, 2, 4, 0]);
        Should.Throw<ArgumentOutOfRangeException>(() => set["missing"].CopyTo(offset, 6));
    }

    [TestMethod]
    public void SetComparisonsCoverOnlyTheGroup()
    {
        var set = Create();
        var group = set["a"];

        group.SetEquals([4, 2, 1]).ShouldBeTrue();
        group.SetEquals([1, 2, 3, 4]).ShouldBeFalse();
        group.IsSubsetOf([1, 2, 3, 4]).ShouldBeTrue();
        group.IsProperSubsetOf([1, 2, 4]).ShouldBeFalse();
        group.IsProperSubsetOf(set.Items).ShouldBeTrue();
        group.IsSupersetOf([1, 4]).ShouldBeTrue();
        group.IsSupersetOf([1, 3]).ShouldBeFalse();
        group.IsProperSupersetOf([1, 4]).ShouldBeTrue();
        group.Overlaps([3, 9]).ShouldBeFalse();
        group.Overlaps([9, 4]).ShouldBeTrue();
        group.Overlaps(set["b"]).ShouldBeFalse();
        group.SetEquals(set["a"]).ShouldBeTrue();
    }

    [TestMethod]
    public void WorksThroughItsInterfaces()
    {
        var set = Create();

        IReadOnlyKeyedSet<string, int> keyedSet = set["a"];
        keyedSet.Key.ShouldBe("a");
        keyedSet.Count.ShouldBe(3);
        keyedSet.Contains(2).ShouldBeTrue();
        keyedSet.ShouldBe([1, 2, 4]);
        keyedSet.IsSupersetOf([1]).ShouldBeTrue();

        IGrouping<string, int> grouping = set["b"];
        grouping.Key.ShouldBe("b");
        grouping.ToArray().ShouldBe([3]);

        // The members that read work through the interfaces that also have members that change a collection.
        ISet<int> asSet = set["a"];
        asSet.Count.ShouldBe(3);
        asSet.Contains(4).ShouldBeTrue();
        asSet.Contains(3).ShouldBeFalse();
        asSet.SetEquals([4, 2, 1]).ShouldBeTrue();
        asSet.IsSubsetOf([1, 2, 4, 5]).ShouldBeTrue();
        asSet.IsProperSubsetOf([1, 2, 4]).ShouldBeFalse();
        asSet.IsSupersetOf([1, 2]).ShouldBeTrue();
        asSet.IsProperSupersetOf([1, 2]).ShouldBeTrue();
        asSet.Overlaps([9, 4]).ShouldBeTrue();

        ICollection<int> collection = set["a"];
        int[] copy = new int[4];
        collection.CopyTo(copy, 1);
        copy.ShouldBe([0, 1, 2, 4]);
        collection.Contains(2).ShouldBeTrue();

        // The boxed view stays current too.
        set.Add("a", 5);
        keyedSet.Count.ShouldBe(4);
        keyedSet.ShouldBe([1, 2, 4, 5]);
        asSet.Count.ShouldBe(4);
        collection.Count.ShouldBe(4);

        var untyped = new List<object?>();

        foreach (object? item in (IEnumerable)set["a"])
            untyped.Add(item);

        untyped.ShouldBe([1, 2, 4, 5]);
    }

    [TestMethod]
    public void EnumeratorIsInvalidatedByAnyChangeToTheSet()
    {
        var set = Create();

        using var started = set["a"].GetEnumerator();
        using var notStarted = set["a"].GetEnumerator();
        using var ofMissing = set["missing"].GetEnumerator();
        IEnumerator<int> boxed = ((IEnumerable<int>)set["a"]).GetEnumerator();
        started.MoveNext().ShouldBeTrue();
        boxed.MoveNext().ShouldBeTrue();

        // A change to another group.
        set.Add("b", 9);

        Should.Throw<InvalidOperationException>(() => started.MoveNext());
        Should.Throw<InvalidOperationException>(() => notStarted.MoveNext());
        Should.Throw<InvalidOperationException>(() => ofMissing.MoveNext());
        Should.Throw<InvalidOperationException>(() => boxed.MoveNext());

        // The view itself is not invalidated, only what was enumerating.
        set["a"].ShouldBe([1, 2, 4]);

        // What changes nothing leaves an enumerator as it is.
        using var again = set["a"].GetEnumerator();
        again.MoveNext().ShouldBeTrue();
        set.TryAdd("b", 1).ShouldBeFalse();
        set.AddOrMove("a", 2);
        set.RemoveItem(99).ShouldBeFalse();
        set.TryAddRange("b", [1, 2]).ShouldBe(0);
        again.MoveNext().ShouldBeTrue();
        again.Current.ShouldBe(2);
    }

    [TestMethod]
    public void EnumeratorEndsAndStaysEnded()
    {
        var set = Create();
        var enumerator = set["a"].GetEnumerator();

        enumerator.Current.ShouldBe(0);
        enumerator.MoveNext().ShouldBeTrue();
        enumerator.Current.ShouldBe(1);
        enumerator.MoveNext().ShouldBeTrue();
        enumerator.MoveNext().ShouldBeTrue();
        enumerator.Current.ShouldBe(4);
        enumerator.MoveNext().ShouldBeFalse();
        enumerator.Current.ShouldBe(0);
        enumerator.MoveNext().ShouldBeFalse();
        enumerator.Dispose();

        IEnumerator<int> boxed = set["b"].GetEnumerator();
        boxed.MoveNext().ShouldBeTrue();
        ((IEnumerator)boxed).Current.ShouldBe(3);
        Should.Throw<NotSupportedException>(() => boxed.Reset());
    }
}
