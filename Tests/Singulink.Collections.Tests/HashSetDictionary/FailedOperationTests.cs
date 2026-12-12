namespace Singulink.Collections.Tests.HashSetDictionary;

/// <summary>
/// Tests that the dictionary stays consistent with its value sets when an operation fails part way through, because the source collection throws during
/// enumeration or the value comparer throws.
/// </summary>
[PrefixTestClass]
public class FailedOperationTests
{
    private const int Poison = 99;

    private static HashSetDictionary<string, int> Create(IEqualityComparer<int>? valueComparer = null)
    {
        var dictionary = new HashSetDictionary<string, int>(valueComparer: valueComparer);
        dictionary["a"].AddRange([1, 2, 3]);
        dictionary["b"].Add(10);
        return dictionary;
    }

    private static void ShouldBeConsistent(HashSetDictionary<string, int> dictionary, HashSetDictionary<string, int>.ValueSet heldSet)
    {
        dictionary.ValueCount.ShouldBe(dictionary.ValueSets.Sum(s => s.Count));
        dictionary.ContainsKey(heldSet.Key).ShouldBe(heldSet.Count > 0);
        dictionary.ValueSets.ShouldAllBe(s => s.Count > 0);

        dictionary[heldSet.Key].SetEquals(heldSet).ShouldBeTrue();
        dictionary.GetValueCount(heldSet.Key).ShouldBe(heldSet.Count);

        dictionary.Values.Count().ShouldBe(dictionary.ValueCount);
        dictionary.Keys.Count().ShouldBe(dictionary.Count);
        dictionary.Keys.Contains(heldSet.Key).ShouldBe(heldSet.Count > 0);

        int valueCount = 0;
        int keyCount = 0;

        foreach (var set in dictionary)
        {
            set.Count.ShouldBeGreaterThan(0);
            valueCount += set.Count;
            keyCount++;
        }

        valueCount.ShouldBe(dictionary.ValueCount);
        keyCount.ShouldBe(dictionary.Count);
    }

    // The set operations short-circuit on an empty set without enumerating the source on some runtimes, so the source may not get to throw.
    private static void TryRun(Action action)
    {
        try
        {
            action();
        }
        catch (InvalidOperationException) { }
    }

    [TestMethod]
    public void UnionWithAddingToAttachedSet()
    {
        var dictionary = Create();
        var set = dictionary["a"];

        Should.Throw<InvalidOperationException>(() => set.UnionWith(new[] { 4, 5 }.ThenThrow()));

        set.ShouldBe([1, 2, 3, 4, 5], ignoreOrder: true);
        dictionary.ValueCount.ShouldBe(6);
        ShouldBeConsistent(dictionary, set);
    }

    [TestMethod]
    public void UnionWithMakingDetachedSetNonEmpty()
    {
        var dictionary = Create();
        var set = dictionary["c"];

        Should.Throw<InvalidOperationException>(() => set.UnionWith(new[] { 7 }.ThenThrow()));

        set.ShouldBe([7]);
        dictionary.ContainsKey("c").ShouldBeTrue();
        dictionary.ValueCount.ShouldBe(5);
        ShouldBeConsistent(dictionary, set);
    }

    [TestMethod]
    public void UnionWithNothingOnDetachedSet()
    {
        var dictionary = Create();
        var set = dictionary["c"];

        Should.Throw<InvalidOperationException>(() => set.UnionWith(Array.Empty<int>().ThenThrow()));

        dictionary.ContainsKey("c").ShouldBeFalse();
        ShouldBeConsistent(dictionary, set);
    }

    [TestMethod]
    public void ExceptWithRemovingFromAttachedSet()
    {
        var dictionary = Create();
        var set = dictionary["a"];

        Should.Throw<InvalidOperationException>(() => set.ExceptWith(new[] { 1 }.ThenThrow()));

        set.ShouldBe([2, 3], ignoreOrder: true);
        dictionary.ValueCount.ShouldBe(3);
        ShouldBeConsistent(dictionary, set);
    }

    [TestMethod]
    public void ExceptWithEmptyingAttachedSet()
    {
        var dictionary = Create();
        var set = dictionary["a"];

        Should.Throw<InvalidOperationException>(() => set.ExceptWith(new[] { 1, 2, 3 }.ThenThrow()));

        set.Count.ShouldBe(0);
        dictionary.ContainsKey("a").ShouldBeFalse();
        dictionary.ValueCount.ShouldBe(1);
        ShouldBeConsistent(dictionary, set);
    }

    [TestMethod]
    public void ExceptWithOnDetachedSet()
    {
        var dictionary = Create();
        var set = dictionary["c"];

        TryRun(() => set.ExceptWith(new[] { 1 }.ThenThrow()));

        dictionary.ContainsKey("c").ShouldBeFalse();
        ShouldBeConsistent(dictionary, set);
    }

    [TestMethod]
    public void IntersectWithOnAttachedSet()
    {
        var dictionary = Create();
        var set = dictionary["a"];

        TryRun(() => set.IntersectWith(new[] { 1 }.ThenThrow()));

        ShouldBeConsistent(dictionary, set);
    }

    [TestMethod]
    public void IntersectWithThatWouldEmptyAttachedSet()
    {
        var dictionary = Create();
        var set = dictionary["a"];

        TryRun(() => set.IntersectWith(Array.Empty<int>().ThenThrow()));

        ShouldBeConsistent(dictionary, set);
    }

    [TestMethod]
    public void IntersectWithOnDetachedSet()
    {
        var dictionary = Create();
        var set = dictionary["c"];

        TryRun(() => set.IntersectWith(new[] { 1 }.ThenThrow()));

        dictionary.ContainsKey("c").ShouldBeFalse();
        ShouldBeConsistent(dictionary, set);
    }

    [TestMethod]
    public void SymmetricExceptWithOnAttachedSet()
    {
        var dictionary = Create();
        var set = dictionary["a"];

        Should.Throw<InvalidOperationException>(() => set.SymmetricExceptWith(new[] { 3, 4 }.ThenThrow()));

        ShouldBeConsistent(dictionary, set);
    }

    [TestMethod]
    public void SymmetricExceptWithThatWouldEmptyAttachedSet()
    {
        var dictionary = Create();
        var set = dictionary["a"];

        Should.Throw<InvalidOperationException>(() => set.SymmetricExceptWith(new[] { 1, 2, 3 }.ThenThrow()));

        ShouldBeConsistent(dictionary, set);
    }

    [TestMethod]
    public void SymmetricExceptWithMakingDetachedSetNonEmpty()
    {
        var dictionary = Create();
        var set = dictionary["c"];

        Should.Throw<InvalidOperationException>(() => set.SymmetricExceptWith(new[] { 7 }.ThenThrow()));

        set.ShouldBe([7]);
        dictionary.ContainsKey("c").ShouldBeTrue();
        dictionary.ValueCount.ShouldBe(5);
        ShouldBeConsistent(dictionary, set);
    }

    [TestMethod]
    public void AddRangeMakingDetachedSetNonEmpty()
    {
        var dictionary = Create();
        var set = dictionary["c"];

        Should.Throw<InvalidOperationException>(() => set.AddRange(new[] { 7, 8 }.ThenThrow()));

        set.ShouldBe([7, 8], ignoreOrder: true);
        ShouldBeConsistent(dictionary, set);
    }

    [TestMethod]
    public void SetRangeFromThrowingListSubclassOnAttachedSet()
    {
        var dictionary = Create();
        var set = dictionary["a"];

        Should.Throw<InvalidOperationException>(() => set.SetRange(new ThrowingList([4, 5])));

        set.ShouldBe([1, 2, 3], ignoreOrder: true);
        ShouldBeConsistent(dictionary, set);
    }

    [TestMethod]
    public void SetRangeFromThrowingListSubclassOnDetachedSet()
    {
        var dictionary = Create();
        var set = dictionary["c"];

        Should.Throw<InvalidOperationException>(() => set.SetRange(new ThrowingList([4, 5])));

        set.Count.ShouldBe(0);
        ShouldBeConsistent(dictionary, set);
    }

    [TestMethod]
    public void UnionWithThrowingComparerOnDetachedSet()
    {
        var comparer = new PoisonComparer();
        var dictionary = Create(comparer);
        var set = dictionary["c"];

        comparer.Armed = true;
        Should.Throw<InvalidOperationException>(() => set.UnionWith([7, Poison]));

        set.ShouldBe([7]);
        ShouldBeConsistent(dictionary, set);
    }

    [TestMethod]
    public void ExceptWithThrowingComparerEmptyingAttachedSet()
    {
        var comparer = new PoisonComparer();
        var dictionary = Create(comparer);
        var set = dictionary["a"];

        comparer.Armed = true;
        Should.Throw<InvalidOperationException>(() => set.ExceptWith([1, 2, 3, Poison]));

        set.Count.ShouldBe(0);
        ShouldBeConsistent(dictionary, set);
    }

    [TestMethod]
    public void IntersectWithThrowingComparerOnAttachedSet()
    {
        // Intersecting with a set that has the same comparer walks this set, removing items the other set does not contain, so a comparer that throws
        // part way through leaves the earlier items removed.

        var comparer = new PoisonComparer();
        var dictionary = new HashSetDictionary<string, int>(valueComparer: comparer);
        var set = dictionary["a"];
        set.AddRange([1, 2, Poison]);
        dictionary["b"].Add(10);
        var other = new HashSet<int>([4], comparer);

        comparer.Armed = true;
        Should.Throw<InvalidOperationException>(() => set.IntersectWith(other));
        comparer.Armed = false;

        ShouldBeConsistent(dictionary, set);
    }

    [TestMethod]
    public void SymmetricExceptWithThrowingComparerEmptyingAttachedSet()
    {
        // A symmetric difference with a set that has the same comparer removes or adds each of its items in turn, so a comparer that throws on the last one
        // leaves this set emptied.

        var comparer = new PoisonComparer();
        var dictionary = Create(comparer);
        var set = dictionary["a"];
        var other = new HashSet<int>([1, 2, 3, Poison], comparer);

        comparer.Armed = true;
        Should.Throw<InvalidOperationException>(() => set.SymmetricExceptWith(other));
        comparer.Armed = false;

        ShouldBeConsistent(dictionary, set);
    }

    [TestMethod]
    public void SetRangeThrowingComparerOnAttachedSet()
    {
        var comparer = new PoisonComparer();
        var dictionary = Create(comparer);
        var set = dictionary["a"];

        comparer.Armed = true;
        Should.Throw<InvalidOperationException>(() => set.SetRange([5, Poison]));

        ShouldBeConsistent(dictionary, set);
    }

    [TestMethod]
    public void SetRangeThrowingComparerEmptyingAttachedSet()
    {
        var comparer = new PoisonComparer();
        var dictionary = Create(comparer);
        var set = dictionary["a"];

        comparer.Armed = true;
        Should.Throw<InvalidOperationException>(() => set.SetRange([Poison]));

        ShouldBeConsistent(dictionary, set);
    }

    [TestMethod]
    public void SetRangeThrowingComparerOnDetachedSet()
    {
        var comparer = new PoisonComparer();
        var dictionary = Create(comparer);
        var set = dictionary["c"];

        comparer.Armed = true;
        Should.Throw<InvalidOperationException>(() => set.SetRange([7, Poison]));

        ShouldBeConsistent(dictionary, set);
    }

    [TestMethod]
    public void FailedOperationInvalidatesEnumerators()
    {
        var dictionary = Create();
        var set = dictionary["a"];

        // Position the enumerator on the values of key "b" so that only the dictionary's version can show that the values of key "a" changed.

        using var enumerator = dictionary.Values.GetEnumerator();

        for (int i = 0; i < 4; i++)
            enumerator.MoveNext().ShouldBeTrue();

        enumerator.Current.ShouldBe(10);

        Should.Throw<InvalidOperationException>(() => set.UnionWith(new[] { 4 }.ThenThrow()));

        Should.Throw<InvalidOperationException>(() => enumerator.MoveNext());
    }

    private sealed class PoisonComparer : IEqualityComparer<int>
    {
        public bool Armed { get; set; }

        public bool Equals(int x, int y) => x == y;

        public int GetHashCode(int obj) => Armed && obj == Poison ? throw new InvalidOperationException("Comparer failed.") : obj;
    }

    /// <summary>
    /// A list subclass that re-implements its collection interfaces so that copying or enumerating it fails part way through.
    /// </summary>
    private sealed class ThrowingList(IEnumerable<int> items) : List<int>(items), ICollection<int>, IEnumerable<int>
    {
        void ICollection<int>.CopyTo(int[] array, int arrayIndex) => throw new InvalidOperationException("Copy failed.");

        IEnumerator<int> IEnumerable<int>.GetEnumerator() => ((IEnumerable<int>)ToArray()).Take(1).ThenThrow().GetEnumerator();
    }
}
