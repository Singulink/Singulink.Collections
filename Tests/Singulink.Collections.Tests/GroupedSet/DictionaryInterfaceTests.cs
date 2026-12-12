using System.Linq.Expressions;
using System.Reflection;
using Singulink.Collections.Tests.Extensions;

namespace Singulink.Collections.Tests.GroupedSet;

/// <summary>
/// Tests of the grouped set and of its read-only wrapper as the collection dictionaries that their interfaces make them.
/// </summary>
[PrefixTestClass]
public class DictionaryInterfaceTests
{
    // a: [1, 2, 4], b: [3], with keys that differ only in case being one key.
    private static GroupedSet<string, int> Create(out GroupedSetModel<string, int> model)
    {
        var set = new GroupedSet<string, int>(StringComparer.OrdinalIgnoreCase, null);
        model = new GroupedSetModel<string, int>(StringComparer.OrdinalIgnoreCase);

        foreach (var (key, item) in new[] { ("a", 1), ("a", 2), ("b", 3), ("a", 4) })
        {
            set.Add(key, item);
            model.Add(key, item);
        }

        return set;
    }

    [TestMethod]
    public void ImplementsTheSetAndTheCollectionDictionaryInterfaces()
    {
        typeof(GroupedSet<string, int>).GetInterfaces().ShouldBe(
            [
                typeof(ISetDictionary<string, int>),
                typeof(ICollectionDictionary<string, int>),
                typeof(ICollectionDictionary<string, int, IKeyedSet<string, int>>),
                typeof(ICollectionDictionary<string, int, IKeyedCollection<string, int>>),
                typeof(IReadOnlySetDictionary<string, int>),
                typeof(IReadOnlyCollectionDictionary<string, int>),
                typeof(IReadOnlyCollectionDictionary<string, int, IKeyedSet<string, int>>),
                typeof(IReadOnlyCollectionDictionary<string, int, IKeyedCollection<string, int>>),
                typeof(IReadOnlyCollectionDictionary<string, int, IReadOnlyKeyedSet<string, int>>),
                typeof(IReadOnlyCollectionDictionary<string, int, IReadOnlyKeyedCollection<string, int>>),
                typeof(IReadOnlyCollectionDictionaryBase<string, int>),
            ],
            ignoreOrder: true);

        typeof(ReadOnlyGroupedSet<string, int>).GetInterfaces().ShouldBe(
            [
                typeof(IReadOnlySetDictionary<string, int>),
                typeof(IReadOnlyCollectionDictionary<string, int>),
                typeof(IReadOnlyCollectionDictionary<string, int, IReadOnlyKeyedSet<string, int>>),
                typeof(IReadOnlyCollectionDictionary<string, int, IReadOnlyKeyedCollection<string, int>>),
                typeof(IReadOnlyCollectionDictionaryBase<string, int>),
            ],
            ignoreOrder: true);

        // The members that the interfaces name differently are not members of the types themselves, which keep their own names.
        string[] interfaceNames = ["Values", "ValueCount", "ContainsValue", "GetValueCount", "TryGetValues", "ValueCollections"];

        foreach (var type in new[] { typeof(GroupedSet<string, int>), typeof(ReadOnlyGroupedSet<string, int>) })
        {
            var names = type.GetMembers(BindingFlags.Public | BindingFlags.Instance).Select(m => m.Name).ToArray();

            foreach (string name in interfaceNames)
                names.ShouldNotContain(name, type.Name);

            foreach (string name in new[] { "Items", "ItemCount", "ContainsItem", "GetItemCount", "TryGetGroup", "Groups", "Keys", "Count" })
                names.ShouldContain(name, type.Name);
        }

        typeof(GroupedSet<string, int>).GetMethod("Add")!.ReturnType.ShouldBe(typeof(bool));
        typeof(GroupedSet<string, int>).GetMethods().Count(m => m.Name == "Clear").ShouldBe(1);
        typeof(GroupedSet<string, int>).GetMethod("RemoveGroup").ShouldNotBeNull();
    }

    [TestMethod]
    public void RunsTheScenariosOfTheCollectionDictionaries()
    {
        // The same sequences that the hash set dictionary and the list dictionary are put through.
        CollectionDictionaryScenarios.AddAtTheRootOfASetDictionary(new GroupedSet<string, int>());
        CollectionDictionaryScenarios.AddAndRemoveAtTheRoot<IKeyedSet<string, int>>(new GroupedSet<string, int>(), isSet: true);
        CollectionDictionaryScenarios.AddAndRemoveAtTheRoot<IKeyedCollection<string, int>>(new GroupedSet<string, int>(), isSet: true);

        // And through the adapter that makes a collection dictionary of a set dictionary.
        var set = new GroupedSet<string, int>();
        CollectionDictionaryScenarios.AddAndRemoveAtTheRoot(set.AsCollectionDictionary(), isSet: true);
        set.Count.ShouldBe(0);
    }

    [TestMethod]
    public void AddThroughTheInterfacesFollowsTheRuleOfTheSet()
    {
        var set = Create(out var model);
        ISetDictionary<string, int> setDictionary = set;
        ICollectionDictionary<string, int> collectionDictionary = set;
        ICollectionDictionary<string, int, IKeyedSet<string, int>> setCollectionDictionary = set;
        ICollectionDictionary<string, int, IKeyedCollection<string, int>> keyedCollectionDictionary = set;

        // True for an item that is added and false for one that is in that very group already.
        setDictionary.Add("a", 10).ShouldBeTrue();
        setDictionary.Add("A", 10).ShouldBeFalse();
        setDictionary.Add("a", 1).ShouldBeFalse();
        setDictionary.Add("new", 20).ShouldBeTrue();
        model.Add("a", 10);
        model.Add("new", 20);
        model.ShouldMatch(set);

        // An item that is in a different group is an error through every member that adds, and changes nothing.
        using (var groups = set.GetEnumerator())
        {
            groups.MoveNext().ShouldBeTrue();

            AddFailures.ShouldThrowItemInOtherGroup(() => setDictionary.Add("b", 1));
            AddFailures.ShouldThrowItemInOtherGroup(() => setDictionary.Add("other", 1));
            AddFailures.ShouldThrowItemInOtherGroup(() => collectionDictionary.Add("b", 1));
            AddFailures.ShouldThrowItemInOtherGroup(() => setCollectionDictionary.Add("b", 1));
            AddFailures.ShouldThrowItemInOtherGroup(() => keyedCollectionDictionary.Add("other", 1));
            AddFailures.ShouldThrowItemInOtherGroup(() => setDictionary["b"].Add(1));
            AddFailures.ShouldThrowItemInOtherGroup(() => collectionDictionary["b"].Add(1));
            AddFailures.ShouldThrowItemInOtherGroup(() => setDictionary["other"].UnionWith([1]));

            // The members that return nothing do nothing for an item that is in the group.
            collectionDictionary.Add("a", 1);
            setCollectionDictionary.Add("A", 2);
            keyedCollectionDictionary.Add("a", 4);
            collectionDictionary["a"].Add(1);

            groups.MoveNext().ShouldBeTrue();
        }

        set.ContainsKey("other").ShouldBeFalse();
        model.ShouldMatch(set);

        collectionDictionary.Add("b", 30);
        setCollectionDictionary.Add("B", 31);
        keyedCollectionDictionary.Add("newer", 32);
        collectionDictionary["b"].Add(33);
        model.Add("b", 30, 31, 33);
        model.Add("newer", 32);
        set["b"].ShouldBe([3, 30, 31, 33]);
        model.ShouldMatch(set);

        // Remove, and Clear with a key, which is RemoveGroup.
        setDictionary.Remove("A", 10).ShouldBeTrue();
        setDictionary.Remove("a", 10).ShouldBeFalse();
        collectionDictionary.Remove("b", 1).ShouldBeFalse();
        collectionDictionary.Remove("missing", 1).ShouldBeFalse();
        keyedCollectionDictionary.Remove("b", 33).ShouldBeTrue();
        model.Remove(10);
        model.Remove(33);
        model.ShouldMatch(set);

        setDictionary.Clear("NEW").ShouldBeTrue();
        setDictionary.Clear("new").ShouldBeFalse();
        collectionDictionary.Clear("newer").ShouldBeTrue();
        collectionDictionary.Clear("missing").ShouldBeFalse();
        model.RemoveGroup("new");
        model.RemoveGroup("newer");
        model.ShouldMatch(set);

        collectionDictionary.Clear();
        set.Count.ShouldBe(0);
        set.ItemCount.ShouldBe(0);

        Should.Throw<ArgumentNullException>(() => setDictionary.Add(null!, 1));
        Should.Throw<ArgumentNullException>(() => collectionDictionary.Add(null!, 1));
        Should.Throw<ArgumentNullException>(() => setDictionary.Remove(null!, 1));
    }

    [TestMethod]
    public void EveryFaceOfTheSetGivesItsGroupsAsCachingGroups()
    {
        string stored = new('a', 1);
        var set = new GroupedSet<string, int>(StringComparer.OrdinalIgnoreCase, null).With(stored, 1, 2, 4).With("b", 3);

        Check<IKeyedSet<string, int>>((ISetDictionary<string, int>)set);
        Check<IKeyedSet<string, int>>((ICollectionDictionary<string, int, IKeyedSet<string, int>>)set);
        Check<IKeyedSet<string, int>>((IReadOnlyCollectionDictionary<string, int, IKeyedSet<string, int>>)set);
        Check<IReadOnlyKeyedSet<string, int>>((IReadOnlySetDictionary<string, int>)set);
        Check<IKeyedCollection<string, int>>((ICollectionDictionary<string, int>)set);
        Check<IKeyedCollection<string, int>>((ICollectionDictionary<string, int, IKeyedCollection<string, int>>)set);
        Check<IKeyedCollection<string, int>>((IReadOnlyCollectionDictionary<string, int, IKeyedCollection<string, int>>)set);
        Check<IReadOnlyKeyedCollection<string, int>>((IReadOnlyCollectionDictionary<string, int>)set);

        // The members that the interfaces declare again give the same.
        ISetDictionary<string, int> setDictionary = set;
        ICollectionDictionary<string, int> collectionDictionary = set;

        setDictionary["A"].ShouldBeOfType<GroupedSet<string, int>.CachingGroup>().Key.ShouldBeSameAs(stored);
        collectionDictionary["A"].ShouldBeOfType<GroupedSet<string, int>.CachingGroup>().Key.ShouldBeSameAs(stored);
        setDictionary.TryGetValues("A", out var keyedSet).ShouldBeTrue();
        keyedSet.ShouldBeOfType<GroupedSet<string, int>.CachingGroup>().ShouldBe([1, 2, 4]);
        collectionDictionary.TryGetValues("A", out var keyedCollection).ShouldBeTrue();
        keyedCollection.ShouldBeOfType<GroupedSet<string, int>.CachingGroup>().ShouldBe([1, 2, 4]);
        setDictionary.TryGetValues("missing", out keyedSet).ShouldBeFalse();
        keyedSet.ShouldBeNull();
        collectionDictionary.TryGetValues("missing", out keyedCollection).ShouldBeFalse();
        keyedCollection.ShouldBeNull();

        // One collection of the groups serves every face.
        object valueCollections = setDictionary.ValueCollections;
        valueCollections.ShouldBeSameAs(collectionDictionary.ValueCollections);
        valueCollections.ShouldBeSameAs(((IReadOnlySetDictionary<string, int>)set).ValueCollections);
        valueCollections.ShouldBeSameAs(((IReadOnlyCollectionDictionary<string, int>)set).ValueCollections);
        valueCollections.ShouldBeSameAs(((ICollectionDictionary<string, int, IKeyedSet<string, int>>)set).ValueCollections);
        valueCollections.ShouldBeSameAs(((IReadOnlyCollectionDictionary<string, int, IKeyedCollection<string, int>>)set).ValueCollections);
        valueCollections.ShouldNotBeSameAs(set.Groups);

        void Check<TValueCollection>(IReadOnlyCollectionDictionary<string, int, TValueCollection> dictionary)
            where TValueCollection : class, IReadOnlyKeyedCollection<string, int>
        {
            GroupedSetModel<string, int>.ShouldMatchDictionary(dictionary, set, typeof(TValueCollection).Name);

            // A group that is in the set, with the key that the set holds, as a new caching group each time.
            var group = dictionary["A"].ShouldBeOfType<GroupedSet<string, int>.CachingGroup>();
            group.Key.ShouldBeSameAs(stored);
            group.ShouldBe([1, 2, 4]);
            dictionary["A"].ShouldNotBeSameAs(group);
            dictionary["A"].Equals(group).ShouldBeTrue();

            dictionary.TryGetValues("A", out var found).ShouldBeTrue();
            found.ShouldBeOfType<GroupedSet<string, int>.CachingGroup>().Key.ShouldBeSameAs(stored);
            found.ShouldNotBeSameAs(group);

            // A group that is not in the set: the indexer gives one with no items and the key that was asked for, and TryGetValues gives none.
            string asked = new('m', 2);
            var missing = dictionary[asked].ShouldBeOfType<GroupedSet<string, int>.CachingGroup>();
            missing.Key.ShouldBeSameAs(asked);
            missing.Count.ShouldBe(0);
            dictionary.ContainsKey(asked).ShouldBeFalse();
            dictionary.TryGetValues(asked, out found).ShouldBeFalse();
            found.ShouldBeNull();
            dictionary.Count.ShouldBe(2);

            // It gets the items once the group is added, and can add it.
            set.Add("MM", 50);
            missing.ShouldBe([50]);
            missing.Clear();
            missing.Add(51).ShouldBeTrue();
            set["mm"].Key.ShouldBeSameAs(asked);
            dictionary.GetValueCount("mm").ShouldBe(1);
            dictionary.ContainsValue(51).ShouldBeTrue();
            dictionary.Contains("MM", 51).ShouldBeTrue();
            dictionary.Contains("a", 51).ShouldBeFalse();
            set.RemoveGroup("mm").ShouldBeTrue();
            dictionary.ContainsValue(51).ShouldBeFalse();

            // The value collections are the groups in the order of the keys, as new caching groups for every enumeration, which a change invalidates.
            var first = dictionary.ValueCollections.ToList();
            var second = dictionary.ValueCollections.ToList();
            first.Count.ShouldBe(2);
            dictionary.ValueCollections.Count.ShouldBe(2);
            first.Select(c => c.Key).ShouldBe(set.Keys);
            first[0].ShouldBeOfType<GroupedSet<string, int>.CachingGroup>().Key.ShouldBeSameAs(stored);
            first[0].ShouldNotBeSameAs(second[0]);
            first[0].Equals(second[0]).ShouldBeTrue();
            first.SelectMany(c => c).OrderBy(i => i).ShouldBe([1, 2, 3, 4]);

            using var enumerator = dictionary.ValueCollections.GetEnumerator();
            enumerator.MoveNext().ShouldBeTrue();
            set.Add("a", 60);
            Should.Throw<InvalidOperationException>(() => enumerator.MoveNext());
            set.RemoveItem(60);

            using var notStarted = dictionary.ValueCollections.GetEnumerator();
            set.Add("a", 60);
            Should.Throw<InvalidOperationException>(() => notStarted.MoveNext());
            set.RemoveItem(60);

            Should.Throw<ArgumentNullException>(() => _ = dictionary[null!]);
            Should.Throw<ArgumentNullException>(() => dictionary.TryGetValues(null!, out _));
        }
    }

    [TestMethod]
    public void EveryFaceOfTheWrapperGivesItsGroupsAsReadOnlyCachingGroups()
    {
        string stored = new('a', 1);
        var set = new GroupedSet<string, int>(StringComparer.OrdinalIgnoreCase, null).With(stored, 1, 2, 4).With("b", 3);
        var readOnly = set.AsReadOnly();

        Check<IReadOnlyKeyedSet<string, int>>((IReadOnlySetDictionary<string, int>)readOnly);
        Check<IReadOnlyKeyedCollection<string, int>>((IReadOnlyCollectionDictionary<string, int>)readOnly);
        Check<IReadOnlyKeyedCollection<string, int>>(((IReadOnlySetDictionary<string, int>)readOnly).AsReadOnlyCollectionDictionary());

        // One collection of the groups serves both faces, and every wrapper of the set.
        object valueCollections = ((IReadOnlySetDictionary<string, int>)readOnly).ValueCollections;
        valueCollections.ShouldBeSameAs(((IReadOnlyCollectionDictionary<string, int>)readOnly).ValueCollections);
        valueCollections.ShouldBeSameAs(((IReadOnlySetDictionary<string, int>)new ReadOnlyGroupedSet<string, int>(set)).ValueCollections);
        valueCollections.ShouldNotBeSameAs(((IReadOnlySetDictionary<string, int>)set).ValueCollections);

        // An empty wrapper.
        IReadOnlySetDictionary<string, int> empty = ReadOnlyGroupedSet<string, int>.Empty;
        empty.Count.ShouldBe(0);
        empty.ValueCount.ShouldBe(0);
        empty.ValueCollections.ShouldBeEmpty();
        empty["a"].Count.ShouldBe(0);
        empty.TryGetValues("a", out _).ShouldBeFalse();

        void Check<TValueCollection>(IReadOnlyCollectionDictionary<string, int, TValueCollection> dictionary)
            where TValueCollection : class, IReadOnlyKeyedCollection<string, int>
        {
            GroupedSetModel<string, int>.ShouldMatchDictionary(dictionary, set, typeof(TValueCollection).Name);

            var group = dictionary["A"];
            group.GetType().ShouldBe(typeof(GroupedSet<string, int>.ReadOnlyCachingGroup));
            group.Key.ShouldBeSameAs(stored);
            group.ShouldBe([1, 2, 4]);
            dictionary["A"].ShouldNotBeSameAs(group);
            dictionary["A"].Equals(group).ShouldBeTrue();

            dictionary.TryGetValues("A", out var found).ShouldBeTrue();
            found!.GetType().ShouldBe(typeof(GroupedSet<string, int>.ReadOnlyCachingGroup));
            found.Key.ShouldBeSameAs(stored);

            string asked = new('m', 2);
            var missing = dictionary[asked];
            missing.GetType().ShouldBe(typeof(GroupedSet<string, int>.ReadOnlyCachingGroup));
            missing.Key.ShouldBeSameAs(asked);
            missing.Count.ShouldBe(0);
            dictionary.TryGetValues(asked, out found).ShouldBeFalse();
            found.ShouldBeNull();

            // The views reflect what is done to the set.
            set.Add("MM", 50);
            set.Add("a", 60);
            missing.ShouldBe([50]);
            group.ShouldBe([1, 2, 4, 60]);
            dictionary.Count.ShouldBe(3);
            dictionary.ValueCount.ShouldBe(6);
            dictionary.GetValueCount("mm").ShouldBe(1);
            dictionary.ContainsValue(50).ShouldBeTrue();
            dictionary.Contains("MM", 50).ShouldBeTrue();
            set.RemoveGroup("mm");
            set.RemoveItem(60);
            missing.Count.ShouldBe(0);

            var first = dictionary.ValueCollections.ToList();
            var second = dictionary.ValueCollections.ToList();
            first.Count.ShouldBe(2);
            dictionary.ValueCollections.Count.ShouldBe(2);
            first.Select(c => c.Key).ShouldBe(set.Keys);
            first.ShouldAllBe(c => c.GetType() == typeof(GroupedSet<string, int>.ReadOnlyCachingGroup));
            first[0].Key.ShouldBeSameAs(stored);
            first[0].ShouldNotBeSameAs(second[0]);
            first[0].Equals(second[0]).ShouldBeTrue();

            using var enumerator = dictionary.ValueCollections.GetEnumerator();
            enumerator.MoveNext().ShouldBeTrue();
            set.Add("a", 60);
            Should.Throw<InvalidOperationException>(() => enumerator.MoveNext());
            set.RemoveItem(60);
        }
    }

    [TestMethod]
    public void CallsOnTheSetAndTheWrapperStillPickTheirOwnMembers()
    {
        // The set and the wrapper are collection dictionaries now, which have extension methods of the same names as members and extension methods of
        // the set and the wrapper. What a call binds to is read from the call itself.
        MethodOf<GroupedSet<string, int>, object>(s => s.AsReadOnly()).DeclaringType.ShouldBe(typeof(GroupedSet<string, int>));
        MethodOf<GroupedSet<string, int>, object>(s => s.ToLookup()).DeclaringType.ShouldBe(typeof(GroupedSet<string, int>));
        MethodOf<GroupedSet<string, int>, object>(s => s.AsLookup()).DeclaringType.ShouldBe(typeof(GroupedSetExtensions));
        MethodOf<GroupedSet<string, int>, object>(s => s.ToLookup(null)).DeclaringType.ShouldBe(typeof(GroupedSetExtensions));
        MethodOf<GroupedSet<string, int>, object>(s => s.ToLookup(StringComparer.Ordinal)).DeclaringType.ShouldBe(typeof(GroupedSetExtensions));

        MethodOf<ReadOnlyGroupedSet<string, int>, object>(s => s.ToLookup()).DeclaringType.ShouldBe(typeof(ReadOnlyGroupedSet<string, int>));
        MethodOf<ReadOnlyGroupedSet<string, int>, object>(s => s.AsLookup()).DeclaringType.ShouldBe(typeof(GroupedSetExtensions));
        MethodOf<ReadOnlyGroupedSet<string, int>, object>(s => s.ToLookup(null)).DeclaringType.ShouldBe(typeof(GroupedSetExtensions));

        // The types of what they return are what they were.
        var set = Create(out _);
        ReadOnlyGroupedSet<string, int> readOnly = set.AsReadOnly();
        ILookup<string, int> live = set.AsLookup();
        ILookup<string, int> liveOfWrapper = readOnly.AsLookup();
        ILookup<string, int> snapshot = set.ToLookup();
        ILookup<string, int> snapshotWithComparer = set.ToLookup(null);

        readOnly.ShouldBeSameAs(set.AsReadOnly());
        live.Count.ShouldBe(2);
        liveOfWrapper.Count.ShouldBe(2);

        // The lookup of the set gives a live group for a key that is not in the set, which the lookup of a collection dictionary does not.
        var missing = live["c"];
        var missingOfWrapper = liveOfWrapper["c"];
        set.Add("c", 5);
        missing.ShouldBe([5]);
        missingOfWrapper.ShouldBe([5]);
        set.RemoveGroup("c");

        // ToLookup with no argument uses the key comparer of the set, and with one it uses that, or the default comparer for null.
        snapshot.Contains("A").ShouldBeTrue();
        snapshotWithComparer.Contains("A").ShouldBeFalse();
        snapshotWithComparer.Contains("a").ShouldBeTrue();
        readOnly.ToLookup().Contains("A").ShouldBeTrue();
        readOnly.ToLookup(null).Contains("A").ShouldBeFalse();
        readOnly.ToLookup(StringComparer.OrdinalIgnoreCase)["A"].ShouldBe([1, 2, 4]);

        // The extension methods of the collection dictionaries apply to the set and the wrapper where they have none of their own.
        MethodOf<GroupedSet<string, int>, object>(s => s.AsCollectionDictionary()).DeclaringType.ShouldBe(typeof(CollectionDictionaryExtensions));
        MethodOf<GroupedSet<string, int>, object>(s => s.AsReadOnlyCollectionDictionary()).DeclaringType.ShouldBe(typeof(CollectionDictionaryExtensions));
        MethodOf<ReadOnlyGroupedSet<string, int>, object>(s => s.AsReadOnlyCollectionDictionary()).DeclaringType.ShouldBe(typeof(CollectionDictionaryExtensions));

        ICollectionDictionary<string, int> asCollectionDictionary = set.AsCollectionDictionary();
        IReadOnlyCollectionDictionary<string, int> asReadOnlyCollectionDictionary = set.AsReadOnlyCollectionDictionary();
        IReadOnlyCollectionDictionary<string, int> wrapperAsReadOnlyCollectionDictionary = readOnly.AsReadOnlyCollectionDictionary();

        asCollectionDictionary["a"].ShouldBe([1, 2, 4]);
        asReadOnlyCollectionDictionary.Count.ShouldBe(2);
        wrapperAsReadOnlyCollectionDictionary.ValueCount.ShouldBe(4);
        wrapperAsReadOnlyCollectionDictionary["a"].GetType().ShouldBe(typeof(GroupedSet<string, int>.ReadOnlyCachingGroup));

        // And to the set as one of its interfaces, as to any other collection dictionary.
        ISetDictionary<string, int> setDictionary = set;
        ICollectionDictionary<string, int> collectionDictionary = set;
        IReadOnlySetDictionary<string, int> readOnlySetDictionary = setDictionary.AsReadOnly();
        IReadOnlyCollectionDictionary<string, int> readOnlyCollectionDictionary = collectionDictionary.AsReadOnly();

        (readOnlySetDictionary is ISetDictionary<string, int>).ShouldBeFalse();
        (readOnlyCollectionDictionary is ICollectionDictionary<string, int>).ShouldBeFalse();
        readOnlySetDictionary.Count.ShouldBe(2);
        readOnlySetDictionary["A"].ShouldBe([1, 2, 4]);
        readOnlyCollectionDictionary.ValueCollections.Select(c => c.Key).ShouldBe(set.Keys);
        readOnlySetDictionary.AsLookup()["a"].ShouldBe([1, 2, 4]);
        readOnlySetDictionary.AsLookup()["missing"].ShouldBeEmpty();
        readOnlySetDictionary.ToLookup().Contains("A").ShouldBeFalse();
        readOnlySetDictionary.ToLookup(StringComparer.OrdinalIgnoreCase)["A"].ShouldBe([1, 2, 4]);
        ((IReadOnlyCollectionDictionary<string, int>)readOnly).AsLookup().Select(g => g.Key).ShouldBe(set.Keys);
        ((IReadOnlyCollectionDictionary<string, int>)readOnly).ToLookup()["b"].ShouldBe([3]);

        set.Add("z", 100);
        readOnlySetDictionary.Count.ShouldBe(3);
        readOnlyCollectionDictionary["z"].ShouldBe([100]);
    }

    private static MethodInfo MethodOf<T, TResult>(Expression<Func<T, TResult>> call)
    {
        var body = call.Body is UnaryExpression { NodeType: ExpressionType.Convert } convert ? convert.Operand : call.Body;
        return ((MethodCallExpression)body).Method;
    }
}
