using System.Collections;
using System.Reflection;

namespace Singulink.Collections.Tests.GroupedSet;

/// <summary>
/// Tests of the two caching group classes and of the conversions between the four kinds of group views.
/// </summary>
[PrefixTestClass]
public class CachingGroupTests
{
    // a: [1, 2, 4], b: [3].
    private static GroupedSet<string, int> Create() => new GroupedSet<string, int>()
        .With("a", 1)
        .With("a", 2)
        .With("b", 3)
        .With("a", 4);

    #region Conversions

    [TestMethod]
    public void AsCachingGivesANewCachingGroupOfTheSameGroup()
    {
        string stored = new('a', 1);
        var set = new GroupedSet<string, int>(StringComparer.OrdinalIgnoreCase, null).With(stored, 1, 2).With("b", 3);
        var group = set["A"];

        var caching = group.AsCaching();
        caching.ShouldBeOfType<GroupedSet<string, int>.CachingGroup>();
        caching.ShouldNotBeSameAs(group.AsCaching());
        caching.Key.ShouldBeSameAs(stored);
        caching.Count.ShouldBe(2);
        caching.ShouldBe([1, 2]);

        // It is a view of the group as the struct is: each shows what is changed through the other.
        caching.Add(5).ShouldBeTrue();
        group.ShouldBe([1, 2, 5]);
        group.Remove(1).ShouldBeTrue();
        caching.ShouldBe([2, 5]);

        // Of a group that is not in the set, with the key that the struct has.
        string asked = new('m', 2);
        var missing = set[asked].AsCaching();
        missing.Key.ShouldBeSameAs(asked);
        missing.Count.ShouldBe(0);
        missing.ShouldBeEmpty();
        missing.Contains(1).ShouldBeFalse();

        set.Add("MM", 9);
        missing.ShouldBe([9]);
        missing.Key.ShouldBeSameAs(asked);
    }

    [TestMethod]
    public void ReadOnlyGroupAsCachingGivesAReadOnlyCachingGroup()
    {
        var set = Create();
        var readOnly = set.AsReadOnly();

        var caching = readOnly["a"].AsCaching();
        caching.GetType().ShouldBe(typeof(GroupedSet<string, int>.ReadOnlyCachingGroup));
        caching.ShouldNotBeSameAs(readOnly["a"].AsCaching());
        caching.Key.ShouldBe("a");
        caching.ShouldBe([1, 2, 4]);

        set.Add("a", 5);
        caching.ShouldBe([1, 2, 4, 5]);
        caching.Count.ShouldBe(4);

        var missing = readOnly["missing"].AsCaching();
        missing.GetType().ShouldBe(typeof(GroupedSet<string, int>.ReadOnlyCachingGroup));
        missing.Count.ShouldBe(0);
        set.Add("missing", 9);
        missing.ShouldBe([9]);
    }

    [TestMethod]
    public void AsReadOnlyGivesOneReadOnlyCachingGroupOfTheSameGroup()
    {
        var set = Create();
        var caching = set["a"].AsCaching();

        var readOnly = caching.AsReadOnly();
        readOnly.GetType().ShouldBe(typeof(GroupedSet<string, int>.ReadOnlyCachingGroup));
        readOnly.ShouldBeSameAs(caching.AsReadOnly());
        readOnly.ShouldNotBeSameAs(set["a"].AsCaching().AsReadOnly());
        readOnly.Key.ShouldBe("a");
        readOnly.ShouldBe([1, 2, 4]);

        caching.Add(5);
        readOnly.ShouldBe([1, 2, 4, 5]);
        caching.Clear();
        readOnly.Count.ShouldBe(0);
        caching.Add(6);
        readOnly.ShouldBe([6]);
    }

    #endregion

    #region Reading

    [TestMethod]
    public void ReadsAsTheGroupDoes()
    {
        var set = Create();

        foreach (var caching in new[] { set["a"].AsCaching(), set.AsReadOnly()["a"].AsCaching(), set["a"].AsCaching().AsReadOnly() })
        {
            caching.Key.ShouldBe("a");
            caching.Count.ShouldBe(3);
            caching.Contains(2).ShouldBeTrue();
            caching.Contains(3).ShouldBeFalse();
            caching.Contains(99).ShouldBeFalse();
            caching.ShouldBe([1, 2, 4]);

            int[] exact = new int[3];
            caching.CopyTo(exact);
            exact.ShouldBe([1, 2, 4]);

            int[] offset = new int[5];
            caching.CopyTo(offset, 1);
            offset.ShouldBe([0, 1, 2, 4, 0]);

            Should.Throw<ArgumentException>(() => caching.CopyTo(new int[2]));
            Should.Throw<ArgumentOutOfRangeException>(() => caching.CopyTo(new int[4], -1));
            Should.Throw<ArgumentNullException>(() => caching.CopyTo(null!));

            caching.SetEquals([4, 2, 1]).ShouldBeTrue();
            caching.SetEquals([1, 2, 3, 4]).ShouldBeFalse();
            caching.IsSubsetOf([1, 2, 3, 4]).ShouldBeTrue();
            caching.IsProperSubsetOf([1, 2, 4]).ShouldBeFalse();
            caching.IsProperSubsetOf(set.Items).ShouldBeTrue();
            caching.IsSupersetOf([1, 4]).ShouldBeTrue();
            caching.IsSupersetOf([1, 3]).ShouldBeFalse();
            caching.IsProperSupersetOf([1, 4]).ShouldBeTrue();
            caching.Overlaps([3, 9]).ShouldBeFalse();
            caching.Overlaps([9, 4]).ShouldBeTrue();
            caching.Overlaps(set["b"]).ShouldBeFalse();
            caching.SetEquals(set["a"]).ShouldBeTrue();
            caching.SetEquals(caching).ShouldBeTrue();

            // Through the interfaces.
            IReadOnlyKeyedSet<string, int> keyedSet = caching;
            keyedSet.Key.ShouldBe("a");
            keyedSet.Count.ShouldBe(3);
            keyedSet.Contains(4).ShouldBeTrue();
            keyedSet.IsSupersetOf([1]).ShouldBeTrue();

            IGrouping<string, int> grouping = caching;
            grouping.Key.ShouldBe("a");
            grouping.ToArray().ShouldBe([1, 2, 4]);

            ISet<int> asSet = caching;
            asSet.Count.ShouldBe(3);
            asSet.Contains(3).ShouldBeFalse();
            asSet.SetEquals([4, 2, 1]).ShouldBeTrue();
            asSet.Overlaps([9, 4]).ShouldBeTrue();

            var untyped = new List<object?>();

            foreach (object? item in (IEnumerable)caching)
                untyped.Add(item);

            untyped.ShouldBe([1, 2, 4]);
        }

        // A group that is not in the set.
        foreach (var missing in new[] { set["missing"].AsCaching(), set.AsReadOnly()["missing"].AsCaching() })
        {
            missing.Key.ShouldBe("missing");
            missing.Count.ShouldBe(0);
            missing.Contains(1).ShouldBeFalse();
            missing.ShouldBeEmpty();
            missing.CopyTo([], 0);
            missing.SetEquals([]).ShouldBeTrue();
            missing.IsSubsetOf([1]).ShouldBeTrue();
            missing.Overlaps([1]).ShouldBeFalse();
            Should.Throw<ArgumentOutOfRangeException>(() => missing.CopyTo([], 1));

            foreach (int item in missing)
                throw new ShouldAssertException($"Unexpected item {item}.");
        }

        set.ContainsKey("missing").ShouldBeFalse();
        set.Count.ShouldBe(2);
    }

    [TestMethod]
    public void EnumeratesWithTheEnumeratorOfAGroupWhichAChangeInvalidates()
    {
        // The classes have their own members that are called directly, and enumerate with a struct.
        foreach (var type in new[] { typeof(GroupedSet<string, int>.CachingGroup), typeof(GroupedSet<string, int>.ReadOnlyCachingGroup) })
        {
            var getEnumerator = type.GetMethod("GetEnumerator", BindingFlags.Public | BindingFlags.Instance).ShouldNotBeNull();
            getEnumerator.ReturnType.ShouldBe(typeof(GroupedSet<string, int>.Group.Enumerator));
            getEnumerator.ReturnType.IsValueType.ShouldBeTrue();

            // Nothing of their own can be overridden, so a call on the class is not a virtual call. What they override is what every object has.
            foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            {
                if (method.IsVirtual && !method.IsFinal)
                    method.GetBaseDefinition().DeclaringType.ShouldBe(typeof(object), $"{type.Name}.{method.Name}");
            }
        }

        var set = Create();
        var caching = set["a"].AsCaching();

        using var started = caching.GetEnumerator();
        using var notStarted = caching.AsReadOnly().GetEnumerator();
        using var ofMissing = set["missing"].AsCaching().GetEnumerator();
        IEnumerator<int> boxed = ((IEnumerable<int>)caching).GetEnumerator();
        started.MoveNext().ShouldBeTrue();
        started.Current.ShouldBe(1);
        boxed.MoveNext().ShouldBeTrue();

        // What changes nothing leaves an enumerator as it is.
        caching.Add(2).ShouldBeFalse();
        caching.Remove(3).ShouldBeFalse();
        set["missing"].AsCaching().Clear();
        started.MoveNext().ShouldBeTrue();
        started.Current.ShouldBe(2);

        // A change to another group.
        set.Add("b", 9);

        Should.Throw<InvalidOperationException>(() => started.MoveNext());
        Should.Throw<InvalidOperationException>(() => notStarted.MoveNext());
        Should.Throw<InvalidOperationException>(() => ofMissing.MoveNext());
        Should.Throw<InvalidOperationException>(() => boxed.MoveNext());

        // The view itself is not invalidated, only what was enumerating.
        caching.ShouldBe([1, 2, 4]);

        // A change through the caching group itself.
        using var again = caching.GetEnumerator();
        again.MoveNext().ShouldBeTrue();
        caching.Add(7).ShouldBeTrue();
        Should.Throw<InvalidOperationException>(() => again.MoveNext());
    }

    #endregion

    #region Equality

    [TestMethod]
    public void EqualityIsByTypeSetAndKey()
    {
        var set = new GroupedSet<string, int>(StringComparer.OrdinalIgnoreCase, null).With("a", 1).With("b", 2);
        var other = new GroupedSet<string, int>(StringComparer.OrdinalIgnoreCase, null).With("a", 1);

        var a = set["a"].AsCaching();
        var sameKey = set["A"].AsCaching();
        var fromInterface = (GroupedSet<string, int>.CachingGroup)((ISetDictionary<string, int>)set)["a"];

        (a == sameKey).ShouldBeTrue();
        (a != sameKey).ShouldBeFalse();
        a.Equals(sameKey).ShouldBeTrue();
        a.Equals((object)sameKey).ShouldBeTrue();
        a.Equals(fromInterface).ShouldBeTrue();
        a.GetHashCode().ShouldBe(sameKey.GetHashCode());
        a.GetHashCode().ShouldBe(fromInterface.GetHashCode());

        (a == set["b"].AsCaching()).ShouldBeFalse();
        (a != set["b"].AsCaching()).ShouldBeTrue();
        (a == other["a"].AsCaching()).ShouldBeFalse();
        a.Equals(null).ShouldBeFalse();
        a.Equals("a").ShouldBeFalse();
        a.Equals((object)set["a"]).ShouldBeFalse();
        (a == null).ShouldBeFalse();
        (a != null).ShouldBeTrue();
        ((GroupedSet<string, int>.CachingGroup?)null == null).ShouldBeTrue();

        // A read-only caching group is equal to the read-only caching groups of the same set and key, and not to the caching group that can change it.
        var readOnly = a.AsReadOnly();
        var readOnlyFromWrapper = set.AsReadOnly()["A"].AsCaching();

        (readOnly == readOnlyFromWrapper).ShouldBeTrue();
        readOnly.Equals(readOnlyFromWrapper).ShouldBeTrue();
        readOnly.GetHashCode().ShouldBe(readOnlyFromWrapper.GetHashCode());
        (readOnly == a).ShouldBeFalse();
        (a == readOnly).ShouldBeFalse();
        readOnly.Equals(a).ShouldBeFalse();
        a.Equals(readOnly).ShouldBeFalse();
        (readOnly != set.AsReadOnly()["b"].AsCaching()).ShouldBeTrue();

        // Two views of a key that is not in the set are equal too, and stay so whether the group is added or not.
        var missing = set["missing"].AsCaching();
        (missing == set["MISSING"].AsCaching()).ShouldBeTrue();
        set.Add("Missing", 9);
        (missing == set["MISSING"].AsCaching()).ShouldBeTrue();
        set.RemoveGroup("missing");
        (missing == set["missing"].AsCaching()).ShouldBeTrue();

        // Equal caching groups work as one key.
        var counts = new Dictionary<GroupedSet<string, int>.ReadOnlyCachingGroup, int> { [a] = 1, [readOnly] = 2 };
        counts[sameKey].ShouldBe(1);
        counts[readOnlyFromWrapper].ShouldBe(2);
        counts.ContainsKey(set["b"].AsCaching()).ShouldBeFalse();
    }

    #endregion

    #region Staying right as the set changes

    // Each of these changes which groups the set has or where their entries are, after which what a caching group remembers no longer holds.
    private static readonly (string Name, Action<GroupedSet<string, int>> Change)[] s_changes = [
        ("nothing", s => { }),
        ("an item is added to the group", s => s.Add("a", 50)),
        ("items are removed from the group", s => {
            s.RemoveItem(1);
            s.RemoveItem(4);
        }),
        ("a group is added", s => s.Add("zzz", 1000)),
        ("another group is removed", s => s.RemoveGroup("b")),
        ("the group is removed", s => s.RemoveGroup("a")),
        ("the group is removed with its last item", s => {
            s.RemoveItem(1);
            s.RemoveItem(2);
            s.RemoveItem(4);
        }),
        ("the group is removed and another one takes its entry", s => {
            s.RemoveGroup("a");
            s.Add("first", 500);
        }),
        ("the group is removed and added again after another one took its entry", s => {
            s.RemoveGroup("a");
            s.Add("first", 500);
            s.AddAll("a", 1, 2, 4);
        }),
        ("the entries are moved", s => {
            s.RemoveGroup("b");
            s.Add("b", 501);
            s.TrimExcess();
        }),
        ("the groups swap their entries", s => {
            s.RemoveGroup("a");
            s.RemoveGroup("b");
            s.Add("pad", 600);
            s.Add("b", 3);
            s.AddAll("a", 1, 2, 4);
            s.RemoveGroup("pad");
        }),
        ("the set is cleared", s => s.Clear()),
        ("the set is cleared and filled the other way round", s => {
            s.Clear();
            s.Add("b", 3);
            s.AddAll("a", 1, 2, 4);
        }),
        ("the set is cleared and filled with other groups", s => {
            s.Clear();
            s.Add("x", 1);
            s.Add("y", 2);
            s.Add("z", 3);
        }),
        ("the capacity grows", s => s.EnsureCapacity(100, 1000)),
        ("the capacity is trimmed", s => s.TrimExcess()),
        ("the capacity is trimmed after removals", s => {
            s.RemoveGroup("b");
            s.TrimExcess();
        }),
        ("the group takes another key", s => s.MoveGroup("a", "moved")),
        ("another group takes its key", s => {
            s.RemoveGroup("a");
            s.MoveGroup("b", "a");
        }),
        ("the group is moved into another one", s => s.MoveGroup("a", "b")),
        ("another group is moved into it", s => s.MoveGroup("b", "a")),
        ("the groups go round", s => {
            s.MoveGroup("b", "x");
            s.MoveGroup("a", "b");
            s.MoveGroup("x", "a");
        }),
        ("its items are moved away one by one", s => {
            s.AddOrMove("b", 1);
            s.AddOrMove("c", 2);
            s.AddOrMove("b", 4);
        }),
    ];

    [TestMethod]
    public void CachingGroupThatWasUsedEarlierReadsAsOneThatIsTakenNow()
    {
        string[] keys = ["a", "b", "missing", "moved", "first", "x"];
        string[] kinds = ["CachingGroup", "ReadOnlyCachingGroup", "CachingGroup of the interface", "ReadOnlyCachingGroup of the interface"];

        foreach (var (name, change) in s_changes)
        {
            foreach (string key in keys)
            {
                foreach (string kind in kinds)
                {
                    // Each member that goes to the group is the first one to be called after the change, in a run of its own: the first call is the one
                    // that finds out that what the caching group remembers no longer holds.
                    for (int first = 0; first < 6; first++)
                    {
                        string description = $"{name}: {kind} of {key}, member {first}";
                        var set = Create();

                        GroupedSet<string, int>.ReadOnlyCachingGroup group = kind switch {
                            "CachingGroup" => set[key].AsCaching(),
                            "ReadOnlyCachingGroup" => set.AsReadOnly()[key].AsCaching(),
                            "CachingGroup of the interface" => (GroupedSet<string, int>.CachingGroup)((ISetDictionary<string, int>)set)[key],
                            _ => (GroupedSet<string, int>.ReadOnlyCachingGroup)((IReadOnlySetDictionary<string, int>)set.AsReadOnly())[key],
                        };

                        // It is used before the change, so that it has found its group, or found that there is none.
                        _ = group.Count;
                        change(set);

                        int[] expected = set[key].ToArray();

                        switch (first)
                        {
                            case 0:
                                group.Count.ShouldBe(expected.Length, description);
                                break;
                            case 1:
                                group.ToArray().ShouldBe(expected, description);
                                break;
                            case 2:
                                int[] copy = new int[expected.Length];
                                group.CopyTo(copy);
                                copy.ShouldBe(expected, description);
                                break;
                            case 3:
                                group.SetEquals(expected).ShouldBeTrue(description);
                                break;
                            case 4:
                                var items = new List<int>();

                                foreach (int item in group)
                                    items.Add(item);

                                items.ToArray().ShouldBe(expected, description);
                                break;
                            default:
                                group.Contains(1).ShouldBe(expected.Contains(1), description);
                                break;
                        }

                        // And every member after it.
                        group.Count.ShouldBe(expected.Length, description);
                        group.ToArray().ShouldBe(expected, description);
                        group.Contains(1).ShouldBe(expected.Contains(1), description);
                        group.Contains(3).ShouldBe(expected.Contains(3), description);
                        group.SetEquals(expected).ShouldBeTrue(description);
                        group.IsSupersetOf(expected).ShouldBeTrue(description);
                        group.Key.ShouldBe(key, description);
                        (group == set[key].AsCaching() || group == set.AsReadOnly()[key].AsCaching()).ShouldBeTrue(description);

                        int[] all = new int[expected.Length + 1];
                        group.CopyTo(all, 1);
                        all.Skip(1).ShouldBe(expected, description);
                    }
                }
            }
        }
    }

    [TestMethod]
    public void CachingGroupThatWasUsedEarlierChangesItsGroupAsOneThatIsTakenNow()
    {
        // Every member that changes a group, through a caching group that found its group before the set changed under it.
        var writes = new (string Name, Action<GroupedSet<string, int>.CachingGroup> Write)[] {
            ("Add", g => g.Add(70)),
            ("Add of an item of the group", g => g.Add(1)),
            ("Remove", g => g.Remove(1)),
            ("Clear", g => g.Clear()),
            ("UnionWith", g => g.UnionWith([70, 71])),
            ("ExceptWith", g => g.ExceptWith([1, 2])),
            ("IntersectWith", g => g.IntersectWith([1, 70])),
            ("SymmetricExceptWith", g => g.SymmetricExceptWith([1, 70])),
        };

        foreach (var (changeName, change) in s_changes)
        {
            foreach (var (writeName, write) in writes)
            {
                foreach (string key in new[] { "a", "b", "missing", "moved" })
                {
                    string description = $"{changeName}, then {writeName} through the caching group of {key}";

                    var set = Create();
                    var held = set[key].AsCaching();
                    _ = held.Count;
                    change(set);

                    // The same on a set that is changed in the same way, through a view that is taken after the change.
                    var expected = Create();
                    change(expected);
                    Exception? expectedFailure = Record.Exception(() => write(expected[key].AsCaching()));
                    Exception? failure = Record.Exception(() => write(held));

                    failure?.GetType().ShouldBe(expectedFailure?.GetType(), description);
                    (failure is null).ShouldBe(expectedFailure is null, description);

                    set.Count.ShouldBe(expected.Count, description);
                    set.ItemCount.ShouldBe(expected.ItemCount, description);

                    foreach (var group in expected)
                        set[group.Key].ToArray().ShouldBe(group.ToArray(), description);

                    held.ToArray().ShouldBe(expected[key].ToArray(), description);
                    held.Count.ShouldBe(expected[key].Count, description);
                    held.AsReadOnly().ToArray().ShouldBe(expected[key].ToArray(), description);

                    var model = new GroupedSetModel<string, int>();

                    foreach (var group in expected)
                        model.Add(group.Key, group.ToArray());

                    model.ShouldMatch(set);
                }
            }
        }
    }

    private static class Record
    {
        public static Exception? Exception(Action action)
        {
            try
            {
                action();
                return null;
            }
            catch (Exception ex)
            {
                return ex;
            }
        }
    }

    [TestMethod]
    public void CachingGroupOfAValueTypeKeyStaysRightWhenTheSetIsClearedAndFilledAgain()
    {
        // The entries of a set with keys and items that hold no references are not wiped when the set is cleared, so what a caching group remembers still
        // points at an entry that looks like its group.
        var set = new GroupedSet<int, int>();

        for (int i = 0; i < 40; i++)
            set.Add(i % 8, i);

        var held = Enumerable.Range(0, 8).Select(key => set[key].AsCaching()).ToArray();

        foreach (var group in held)
            group.Count.ShouldBe(5);

        set.Clear();

        foreach (var group in held)
        {
            group.Count.ShouldBe(0);
            group.ShouldBeEmpty();
            group.Contains(group.Key).ShouldBeFalse();
        }

        // Fewer groups than before, in another order, so that the entries past the ones in use still hold what they held.
        set.Add(5, 100);
        set.Add(2, 101);

        held[5].ShouldBe([100]);
        held[2].ShouldBe([101]);

        foreach (int key in new[] { 0, 1, 3, 4, 6, 7 })
        {
            held[key].Count.ShouldBe(0);
            held[key].ShouldBeEmpty();
        }

        // The last item goes, which starts the entries over too.
        set.RemoveItem(100);
        set.RemoveItem(101);

        foreach (var group in held)
            group.Count.ShouldBe(0);

        held[7].Add(200).ShouldBeTrue();
        held[7].ShouldBe([200]);
        held[0].Count.ShouldBe(0);
        set.Count.ShouldBe(1);
    }

    #endregion

    #region What a caching group remembers

    [TestMethod]
    public void GoesToItsGroupWithoutLookingTheKeyUp()
    {
        var comparer = new CountingComparer();
        var set = new GroupedSet<int, int>(comparer, null);

        for (int i = 0; i < 30; i++)
            set.Add(i % 3, i);

        var group = set[1];
        var caching = group.AsCaching();
        var readOnly = set.AsReadOnly()[1].AsCaching();
        int[] buffer = new int[20];

        // The struct looks the key up each time it is used.
        int calls = comparer.HashCalls;
        _ = group.Count;
        _ = group.Count;
        group.CopyTo(buffer);
        comparer.HashCalls.ShouldBe(calls + 3);

        // A caching group that came from a struct looks it up the first time, and then no more.
        calls = comparer.HashCalls;
        caching.Count.ShouldBe(10);
        readOnly.Count.ShouldBe(10);
        comparer.HashCalls.ShouldBe(calls + 2);

        calls = comparer.HashCalls;

        for (int round = 0; round < 3; round++)
        {
            caching.Count.ShouldBe(10 + round);
            readOnly.Count.ShouldBe(10 + round);
            caching.CopyTo(buffer);
            readOnly.CopyTo(buffer, 1);
            caching.Sum().ShouldBe(readOnly.Sum());
            caching.Contains(4).ShouldBeTrue();
            readOnly.Contains(5).ShouldBeFalse();

            foreach (int item in caching)
                item.ShouldBeGreaterThan(0);

            // Changes to the group through it, and to it and to other groups through the set.
            caching.Add(100 + round).ShouldBeTrue();
            caching.Add(100 + round).ShouldBeFalse();
            caching.Add(200 + round).ShouldBeTrue();
            caching.Remove(200 + round).ShouldBeTrue();
            caching.Remove(2).ShouldBeFalse();
        }

        comparer.HashCalls.ShouldBe(calls);

        // Other groups come and go and the capacity grows, none of which moves the group.
        set.Add(50, 500);
        set.RemoveGroup(0);
        set.Add(51, 501);
        set.RemoveGroup(50);
        set.EnsureCapacity(64, 256);
        set.MoveGroup(2, 77);

        calls = comparer.HashCalls;
        caching.Count.ShouldBe(13);
        readOnly.Count.ShouldBe(13);
        caching.Last().ShouldBe(102);
        caching.Add(300).ShouldBeTrue();
        readOnly.Count.ShouldBe(14);
        comparer.HashCalls.ShouldBe(calls);

        // The group is moved to another entry: it is looked up once, and found without looking from then on.
        set.RemoveGroup(51);
        set.TrimExcess();
        calls = comparer.HashCalls;
        caching.Count.ShouldBe(14);
        readOnly.Count.ShouldBe(14);
        comparer.HashCalls.ShouldBe(calls + 2);

        calls = comparer.HashCalls;
        caching.Count.ShouldBe(14);
        readOnly.ToArray().Length.ShouldBe(14);
        caching.Remove(300).ShouldBeTrue();
        comparer.HashCalls.ShouldBe(calls);

        // The group is removed and added again where another group has been in between.
        set.RemoveGroup(1);
        set.Add(60, 600);
        caching.Count.ShouldBe(0);
        caching.Add(1).ShouldBeTrue();
        caching.Add(4).ShouldBeTrue();

        calls = comparer.HashCalls;
        caching.Count.ShouldBe(2);
        caching.ShouldBe([1, 4]);
        caching.Add(7).ShouldBeTrue();
        comparer.HashCalls.ShouldBe(calls);

        // The read-only one still remembers the entry that another group has now, and finds its group with one lookup.
        calls = comparer.HashCalls;
        readOnly.Count.ShouldBe(3);
        comparer.HashCalls.ShouldBe(calls + 1);
        readOnly.ShouldBe([1, 4, 7]);
        comparer.HashCalls.ShouldBe(calls + 1);
    }

    [TestMethod]
    public void CachingGroupFromAnInterfaceKnowsItsGroupFromTheStart()
    {
        var comparer = new CountingComparer();
        var set = new GroupedSet<int, int>(comparer, null).With(1, 10, 11).With(2, 20);
        ISetDictionary<int, int> dictionary = set;
        IReadOnlySetDictionary<int, int> readOnlyDictionary = set.AsReadOnly();

        // The indexer and TryGetValues look the key up to get the group, which is what the caching group then goes by.
        var fromIndexer = dictionary[1];
        dictionary.TryGetValues(1, out var found).ShouldBeTrue();
        var fromReadOnly = readOnlyDictionary[1];
        var fromCollections = dictionary.ValueCollections.Single(g => g.Key == 2);
        var fromReadOnlyCollections = readOnlyDictionary.ValueCollections.Single(g => g.Key == 2);

        int calls = comparer.HashCalls;
        fromIndexer.Count.ShouldBe(2);
        found!.Count.ShouldBe(2);
        fromReadOnly.Count.ShouldBe(2);
        fromCollections.Count.ShouldBe(1);
        fromReadOnlyCollections.Count.ShouldBe(1);
        fromIndexer.Add(12).ShouldBeTrue();
        found.ShouldBe([10, 11, 12]);
        fromCollections.ShouldBe([20]);
        comparer.HashCalls.ShouldBe(calls);

        // A group that is not in the set is looked up each time, since there is nowhere to go to.
        var missing = dictionary[9];
        calls = comparer.HashCalls;
        missing.Count.ShouldBe(0);
        missing.Count.ShouldBe(0);
        comparer.HashCalls.ShouldBe(calls + 2);

        // Until it is added, here through the caching group itself.
        missing.Add(90).ShouldBeTrue();
        calls = comparer.HashCalls;
        missing.Count.ShouldBe(1);
        missing.Add(91).ShouldBeTrue();
        missing.ShouldBe([90, 91]);
        comparer.HashCalls.ShouldBe(calls);
    }

    // Integers by their value, counting how often one is hashed, which a lookup of a key does once.
    private sealed class CountingComparer : IEqualityComparer<int>
    {
        public int HashCalls { get; private set; }

        public bool Equals(int x, int y) => x == y;

        public int GetHashCode(int obj)
        {
            HashCalls++;
            return obj;
        }
    }

    #endregion
}
