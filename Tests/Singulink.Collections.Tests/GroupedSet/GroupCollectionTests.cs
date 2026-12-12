using System.Collections;

namespace Singulink.Collections.Tests.GroupedSet;

[PrefixTestClass]
public class GroupCollectionTests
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
    public void EmptySetHasNoGroups()
    {
        var set = new GroupedSet<string, int>();
        var groups = set.Groups;

        groups.Count.ShouldBe(0);
        groups.ShouldBeEmpty();
        groups.Contains(set["a"]).ShouldBeFalse();
        groups.Contains(default).ShouldBeFalse();
        groups.CopyTo([], 0);

        var enumerator = groups.GetEnumerator();
        enumerator.MoveNext().ShouldBeFalse();
        (enumerator.Current == default).ShouldBeTrue();

        var setEnumerator = set.GetEnumerator();
        setEnumerator.MoveNext().ShouldBeFalse();
    }

    [TestMethod]
    public void GroupsGiveEveryGroupOnceWithItsItems()
    {
        var set = Create(out _);
        var keys = new List<string>();

        foreach (var group in set.Groups)
        {
            keys.Add(group.Key);
            (group == set[group.Key]).ShouldBeTrue();
            set.Groups.Contains(group).ShouldBeTrue();

            switch (group.Key)
            {
                case "a":
                    group.ShouldBe([1, 2, 4]);
                    break;
                case "b":
                    group.ShouldBe([3, 6]);
                    break;
                default:
                    group.Key.ShouldBe("c");
                    group.ShouldBe([5]);
                    group.Count.ShouldBe(1);
                    break;
            }
        }

        keys.OrderBy(k => k).ShouldBe(["a", "b", "c"]);
        set.Groups.Count.ShouldBe(3);
        set.Groups.ShouldBeSameAs(set.Groups);
    }

    [TestMethod]
    public void EnumeratingTheSetGivesItsGroups()
    {
        var set = Create(out _);

        // foreach over the set gives its groups, and nothing else.
        var fromSet = new List<GroupedSet<string, int>.Group>();

        foreach (var group in set)
            fromSet.Add(group);

        fromSet.Select(g => g.Key).ShouldBe(set.Groups.Select(g => g.Key));
        fromSet.Select(g => g.Key).ShouldBe(set.Keys);

        // As a sequence, they are the group collection.
        IEnumerable<GroupedSet<string, int>.Group> sequence = set.Groups;
        sequence.Select(g => g.Key).ShouldBe(set.Keys);
        sequence.Sum(g => g.Count).ShouldBe(set.ItemCount);
        set.Groups.ToDictionary(g => g.Key, g => g.ToArray())["a"].ShouldBe([1, 2, 4]);

        object boxed = set;
        (boxed is IEnumerable).ShouldBeFalse();
        (boxed is IReadOnlyCollection<GroupedSet<string, int>.Group>).ShouldBeFalse();
        (boxed is ICollection<GroupedSet<string, int>.Group>).ShouldBeFalse();

        var enumerator = set.GetEnumerator();
        set.Add("z", 100);
        Should.Throw<InvalidOperationException>(() => enumerator.MoveNext());
    }

    [TestMethod]
    public void GroupsThatAreEnumeratedStayCurrent()
    {
        var set = Create(out var model);

        // A group that the enumeration gives is the view that the indexer gives. Changing the set ends the enumeration, so the groups are copied first.
        var groups = set.Groups.ToArray();

        foreach (var group in groups)
        {
            set.Add(group.Key, group.Key[0] * 100);
            model.Add(group.Key, group.Key[0] * 100);
        }

        foreach (var group in groups)
        {
            (group == set[group.Key]).ShouldBeTrue();
            group.ToArray().ShouldBe(set[group.Key].ToArray());
            group.Contains(group.Key[0] * 100).ShouldBeTrue();
        }

        set["a"].ShouldBe([1, 2, 4, 'a' * 100]);
        model.ShouldMatch(set);

        foreach (var group in groups)
        {
            if (group.Key != "b")
            {
                set.RemoveGroup(group.Key);
                model.RemoveGroup(group.Key);
            }
        }

        groups.Count(g => g.Count > 0).ShouldBe(1);
        set.Keys.ShouldBe(["b"]);
        model.ShouldMatch(set);
    }

    [TestMethod]
    public void GroupsMatchTheModelThroughChanges()
    {
        // The model compares a walk of the groups with itself, as well as everything else.
        var set = Create(out var model);

        set.RemoveItem(2);
        model.Remove(2);
        model.ShouldMatch(set);

        set.AddOrMove("c", 1);
        set.AddOrMove("new", 3);
        model.AddOrMove("c", 1);
        model.AddOrMove("new", 3);
        model.ShouldMatch(set);

        set.RemoveGroup("b");
        model.RemoveGroup("b");
        model.ShouldMatch(set);

        // Growth, and then trimming, which moves the group entries.
        string[] keys = Enumerable.Range(0, 23).Select(i => "g" + i).ToArray();

        for (int i = 100; i < 400; i++)
        {
            set.Add(keys[i % 23], i);
            model.Add(keys[i % 23], i);
        }

        model.ShouldMatch(set);

        for (int i = 100; i < 400; i += 3)
        {
            set.RemoveItem(i);
            model.Remove(i);
        }

        set.RemoveGroup("g5");
        model.RemoveGroup("g5");
        set.TrimExcess();
        model.ShouldMatch(set);

        set.EnsureCapacity(500, 1000);
        model.ShouldMatch(set);

        set.Clear();
        model.Clear();
        model.ShouldMatch(set);
        set.Groups.ShouldBeEmpty();

        set.Add("z", 1);
        model.Add("z", 1);
        model.ShouldMatch(set);
    }

    [TestMethod]
    public void GroupsThatWereGivenStayViewsOfTheirGroups()
    {
        var set = Create(out _);
        var groups = new GroupedSet<string, int>.Group[set.Count + 1];
        set.Groups.CopyTo(groups, 1);
        (groups[0] == default).ShouldBeTrue();

        var a = groups.Single(s => s.Key == "a");
        var b = set.Groups.Single(s => s.Key == "b");

        set.Add("a", 7);
        set.RemoveGroup("b");

        a.ShouldBe([1, 2, 4, 7]);
        b.Count.ShouldBe(0);
        set.Groups.Contains(b).ShouldBeFalse();

        set.Add("b", 8);
        b.ShouldBe([8]);
        set.Groups.Contains(b).ShouldBeTrue();
    }

    [TestMethod]
    public void GroupsOfAnotherSetAreNotContained()
    {
        var set = Create(out _);
        var other = Create(out _);

        set.Groups.Contains(other["a"]).ShouldBeFalse();
        set.Groups.Contains(set["missing"]).ShouldBeFalse();
        set.Groups.Contains(default).ShouldBeFalse();
        set.Groups.Contains(set["a"]).ShouldBeTrue();
    }

    [TestMethod]
    public void WalkingTheGroupsUsesNoComparerUntilAGroupIsRead()
    {
        var keyComparer = new ThrowingComparer();
        var itemComparer = new ThrowingComparer();
        var set = new GroupedSet<int, int>(keyComparer, itemComparer);

        for (int i = 0; i < 200; i++)
            set.Add(i % 17, i);

        set.RemoveGroup(3);
        set.RemoveItem(100);

        keyComparer.Throw = true;
        itemComparer.Throw = true;

        // Going from group to group and getting the key of each looks nothing up.
        var walked = new List<GroupedSet<int, int>.Group>();

        foreach (var group in set.Groups)
        {
            walked.Add(group);
            _ = group.Key;
        }

        walked.Count.ShouldBe(16);
        var copied = new GroupedSet<int, int>.Group[16];
        set.Groups.CopyTo(copied, 0);

        // A group is its key, so reading its items looks the key up, once for each call and once for an enumeration.
        Should.Throw<InvalidTimeZoneException>(() => walked[0].Count);
        Should.Throw<InvalidTimeZoneException>(() => walked[0].GetEnumerator());

        keyComparer.Throw = false;
        itemComparer.Throw = false;

        int items = 0;
        int counted = 0;

        foreach (var group in walked)
        {
            counted += group.Count;
            int hashed = keyComparer.HashCalls;

            foreach (int item in group)
                items++;

            (keyComparer.HashCalls - hashed).ShouldBe(1);
        }

        items.ShouldBe(set.ItemCount);
        counted.ShouldBe(set.ItemCount);
    }

    [TestMethod]
    public void ChangeDuringEnumerationThrows()
    {
        var set = Create(out _);
        var enumerator = set.Groups.GetEnumerator();
        enumerator.MoveNext().ShouldBeTrue();

        set.Add("a", 99);

        Should.Throw<InvalidOperationException>(() => enumerator.MoveNext());
        Should.Throw<InvalidOperationException>(() =>
        {
            foreach (var group in set.Groups)
                set.RemoveItem(99);
        });

        IEnumerator<GroupedSet<string, int>.Group> boxed = ((IEnumerable<GroupedSet<string, int>.Group>)set.Groups).GetEnumerator();
        boxed.MoveNext().ShouldBeTrue();
        set.RemoveGroup("c");
        Should.Throw<InvalidOperationException>(() => boxed.MoveNext());
    }

    [TestMethod]
    public void CollectionIsReadOnly()
    {
        var set = Create(out _);

        ICollection<GroupedSet<string, int>.Group> collection = set.Groups;
        collection.IsReadOnly.ShouldBeTrue();
        collection.Count.ShouldBe(3);
        collection.Contains(set["a"]).ShouldBeTrue();
        Should.Throw<NotSupportedException>(() => collection.Add(set["a"]));
        Should.Throw<NotSupportedException>(() => collection.Remove(set["a"]));
        Should.Throw<NotSupportedException>(() => collection.Clear());
        set.Count.ShouldBe(3);

        IReadOnlyCollection<GroupedSet<string, int>.Group> readOnly = set.Groups;
        readOnly.Count.ShouldBe(3);
        readOnly.Select(g => g.Key).OrderBy(k => k).ShouldBe(["a", "b", "c"]);

        int untyped = 0;

        foreach (object? group in (IEnumerable)set.Groups)
        {
            group.ShouldBeOfType<GroupedSet<string, int>.Group>();
            untyped++;
        }

        untyped.ShouldBe(3);

        IEnumerator enumerator = ((IEnumerable)set.Groups).GetEnumerator();
        Should.Throw<NotSupportedException>(enumerator.Reset);
    }

    [TestMethod]
    public void CopyToChecksTheArray()
    {
        var set = Create(out _);

        Should.Throw<ArgumentException>(() => set.Groups.CopyTo(new GroupedSet<string, int>.Group[2], 0));
        Should.Throw<ArgumentException>(() => set.Groups.CopyTo(new GroupedSet<string, int>.Group[3], 1));
        Should.Throw<ArgumentOutOfRangeException>(() => set.Groups.CopyTo(new GroupedSet<string, int>.Group[3], -1));

        var array = new GroupedSet<string, int>.Group[3];
        set.Groups.CopyTo(array, 0);
        array.Select(s => s.Key).OrderBy(g => g).ShouldBe(["a", "b", "c"]);
    }

    private sealed class ThrowingComparer : IEqualityComparer<int>
    {
        public bool Throw { get; set; }

        public int HashCalls { get; private set; }

        public bool Equals(int x, int y) => Throw ? throw new InvalidTimeZoneException() : x == y;

        public int GetHashCode(int obj)
        {
            HashCalls++;
            return Throw ? throw new InvalidTimeZoneException() : obj;
        }
    }
}
