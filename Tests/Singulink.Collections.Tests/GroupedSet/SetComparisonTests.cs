namespace Singulink.Collections.Tests.GroupedSet;

[PrefixTestClass]
public class SetComparisonTests
{
    // The items 1 to 5 in three groups: the comparisons of the item collection cover the items of all groups.
    private static GroupedSet<string, int> Create() => new GroupedSet<string, int>()
        .With("a", 1)
        .With("a", 2)
        .With("b", 3)
        .With("a", 4)
        .With("c", 5);

    public static IEnumerable<object[]> Others => [
        [Array.Empty<int>()],
        [new[] { 1 }],
        [new[] { 6 }],
        [new[] { 1, 2, 3, 4 }],
        [new[] { 1, 2, 3, 4, 5 }],
        [new[] { 5, 4, 3, 2, 1, 1, 3, 5 }],
        [new[] { 1, 2, 3, 4, 5, 6 }],
        [new[] { 1, 2, 3, 4, 6 }],
        [new[] { 1, 1, 1, 1, 1, 1 }],
        [new[] { 6, 7, 8, 9, 10 }],
        [new[] { 6, 6, 7, 7, 1 }],
        [new[] { 1, 2, 4, 6 }],
        [new[] { 1, 2, 4 }],
        [new[] { 6, 4, 2, 1, 7 }],
        [new[] { 2, 3, 4, 5, 6, 7 }],      // Everything but the first item of the set and of the group, and more.
        [new[] { 1, 2, 3, 4, 7, 8 }],      // Everything but the last one.
        [new[] { 1, 2, 3, 5, 6, 7, 8 }],   // Everything but one in the middle.
    ];

    [TestMethod]
    [DynamicData(nameof(Others))]
    public void ComparisonsOfTheItemsAgreeWithHashSet(int[] other)
    {
        var items = Create().Items;
        var expected = new HashSet<int>(items);

        // As an array, as a lazy sequence, as a hash set and as a hash set with another comparer.
        IEnumerable<int>[] forms = [other, other.Select(i => i), new HashSet<int>(other), new HashSet<int>(other, new ModuloComparer(1000))];

        foreach (var form in forms)
        {
            items.SetEquals(form).ShouldBe(expected.SetEquals(other));
            items.IsSubsetOf(form).ShouldBe(expected.IsSubsetOf(other));
            items.IsProperSubsetOf(form).ShouldBe(expected.IsProperSubsetOf(other));
            items.IsSupersetOf(form).ShouldBe(expected.IsSupersetOf(other));
            items.IsProperSupersetOf(form).ShouldBe(expected.IsProperSupersetOf(other));
            items.Overlaps(form).ShouldBe(expected.Overlaps(other));
        }
    }

    [TestMethod]
    [DynamicData(nameof(Others))]
    public void ComparisonsOfTheItemsOfAnEmptySetAgreeWithHashSet(int[] other)
    {
        var items = new GroupedSet<string, int>().Items;
        var expected = new HashSet<int>();

        items.SetEquals(other).ShouldBe(expected.SetEquals(other));
        items.IsSubsetOf(other).ShouldBe(expected.IsSubsetOf(other));
        items.IsProperSubsetOf(other).ShouldBe(expected.IsProperSubsetOf(other));
        items.IsSupersetOf(other).ShouldBe(expected.IsSupersetOf(other));
        items.IsProperSupersetOf(other).ShouldBe(expected.IsProperSupersetOf(other));
        items.Overlaps(other).ShouldBe(expected.Overlaps(other));
    }

    [TestMethod]
    [DynamicData(nameof(Others))]
    public void ComparisonsOfAGroupAgreeWithHashSet(int[] other)
    {
        var set = Create();
        set.Add("a", 6);

        var group = set["a"];
        var expected = new HashSet<int> { 1, 2, 4, 6 };

        IEnumerable<int>[] forms = [other, other.Select(i => i), new HashSet<int>(other), new HashSet<int>(other, new ModuloComparer(1000))];

        foreach (var form in forms)
        {
            group.SetEquals(form).ShouldBe(expected.SetEquals(other));
            group.IsSubsetOf(form).ShouldBe(expected.IsSubsetOf(other));
            group.IsProperSubsetOf(form).ShouldBe(expected.IsProperSubsetOf(other));
            group.IsSupersetOf(form).ShouldBe(expected.IsSupersetOf(other));
            group.IsProperSupersetOf(form).ShouldBe(expected.IsProperSupersetOf(other));
            group.Overlaps(form).ShouldBe(expected.Overlaps(other));
        }
    }

    [TestMethod]
    [DynamicData(nameof(Others))]
    public void ComparisonsOfAReadOnlyGroupAgreeWithHashSet(int[] other)
    {
        var set = Create();
        set.Add("a", 6);

        var group = set.AsReadOnly()["a"];
        var expected = new HashSet<int> { 1, 2, 4, 6 };

        IEnumerable<int>[] forms = [other, other.Select(i => i), new HashSet<int>(other), new HashSet<int>(other, new ModuloComparer(1000))];

        foreach (var form in forms)
        {
            group.SetEquals(form).ShouldBe(expected.SetEquals(other));
            group.IsSubsetOf(form).ShouldBe(expected.IsSubsetOf(other));
            group.IsProperSubsetOf(form).ShouldBe(expected.IsProperSubsetOf(other));
            group.IsSupersetOf(form).ShouldBe(expected.IsSupersetOf(other));
            group.IsProperSupersetOf(form).ShouldBe(expected.IsProperSupersetOf(other));
            group.Overlaps(form).ShouldBe(expected.Overlaps(other));
        }
    }

    [TestMethod]
    [DynamicData(nameof(Others))]
    public void ComparisonsOfAGroupThatIsNotInTheSetAgreeWithAnEmptyHashSet(int[] other)
    {
        var set = Create();
        var expected = new HashSet<int>();

        // The view of a key that was never added, from the set and from its read-only wrapper, and the default view.
        var missing = set["missing"];
        GroupedSet<string, int>.Group none = default;
        var readOnlyMissing = set.AsReadOnly()["missing"];

        foreach (IReadOnlyKeyedSet<string, int> group in new IReadOnlyKeyedSet<string, int>[] { missing, none, readOnlyMissing })
        {
            group.SetEquals(other).ShouldBe(expected.SetEquals(other));
            group.IsSubsetOf(other).ShouldBe(expected.IsSubsetOf(other));
            group.IsProperSubsetOf(other).ShouldBe(expected.IsProperSubsetOf(other));
            group.IsSupersetOf(other).ShouldBe(expected.IsSupersetOf(other));
            group.IsProperSupersetOf(other).ShouldBe(expected.IsProperSupersetOf(other));
            group.Overlaps(other).ShouldBe(expected.Overlaps(other));
        }
    }

    [TestMethod]
    public void ComparisonsUseTheItemComparer()
    {
        var set = new GroupedSet<int, string>(null, StringComparer.OrdinalIgnoreCase).With(1, "a").With(2, "b");
        var items = set.Items;

        items.SetEquals(["A", "B"]).ShouldBeTrue();
        items.SetEquals(["A", "B", "b", "a"]).ShouldBeTrue();
        items.IsSubsetOf(["A", "B", "C"]).ShouldBeTrue();
        items.IsProperSubsetOf(["A", "a", "B"]).ShouldBeFalse();
        items.IsSupersetOf(["A"]).ShouldBeTrue();
        items.IsProperSupersetOf(["A", "a"]).ShouldBeTrue();
        items.Overlaps(["B"]).ShouldBeTrue();

        // A hash set that compares differently is not taken as it is.
        var ordinal = new HashSet<string>(StringComparer.Ordinal) { "A", "a", "B" };
        items.SetEquals(ordinal).ShouldBeTrue();
        items.IsProperSubsetOf(ordinal).ShouldBeFalse();

        set[1].SetEquals(["A"]).ShouldBeTrue();
        set[1].IsProperSubsetOf(["A", "a"]).ShouldBeFalse();
        set[1].IsProperSubsetOf(ordinal).ShouldBeTrue();

        var readOnly = set.AsReadOnly();
        readOnly[1].SetEquals(["A"]).ShouldBeTrue();
        readOnly[1].IsProperSubsetOf(["A", "a"]).ShouldBeFalse();
        readOnly[1].IsProperSubsetOf(ordinal).ShouldBeTrue();
        readOnly[2].Overlaps(["B"]).ShouldBeTrue();
    }

    [TestMethod]
    public void ComparisonWithItselfAndItsGroups()
    {
        var set = Create();
        var items = set.Items;

        items.SetEquals(items).ShouldBeTrue();
        items.IsSubsetOf(items).ShouldBeTrue();
        items.IsSupersetOf(items).ShouldBeTrue();
        items.IsProperSubsetOf(items).ShouldBeFalse();
        items.IsProperSupersetOf(items).ShouldBeFalse();
        items.Overlaps(items).ShouldBeTrue();

        items.IsProperSupersetOf(set["a"]).ShouldBeTrue();
        set["a"].IsProperSubsetOf(items).ShouldBeTrue();
        set["a"].Overlaps(set["b"]).ShouldBeFalse();
        set["a"].SetEquals(set["a"]).ShouldBeTrue();
        set["a"].SetEquals(set.AsReadOnly()["a"]).ShouldBeTrue();
        set.AsReadOnly()["a"].SetEquals(set["a"]).ShouldBeTrue();
        set.AsReadOnly()["a"].IsProperSubsetOf(items).ShouldBeTrue();
    }

    [TestMethod]
    public void NullOtherThrows()
    {
        var set = Create();
        var items = set.Items;

        Should.Throw<ArgumentNullException>(() => items.SetEquals(null!));
        Should.Throw<ArgumentNullException>(() => items.IsSubsetOf(null!));
        Should.Throw<ArgumentNullException>(() => items.IsProperSubsetOf(null!));
        Should.Throw<ArgumentNullException>(() => items.IsSupersetOf(null!));
        Should.Throw<ArgumentNullException>(() => items.IsProperSupersetOf(null!));
        Should.Throw<ArgumentNullException>(() => items.Overlaps(null!));

        Should.Throw<ArgumentNullException>(() => set["a"].SetEquals(null!));
        Should.Throw<ArgumentNullException>(() => set["a"].IsSubsetOf(null!));
        Should.Throw<ArgumentNullException>(() => set["a"].IsProperSubsetOf(null!));
        Should.Throw<ArgumentNullException>(() => set["a"].IsSupersetOf(null!));
        Should.Throw<ArgumentNullException>(() => set["a"].IsProperSupersetOf(null!));
        Should.Throw<ArgumentNullException>(() => set["a"].Overlaps(null!));

        var readOnly = set.AsReadOnly();
        Should.Throw<ArgumentNullException>(() => readOnly["a"].SetEquals(null!));
        Should.Throw<ArgumentNullException>(() => readOnly["a"].IsSubsetOf(null!));
        Should.Throw<ArgumentNullException>(() => readOnly["a"].IsProperSubsetOf(null!));
        Should.Throw<ArgumentNullException>(() => readOnly["a"].IsSupersetOf(null!));
        Should.Throw<ArgumentNullException>(() => readOnly["a"].IsProperSupersetOf(null!));
        Should.Throw<ArgumentNullException>(() => readOnly["a"].Overlaps(null!));
    }
}
