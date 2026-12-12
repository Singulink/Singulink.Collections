using System.Collections;
using System.Reflection;

namespace Singulink.Collections.Tests.GroupedSet;

[PrefixTestClass]
public class ReadOnlyTests
{
    private static GroupedSet<string, int> Create() => new GroupedSet<string, int>(StringComparer.OrdinalIgnoreCase, null)
        .With("a", 1)
        .With("a", 2)
        .With("b", 3)
        .With("a", 4);

    [TestMethod]
    public void AsReadOnlyGivesTheSameWrapperEveryTime()
    {
        var set = Create();
        var readOnly = set.AsReadOnly();

        readOnly.ShouldBeSameAs(set.AsReadOnly());
        readOnly.ShouldNotBeSameAs(Create().AsReadOnly());
    }

    [TestMethod]
    public void ConstructorWrapsTheSet()
    {
        var set = Create();
        var readOnly = new ReadOnlyGroupedSet<string, int>(set);

        readOnly.ShouldNotBeSameAs(set.AsReadOnly());
        GroupedSetModel<string, int>.ShouldMatchSet(readOnly, set, "new ReadOnlyGroupedSet(set)");

        // It is a wrapper and not a copy.
        set.Add("c", 5);
        readOnly.Count.ShouldBe(3);
        readOnly["c"].ShouldBe([5]);
        GroupedSetModel<string, int>.ShouldMatchSet(readOnly, set, "new ReadOnlyGroupedSet(set)");

        Should.Throw<ArgumentNullException>(() => new ReadOnlyGroupedSet<string, int>(null!));
    }

    [TestMethod]
    public void EmptyIsOneEmptyWrapper()
    {
        var empty = ReadOnlyGroupedSet<string, int>.Empty;

        empty.ShouldBeSameAs(ReadOnlyGroupedSet<string, int>.Empty);
        empty.Count.ShouldBe(0);
        empty.ItemCount.ShouldBe(0);
        empty.Groups.ShouldBeEmpty();
        empty.Keys.ShouldBeEmpty();
        empty.Items.ShouldBeEmpty();
        empty.ContainsKey("a").ShouldBeFalse();
        empty.ContainsItem(1).ShouldBeFalse();
        empty["a"].Count.ShouldBe(0);
        empty.TryGetGroup("a", out _).ShouldBeFalse();
        empty.KeyComparer.ShouldBeSameAs(EqualityComparer<string>.Default);
        empty.ItemComparer.ShouldBeSameAs(EqualityComparer<int>.Default);

        foreach (var group in empty)
            throw new ShouldAssertException($"Unexpected group {group.Key}.");
    }

    [TestMethod]
    public void TheWrapperAndWhatItGivesHaveNoMembersThatChangeTheSet()
    {
        // The wrapper has only members that read.
        string[] members = typeof(ReadOnlyGroupedSet<string, int>).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Select(m => m.Name).Distinct().OrderBy(n => n, StringComparer.Ordinal).ToArray();

        members.ShouldBe([
            "Contains", "ContainsItem", "ContainsKey", "GetEnumerator", "GetItemCount", "ToLookup", "TryGetGroup", "TryGetGroupKey",
            "get_Count", "get_Groups", "get_Item", "get_ItemComparer", "get_ItemCount", "get_Items", "get_KeyComparer", "get_Keys",
        ]);

        typeof(ReadOnlyGroupedSet<string, int>).GetFields(BindingFlags.Public | BindingFlags.Instance).ShouldBeEmpty();

        // The types of everything that it gives, directly and through its interfaces. None of them has a way back to the set, to a group that can be
        // changed or to the collection of those, or a member that changes anything.
        var publicTypes = new[] {
            typeof(GroupedSet<string, int>.ReadOnlyGroup), typeof(GroupedSet<string, int>.ReadOnlyCachingGroup),
            typeof(GroupedSet<string, int>.ReadOnlyGroupCollection), typeof(GroupedSet<string, int>.KeyCollection),
            typeof(GroupedSet<string, int>.ItemCollection), typeof(GroupedSet<string, int>.Group.Enumerator),
            typeof(GroupedSet<string, int>.ReadOnlyGroupCollection.Enumerator), typeof(GroupedSet<string, int>.KeyCollection.Enumerator),
            typeof(GroupedSet<string, int>.ItemCollection.Enumerator),
        };

        var writable = new[] {
            typeof(GroupedSet<string, int>), typeof(GroupedSet<string, int>.Group), typeof(GroupedSet<string, int>.CachingGroup),
            typeof(GroupedSet<string, int>.GroupCollection), typeof(GroupedSet<string, int>.GroupCollection.Enumerator),
        };

        string[] changing = ["Add", "Remove", "Clear", "TryAdd", "AddOrMove", "UnionWith", "ExceptWith", "IntersectWith", "SymmetricExceptWith"];

        foreach (var type in publicTypes.Append(typeof(ReadOnlyGroupedSet<string, int>)))
        {
            type.GetFields(BindingFlags.Public | BindingFlags.Instance).ShouldBeEmpty(type.Name);

            foreach (var member in type.GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
            {
                var returned = member switch {
                    PropertyInfo property => property.PropertyType,
                    MethodInfo method => method.ReturnType,
                    _ => typeof(void),
                };

                writable.ShouldNotContain(returned, $"{type.Name}.{member.Name}");
                changing.ShouldNotContain(member.Name, $"{type.Name}.{member.Name}");

                if (member is MethodInfo withParameters)
                {
                    foreach (var parameter in withParameters.GetParameters())
                        writable.ShouldNotContain(parameter.ParameterType.IsByRef ? parameter.ParameterType.GetElementType() : parameter.ParameterType);
                }
            }
        }

        // A read-only caching group is not the class that can change its group, and that class is the only one that derives from it.
        typeof(GroupedSet<string, int>.ReadOnlyCachingGroup).IsSealed.ShouldBeFalse();
        typeof(GroupedSet<string, int>.ReadOnlyCachingGroup).GetConstructors(BindingFlags.Public | BindingFlags.Instance).ShouldBeEmpty();
        typeof(GroupedSet<string, int>.CachingGroup).IsSealed.ShouldBeTrue();
        typeof(GroupedSet<string, int>.CachingGroup).BaseType.ShouldBe(typeof(GroupedSet<string, int>.ReadOnlyCachingGroup));
    }

    [TestMethod]
    public void NothingThatTheWrapperGivesCanBeCastToSomethingThatChangesTheSet()
    {
        var set = Create();
        var readOnly = set.AsReadOnly();
        IReadOnlySetDictionary<string, int> setDictionary = readOnly;
        IReadOnlyCollectionDictionary<string, int> collectionDictionary = readOnly;

        // The wrapper itself.
        object wrapper = readOnly;
        (wrapper is ISetDictionary<string, int>).ShouldBeFalse();
        (wrapper is ICollectionDictionary<string, int>).ShouldBeFalse();
        (wrapper is ICollectionDictionary<string, int, IKeyedSet<string, int>>).ShouldBeFalse();
        (wrapper is ICollectionDictionary<string, int, IKeyedCollection<string, int>>).ShouldBeFalse();
        (wrapper is IReadOnlyCollectionDictionary<string, int, IKeyedSet<string, int>>).ShouldBeFalse();
        (wrapper is IReadOnlyCollectionDictionary<string, int, IKeyedCollection<string, int>>).ShouldBeFalse();

        foreach (var type in readOnly.GetType().GetInterfaces())
            type.GetMethods().Select(m => m.Name).ShouldNotContain(n => n == "Add" || n == "Remove" || n == "Clear", type.Name);

        // Every group that can be got from it: a struct from the wrapper itself, and a caching group from the struct, from each interface, from the
        // adapters over the interfaces and from the lookups.
        var groups = new List<object> {
            readOnly["a"],
            readOnly["missing"],
            readOnly.Groups.First(),
            readOnly.Enumerate()[0],
            readOnly["a"].AsCaching(),
            readOnly["missing"].AsCaching(),
            setDictionary["a"],
            setDictionary["missing"],
            collectionDictionary["a"],
            collectionDictionary["missing"],
            setDictionary.AsReadOnlyCollectionDictionary()["a"],
            readOnly.AsReadOnlyCollectionDictionary()["a"],
            readOnly.AsLookup()["a"],
            set.AsLookup()["a"],
            setDictionary.AsLookup()["a"],
            collectionDictionary.AsLookup()["a"],
            set.AsCollectionDictionary().AsReadOnly()["missing"].ShouldBeOfType<GroupedSet<string, int>.CachingGroup>().AsReadOnly(),
        };

        readOnly.TryGetGroup("a", out var foundGroup).ShouldBeTrue();
        setDictionary.TryGetValues("a", out var foundSet).ShouldBeTrue();
        collectionDictionary.TryGetValues("a", out var foundCollection).ShouldBeTrue();
        groups.AddRange([foundGroup, foundSet!, foundCollection!, set["a"].AsCaching().AsReadOnly()]);

        groups.AddRange(setDictionary.ValueCollections);
        groups.AddRange(collectionDictionary.ValueCollections);
        groups.AddRange(setDictionary.AsReadOnlyCollectionDictionary().ValueCollections);
        groups.AddRange(readOnly.AsLookup());
        groups.AddRange(set.AsLookup());
        groups.AddRange(setDictionary.AsLookup());
        groups.AddRange(readOnly.Groups.Cast<object>());

        foreach (object group in groups)
        {
            // The exact types, so that neither is the class that can change its group or the struct that can.
            bool isStruct = group.GetType() == typeof(GroupedSet<string, int>.ReadOnlyGroup);
            (isStruct || group.GetType() == typeof(GroupedSet<string, int>.ReadOnlyCachingGroup)).ShouldBeTrue(group.GetType().Name);

            (group is IKeyedSet<string, int>).ShouldBeFalse();
            (group is IKeyedCollection<string, int>).ShouldBeFalse();
            (group is GroupedSet<string, int>.CachingGroup).ShouldBeFalse();
            (group is GroupedSet<string, int>.Group).ShouldBeFalse();
            (group is IReadOnlyKeyedSet<string, int>).ShouldBeTrue();

            // The interfaces that have members that change a collection are implemented read-only.
            var asSet = (ISet<int>)group;
            var collection = (ICollection<int>)group;
            asSet.IsReadOnly.ShouldBeTrue();
            collection.IsReadOnly.ShouldBeTrue();
            Should.Throw<NotSupportedException>(() => asSet.Add(9));
            Should.Throw<NotSupportedException>(() => asSet.UnionWith([9]));
            Should.Throw<NotSupportedException>(() => asSet.ExceptWith([1]));
            Should.Throw<NotSupportedException>(() => asSet.IntersectWith([1]));
            Should.Throw<NotSupportedException>(() => asSet.SymmetricExceptWith([1, 9]));
            Should.Throw<NotSupportedException>(() => collection.Add(9));
            Should.Throw<NotSupportedException>(() => collection.Remove(1));
            Should.Throw<NotSupportedException>(() => collection.Clear());
        }

        // The collections that it gives.
        ICollection<GroupedSet<string, int>.ReadOnlyGroup> groupCollection = readOnly.Groups;
        groupCollection.IsReadOnly.ShouldBeTrue();
        Should.Throw<NotSupportedException>(() => groupCollection.Add(readOnly["a"]));
        Should.Throw<NotSupportedException>(() => groupCollection.Remove(readOnly["a"]));
        Should.Throw<NotSupportedException>(() => groupCollection.Clear());
        ((object)readOnly.Groups is IEnumerable<GroupedSet<string, int>.Group>).ShouldBeFalse();

        foreach (object valueCollections in new object[] { setDictionary.ValueCollections, collectionDictionary.ValueCollections })
        {
            (valueCollections is IEnumerable<IKeyedSet<string, int>>).ShouldBeFalse();
            (valueCollections is IEnumerable<IKeyedCollection<string, int>>).ShouldBeFalse();
            (valueCollections is IEnumerable<GroupedSet<string, int>.CachingGroup>).ShouldBeFalse();
        }

        ICollection<string> keys = readOnly.Keys;
        keys.IsReadOnly.ShouldBeTrue();
        Should.Throw<NotSupportedException>(() => keys.Add("x"));
        Should.Throw<NotSupportedException>(() => keys.Remove("a"));
        Should.Throw<NotSupportedException>(() => keys.Clear());

        ISet<int> items = readOnly.Items;
        items.IsReadOnly.ShouldBeTrue();
        Should.Throw<NotSupportedException>(() => items.Add(9));
        Should.Throw<NotSupportedException>(() => items.Remove(1));
        Should.Throw<NotSupportedException>(() => items.Clear());
        Should.Throw<NotSupportedException>(() => items.UnionWith([9]));
        Should.Throw<NotSupportedException>(() => items.ExceptWith([1]));
        Should.Throw<NotSupportedException>(() => items.IntersectWith([1]));
        Should.Throw<NotSupportedException>(() => items.SymmetricExceptWith([1]));
        Should.Throw<NotSupportedException>(() => ((ICollection<int>)items).Add(9));

        setDictionary.Keys.ShouldBeSameAs(set.Keys);
        setDictionary.Values.ShouldBeSameAs(set.Items);

        var model = new GroupedSetModel<string, int>(StringComparer.OrdinalIgnoreCase);
        model.Add("a", 1, 2);
        model.Add("b", 3);
        model.Add("a", 4);
        model.ShouldMatch(set);
    }

    [TestMethod]
    public void TheSetAndTheWrapperAreNotSequences()
    {
        // Neither implements a collection interface: what takes a sequence is given Groups, Keys or Items, which do. Both can be enumerated with foreach,
        // which gives their groups.
        foreach (var type in new[] { typeof(GroupedSet<string, int>), typeof(ReadOnlyGroupedSet<string, int>) })
        {
            foreach (var implemented in type.GetInterfaces())
            {
                (implemented == typeof(System.Collections.IEnumerable)).ShouldBeFalse(type.Name);

                if (implemented.IsGenericType)
                {
                    var definition = implemented.GetGenericTypeDefinition();
                    (definition == typeof(IEnumerable<>) || definition == typeof(IReadOnlyCollection<>) || definition == typeof(ICollection<>)).ShouldBeFalse(type.Name);
                }
            }
        }

        var set = Create();
        var readOnly = set.AsReadOnly();
        var keys = new List<string>();
        var readOnlyKeys = new List<string>();

        foreach (var group in set)
            keys.Add(group.Key);

        foreach (var group in readOnly)
            readOnlyKeys.Add(group.Key);

        keys.ShouldBe(set.Keys);
        readOnlyKeys.ShouldBe(set.Keys);
    }

    [TestMethod]
    public void EveryCollectionTypeHasTheChangeableInterfaceOfItsReadOnlyOne()
    {
        // A type that has a read-only collection interface has the one with the members that change a collection too, which is the one that LINQ looks
        // for, and implements it read-only if it cannot be changed.
        var types = new[] {
            typeof(GroupedSet<string, int>.Group), typeof(GroupedSet<string, int>.ReadOnlyGroup), typeof(GroupedSet<string, int>.CachingGroup),
            typeof(GroupedSet<string, int>.ReadOnlyCachingGroup), typeof(GroupedSet<string, int>.GroupCollection),
            typeof(GroupedSet<string, int>.ReadOnlyGroupCollection), typeof(GroupedSet<string, int>.KeyCollection),
            typeof(GroupedSet<string, int>.ItemCollection),
        };

        foreach (var type in types)
        {
            var interfaces = type.GetInterfaces().Where(i => i.IsGenericType).Select(i => i.GetGenericTypeDefinition()).ToArray();

            interfaces.ShouldContain(typeof(IReadOnlyCollection<>), type.Name);
            interfaces.ShouldContain(typeof(ICollection<>), type.Name);

            // By name: one of the projects that build these tests has two types of this name to choose from.
            if (interfaces.Any(i => i.Name == "IReadOnlySet`1"))
                interfaces.ShouldContain(typeof(ISet<>), type.Name);
        }

        typeof(GroupedSet<string, int>.Group).GetInterfaces().ShouldContain(typeof(ISet<int>));
        typeof(GroupedSet<string, int>.ReadOnlyGroup).GetInterfaces().ShouldContain(typeof(ISet<int>));
        typeof(GroupedSet<string, int>.CachingGroup).GetInterfaces().ShouldContain(typeof(ISet<int>));
        typeof(GroupedSet<string, int>.ReadOnlyCachingGroup).GetInterfaces().ShouldContain(typeof(ISet<int>));
        typeof(GroupedSet<string, int>.ItemCollection).GetInterfaces().ShouldContain(typeof(ISet<int>));
    }

#if NET

    [TestMethod]
    public void CollectionsGiveTheirCountWithoutBeingEnumerated()
    {
        var set = Create();
        var readOnly = set.AsReadOnly();

        Count(set.Groups).ShouldBe(2);
        Count(set.Keys).ShouldBe(2);
        Count(set.Items).ShouldBe(4);
        Count(set["a"]).ShouldBe(3);
        Count(readOnly.Groups).ShouldBe(2);
        Count(readOnly.Keys).ShouldBe(2);
        Count(readOnly.Items).ShouldBe(4);
        Count(readOnly["a"]).ShouldBe(3);

        // And they copy themselves, which is how they are made into arrays and lists.
        readOnly.Groups.ToArray().Select(g => g.Key).ShouldBe(set.Keys);
        readOnly.Groups.ToList().Count.ShouldBe(2);
        readOnly["a"].ToArray().ShouldBe([1, 2, 4]);
        readOnly["a"].ToList().ShouldBe([1, 2, 4]);

        static int Count<T>(IEnumerable<T> source)
        {
            source.TryGetNonEnumeratedCount(out int count).ShouldBeTrue();
            return count;
        }
    }

#endif

    [TestMethod]
    public void EveryMemberAgreesWithTheSetThroughChanges()
    {
        var set = Create();
        var readOnly = set.AsReadOnly();

        // The same wrapper is compared with the set after each change, which is also what shows that it reflects the changes.
        var changes = new Action[] {
            () => { },
            () => set.AddAll("c", 5, 6, 7),
            () => set.RemoveItem(2),
            () => set.AddOrMove("b", 1),
            () => set.RemoveGroup("a"),
            () => set.TryAddRange("new", [8, 9]),
            () => set.MoveGroup("new", "moved"),
            () => set.TrimExcess(),
            () => {
                for (int i = 100; i < 400; i++)
                    set.Add("k" + (i % 23), i);
            },
            () => {
                for (int i = 100; i < 400; i += 3)
                    set.RemoveItem(i);

                set.RemoveGroup("k5");
            },
            () => set.EnsureCapacity(500, 1000),
            set.Clear,
            () => set.Add("z", 1),
        };

        foreach (var change in changes)
        {
            change();
            GroupedSetModel<string, int>.ShouldMatchSet(readOnly, set, "AsReadOnly()");
        }
    }

    [TestMethod]
    public void FlatMembers()
    {
        var set = Create();
        var readOnly = set.AsReadOnly();

        readOnly.Count.ShouldBe(2);
        readOnly.ItemCount.ShouldBe(4);
        readOnly.KeyComparer.ShouldBeSameAs(StringComparer.OrdinalIgnoreCase);
        readOnly.ItemComparer.ShouldBeSameAs(EqualityComparer<int>.Default);
        readOnly.Keys.ShouldBeSameAs(set.Keys);
        readOnly.Items.ShouldBeSameAs(set.Items);
        readOnly.Groups.ShouldBeSameAs(readOnly.Groups);
        readOnly.Groups.Count.ShouldBe(2);
        readOnly.Keys.OrderBy(k => k).ShouldBe(["a", "b"]);
        readOnly.Items.OrderBy(i => i).ShouldBe([1, 2, 3, 4]);
        readOnly.Groups.Select(g => g.Key).OrderBy(k => k).ShouldBe(["a", "b"]);

        readOnly.ContainsKey("A").ShouldBeTrue();
        readOnly.ContainsKey("c").ShouldBeFalse();
        readOnly.ContainsItem(3).ShouldBeTrue();
        readOnly.ContainsItem(9).ShouldBeFalse();
        readOnly.Contains("A", 2).ShouldBeTrue();
        readOnly.Contains("b", 2).ShouldBeFalse();
        readOnly.Contains("c", 2).ShouldBeFalse();
        readOnly.GetItemCount("A").ShouldBe(3);
        readOnly.GetItemCount("b").ShouldBe(1);
        readOnly.GetItemCount("c").ShouldBe(0);

        readOnly.TryGetGroupKey(4, out string? key).ShouldBeTrue();
        key.ShouldBe("a");
        readOnly.TryGetGroupKey(9, out key).ShouldBeFalse();
        key.ShouldBeNull();

        Should.Throw<ArgumentNullException>(() => readOnly.ContainsKey(null!));
        Should.Throw<ArgumentNullException>(() => readOnly.GetItemCount(null!));
        Should.Throw<ArgumentNullException>(() => _ = readOnly[null!]);
        Should.Throw<ArgumentNullException>(() => readOnly.TryGetGroup(null!, out _));
        Should.Throw<ArgumentNullException>(() => readOnly.Contains(null!, 1));
    }

    [TestMethod]
    public void GroupOfAKey()
    {
        string stored = new('a', 2);
        var set = new GroupedSet<string, int>(StringComparer.OrdinalIgnoreCase, null).With(stored, 1, 2, 4).With("b", 3);
        var readOnly = set.AsReadOnly();

        var group = readOnly["AA"];
        group.Key.ShouldBeSameAs(stored);
        group.Count.ShouldBe(3);
        group.Contains(2).ShouldBeTrue();
        group.Contains(3).ShouldBeFalse();
        group.ShouldBe([1, 2, 4]);
        (group == readOnly["aa"]).ShouldBeTrue();

        readOnly.TryGetGroup("Aa", out var found).ShouldBeTrue();
        found.Key.ShouldBeSameAs(stored);
        found.ShouldBe([1, 2, 4]);
        (found == group).ShouldBeTrue();

        // It is a view: it has what the group has now.
        set.Add("aa", 5);
        set.RemoveItem(1);
        group.Count.ShouldBe(3);
        group.ShouldBe([2, 4, 5]);
        found.ShouldBe([2, 4, 5]);

        set.RemoveGroup("aa");
        group.Count.ShouldBe(0);
        group.ToArray().ShouldBeEmpty();
        group.Contains(2).ShouldBeFalse();
        readOnly.TryGetGroup("aa", out var gone).ShouldBeFalse();
        (gone == default).ShouldBeTrue();

        set.Add("AA", 9);
        group.ShouldBe([9]);

        // A key that is not in the set gives a group with no items and the key that was asked for, which gets the items once the group is added.
        string asked = new('m', 3);
        var missing = readOnly[asked];
        missing.Key.ShouldBeSameAs(asked);
        missing.Count.ShouldBe(0);
        missing.ToArray().ShouldBeEmpty();
        missing.Contains(1).ShouldBeFalse();

        set.AddAll("MMM", 20, 21);
        missing.ShouldBe([20, 21]);
        missing.Count.ShouldBe(2);
    }

    [TestMethod]
    public void EnumeratorsOfTheWrapperAreInvalidatedByChanges()
    {
        var set = Create();
        var readOnly = set.AsReadOnly();

        using var groups = readOnly.Groups.GetEnumerator();
        using var own = readOnly.GetEnumerator();
        using var items = readOnly["a"].GetEnumerator();
        using var notStarted = readOnly["a"].GetEnumerator();
        groups.MoveNext().ShouldBeTrue();
        own.MoveNext().ShouldBeTrue();
        own.Current.Key.ShouldBe(set.Keys.First());
        items.MoveNext().ShouldBeTrue();

        set.Add("b", 9);

        Should.Throw<InvalidOperationException>(() => groups.MoveNext());
        Should.Throw<InvalidOperationException>(() => own.MoveNext());
        Should.Throw<InvalidOperationException>(() => items.MoveNext());
        Should.Throw<InvalidOperationException>(() => notStarted.MoveNext());

        // The views themselves are not invalidated, only what was enumerating.
        readOnly["a"].ShouldBe([1, 2, 4]);
        readOnly.Groups.Select(g => g.Key).OrderBy(k => k).ShouldBe(["a", "b"]);
    }
}
