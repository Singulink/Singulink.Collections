using System.Collections;

namespace Singulink.Collections.Tests.GroupedSet;

[PrefixTestClass]
public class LookupTests
{
    private static GroupedSet<string, int> Create() => new GroupedSet<string, int>(StringComparer.OrdinalIgnoreCase, null)
        .With("a", 1)
        .With("a", 2)
        .With("b", 3)
        .With("a", 4);

    // The lookup of the set and the one of its read-only wrapper.
    public static IEnumerable<object[]> Forms => [[false], [true]];

    [TestMethod]
    [DynamicData(nameof(Forms))]
    public void AsLookupIsALiveView(bool wrapped)
    {
        var set = Create();
        var lookup = wrapped ? set.AsReadOnly().AsLookup() : set.AsLookup();

        lookup.Count.ShouldBe(2);
        lookup.Contains("A").ShouldBeTrue();
        lookup.Contains("c").ShouldBeFalse();
        lookup["a"].ShouldBe([1, 2, 4]);
        lookup["B"].ShouldBe([3]);
        lookup["c"].ShouldBeEmpty();

        lookup.Select(g => g.Key).ShouldBe(set.Keys);
        lookup.SelectMany(g => g).OrderBy(i => i).ShouldBe([1, 2, 3, 4]);
        lookup.Single(g => g.Key == "a").ShouldBe([1, 2, 4]);

        // Changes to the set show in the lookup and in what it has already given.
        var a = lookup["a"];
        var c = lookup["c"];

        set.Add("c", 5);
        set.RemoveItem(2);

        lookup.Count.ShouldBe(3);
        lookup.Contains("C").ShouldBeTrue();
        lookup["c"].ShouldBe([5]);
        a.ShouldBe([1, 4]);
        c.ShouldBe([5]);

        set.RemoveGroup("a");
        lookup.Contains("a").ShouldBeFalse();
        lookup["a"].ShouldBeEmpty();
        a.ShouldBeEmpty();
        lookup.Count.ShouldBe(2);

        int untyped = 0;

        foreach (object? grouping in (IEnumerable)lookup)
        {
            (grouping is IGrouping<string, int>).ShouldBeTrue();
            untyped++;
        }

        untyped.ShouldBe(2);
    }

    [TestMethod]
    [DynamicData(nameof(Forms))]
    public void AsLookupGivesNothingThatChangesTheSet(bool wrapped)
    {
        var set = Create();
        var lookup = wrapped ? set.AsReadOnly().AsLookup() : set.AsLookup();

        // What it gives are read-only caching groups of the set, whether it is the lookup of the set or of the wrapper.
        foreach (object grouping in new object[] { lookup.First(), lookup["a"], lookup["missing"] })
        {
            grouping.ShouldBeOfType<GroupedSet<string, int>.ReadOnlyCachingGroup>();
            (grouping is IKeyedSet<string, int>).ShouldBeFalse();

            var collection = (ICollection<int>)grouping;
            collection.IsReadOnly.ShouldBeTrue();
            Should.Throw<NotSupportedException>(() => collection.Add(9));
            Should.Throw<NotSupportedException>(() => collection.Remove(1));
            Should.Throw<NotSupportedException>(() => collection.Clear());
        }

        set.ItemCount.ShouldBe(4);
    }

    [TestMethod]
    public void AsLookupEnumerationIsInvalidatedByChanges()
    {
        var set = Create();
        var lookup = set.AsLookup();

        using var enumerator = lookup.GetEnumerator();
        enumerator.MoveNext().ShouldBeTrue();
        set.Add("z", 100);
        Should.Throw<InvalidOperationException>(() => enumerator.MoveNext());
    }

    [TestMethod]
    public void ToLookupIsASnapshotWithTheKeyComparerOfTheSet()
    {
        var set = Create();
        var lookup = set.ToLookup();

        lookup.Count.ShouldBe(2);
        lookup.Contains("A").ShouldBeTrue();
        lookup.Contains("c").ShouldBeFalse();
        lookup["A"].ShouldBe([1, 2, 4]);
        lookup["b"].ShouldBe([3]);
        lookup["c"].ShouldBeEmpty();
        lookup.Select(g => g.Key).OrderBy(k => k).ShouldBe(["a", "b"]);

        // Later changes to the set do not show.
        set.Add("c", 5);
        set.RemoveItem(1);
        set.RemoveGroup("b");

        lookup.Count.ShouldBe(2);
        lookup["a"].ShouldBe([1, 2, 4]);
        lookup["b"].ShouldBe([3]);
        lookup.Contains("c").ShouldBeFalse();

        new GroupedSet<string, int>().ToLookup().Count.ShouldBe(0);
    }

    [TestMethod]
    public void ToLookupKeepsTheOrderOfEachGroup()
    {
        var set = new GroupedSet<int, int>();

        for (int i = 0; i < 200; i++)
            set.Add(i % 7, i);

        set.RemoveItem(14);
        set.Add(0, 1000);

        var lookup = set.ToLookup();
        lookup.Count.ShouldBe(7);

        foreach (var group in set)
            lookup[group.Key].ShouldBe(group.ToArray());

        lookup[0].Last().ShouldBe(1000);
        lookup[0].ShouldNotContain(14);
    }

    [TestMethod]
    [DynamicData(nameof(Forms))]
    public void ToLookupExtensionUsesTheComparerItIsGiven(bool wrapped)
    {
        var set = Create();
        var readOnly = set.AsReadOnly();

        // The default comparer, and not the one of the set, unless one is given.
        var ordinal = wrapped ? readOnly.ToLookup(null) : set.ToLookup(null);
        ordinal.Count.ShouldBe(2);
        ordinal.Contains("a").ShouldBeTrue();
        ordinal.Contains("A").ShouldBeFalse();
        ordinal["a"].ShouldBe([1, 2, 4]);
        ordinal["A"].ShouldBeEmpty();

        var ignoreCase = wrapped ? readOnly.ToLookup(StringComparer.OrdinalIgnoreCase) : set.ToLookup(StringComparer.OrdinalIgnoreCase);
        ignoreCase.Contains("A").ShouldBeTrue();
        ignoreCase["B"].ShouldBe([3]);

        // A snapshot, like the one of the class.
        set.Clear();
        ordinal.Count.ShouldBe(2);
        ordinal["b"].ShouldBe([3]);
        ignoreCase["a"].ShouldBe([1, 2, 4]);
    }

    [TestMethod]
    public void ToLookupWithAComparerThatMergesKeysThrows()
    {
        var set = new GroupedSet<string, int>().With("a", 1).With("A", 2);
        var readOnly = set.AsReadOnly();

        set.ToLookup().Count.ShouldBe(2);
        readOnly.ToLookup().Count.ShouldBe(2);
        Should.Throw<ArgumentException>(() => set.ToLookup(StringComparer.OrdinalIgnoreCase));
        Should.Throw<ArgumentException>(() => readOnly.ToLookup(StringComparer.OrdinalIgnoreCase));
    }

    [TestMethod]
    public void InstanceToLookupIsPreferredOverTheExtension()
    {
        // The parameterless call on the set and on the wrapper is their own method, which uses the comparer of the set.
        var set = Create();
        var readOnly = set.AsReadOnly();

        set.ToLookup().Contains("A").ShouldBeTrue();
        set.ToLookup(null).Contains("A").ShouldBeFalse();
        set.ToLookup(StringComparer.OrdinalIgnoreCase).Contains("A").ShouldBeTrue();

        readOnly.ToLookup().Contains("A").ShouldBeTrue();
        readOnly.ToLookup()["a"].ShouldBe([1, 2, 4]);
        readOnly.ToLookup(null).Contains("A").ShouldBeFalse();
        readOnly.ToLookup(StringComparer.OrdinalIgnoreCase).Contains("A").ShouldBeTrue();

        // A snapshot, whichever it is taken from.
        var snapshot = readOnly.ToLookup();
        set.Clear();
        snapshot.Count.ShouldBe(2);
        snapshot["b"].ShouldBe([3]);
    }
}
