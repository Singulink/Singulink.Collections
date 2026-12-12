namespace Singulink.Collections.Tests.ListDictionary;

/// <summary>
/// Tests that the dictionary stays consistent with its value lists when an operation fails part way through, because the source collection, predicate or
/// comparer throws.
/// </summary>
[PrefixTestClass]
public class FailedOperationTests
{
    private static ListDictionary<string, int> Create()
    {
        var dictionary = new ListDictionary<string, int>();
        dictionary["a"].AddRange([1, 2, 3]);
        dictionary["b"].Add(10);
        return dictionary;
    }

    private static void ShouldBeConsistent(ListDictionary<string, int> dictionary, ListDictionary<string, int>.ValueList heldList)
    {
        dictionary.ValueCount.ShouldBe(dictionary.ValueLists.Sum(l => l.Count));
        dictionary.ContainsKey(heldList.Key).ShouldBe(heldList.Count > 0);
        dictionary.ValueLists.ShouldAllBe(l => l.Count > 0);

        dictionary[heldList.Key].ShouldBe(heldList);
        dictionary.GetValueCount(heldList.Key).ShouldBe(heldList.Count);

        dictionary.Values.Count().ShouldBe(dictionary.ValueCount);
        dictionary.Keys.Count().ShouldBe(dictionary.Count);
        dictionary.Keys.Contains(heldList.Key).ShouldBe(heldList.Count > 0);

        int valueCount = 0;
        int keyCount = 0;

        foreach (var list in dictionary)
        {
            list.Count.ShouldBeGreaterThan(0);
            valueCount += list.Count;
            keyCount++;
        }

        valueCount.ShouldBe(dictionary.ValueCount);
        keyCount.ShouldBe(dictionary.Count);
    }

    [TestMethod]
    public void AddRangeMakingDetachedListNonEmpty()
    {
        var dictionary = Create();
        var list = dictionary["c"];

        Should.Throw<InvalidOperationException>(() => list.AddRange(new[] { 7, 8 }.ThenThrow()));

        list.ShouldBe([7, 8]);
        ShouldBeConsistent(dictionary, list);
    }

    [TestMethod]
    public void InsertRangeIntoAttachedList()
    {
        var dictionary = Create();
        var list = dictionary["a"];

        Should.Throw<InvalidOperationException>(() => list.InsertRange(1, new[] { 7, 8 }.ThenThrow()));

        list.ShouldBe([1, 7, 8, 2, 3]);
        ShouldBeConsistent(dictionary, list);
    }

    [TestMethod]
    public void SetRangeFromThrowingListSubclassOnAttachedList()
    {
        var dictionary = Create();
        var list = dictionary["a"];

        Should.Throw<InvalidOperationException>(() => list.SetRange(new ThrowingList([4, 5])));

        list.ShouldBe([1, 2, 3]);
        ShouldBeConsistent(dictionary, list);
    }

    [TestMethod]
    public void SetRangeFromThrowingListSubclassOnDetachedList()
    {
        var dictionary = Create();
        var list = dictionary["c"];

        Should.Throw<InvalidOperationException>(() => list.SetRange(new ThrowingList([4, 5])));

        list.Count.ShouldBe(0);
        ShouldBeConsistent(dictionary, list);
    }

    [TestMethod]
    public void RemoveAllWithThrowingPredicate()
    {
        var dictionary = Create();
        var list = dictionary["a"];

        Should.Throw<InvalidOperationException>(() => list.RemoveAll(x => x == 3 ? throw new InvalidOperationException("Predicate failed.") : x == 1));

        ShouldBeConsistent(dictionary, list);
    }

    [TestMethod]
    public void SortWithThrowingComparer()
    {
        var dictionary = Create();
        var list = dictionary["a"];

        using var enumerator = dictionary.Values.GetEnumerator();
        enumerator.MoveNext().ShouldBeTrue();

        Should.Throw<InvalidOperationException>(() => list.Sort((x, y) => throw new InvalidOperationException("Comparer failed.")));

        list.ShouldBe([1, 2, 3], ignoreOrder: true);
        ShouldBeConsistent(dictionary, list);
        Should.Throw<InvalidOperationException>(() => enumerator.MoveNext());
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
