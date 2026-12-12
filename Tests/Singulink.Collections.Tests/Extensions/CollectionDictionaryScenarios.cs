namespace Singulink.Collections.Tests.Extensions;

/// <summary>
/// Sequences of operations on a collection dictionary through its interfaces, which every implementation of them must handle the same way. No value is
/// added under two keys, so that a dictionary whose values are unique across its keys can run them too.
/// </summary>
internal static class CollectionDictionaryScenarios
{
    /// <summary>
    /// Adds and removes values with the members of the dictionary itself, without getting a value collection, and checks what the dictionary and the value
    /// collections that were obtained from it report after each step. The dictionary must be empty.
    /// </summary>
    /// <param name="dictionary">The dictionary to run the scenario on.</param>
    /// <param name="isSet">Whether a value collection holds a value once only.</param>
    public static void AddAndRemoveAtTheRoot<TValueCollection>(ICollectionDictionary<string, int, TValueCollection> dictionary, bool isSet)
        where TValueCollection : class, IKeyedCollection<string, int>
    {
        dictionary.Count.ShouldBe(0);

        // A value collection that was obtained before its key was added gets the values, as one that is obtained afterwards does.
        var heldA = dictionary["a"];
        heldA.Count.ShouldBe(0);
        dictionary.ContainsKey("a").ShouldBeFalse();

        dictionary.Add("a", 1);
        dictionary.Count.ShouldBe(1);
        dictionary.ValueCount.ShouldBe(1);
        dictionary.ContainsKey("a").ShouldBeTrue();
        dictionary.Contains("a", 1).ShouldBeTrue();
        heldA.ShouldBe([1]);
        dictionary["a"].ShouldBe([1]);
        dictionary["a"].Key.ShouldBe("a");

        dictionary.Add("a", 2);
        dictionary.Add("b", 10);
        dictionary.Count.ShouldBe(2);
        dictionary.ValueCount.ShouldBe(3);
        dictionary.GetValueCount("a").ShouldBe(2);
        heldA.ShouldBe([1, 2], ignoreOrder: true);
        dictionary.Keys.ShouldBe(["a", "b"], ignoreOrder: true);
        dictionary.Values.ShouldBe([1, 2, 10], ignoreOrder: true);
        dictionary.ValueCollections.Select(c => c.Key).ShouldBe(["a", "b"], ignoreOrder: true);

        // A value that its key already has.
        dictionary.Add("a", 2);
        dictionary.GetValueCount("a").ShouldBe(isSet ? 2 : 3);
        dictionary.ValueCount.ShouldBe(isSet ? 3 : 4);
        dictionary.Count.ShouldBe(2);

        if (!isSet)
        {
            dictionary.Remove("a", 2).ShouldBeTrue();
            heldA.ShouldBe([1, 2]);
        }

        // Removing what is not there changes nothing, and a key that is not there is not added by it.
        dictionary.Remove("a", 99).ShouldBeFalse();
        dictionary.Remove("b", 1).ShouldBeFalse();
        dictionary.Remove("missing", 1).ShouldBeFalse();
        dictionary.ContainsKey("missing").ShouldBeFalse();
        dictionary.Count.ShouldBe(2);
        dictionary.ValueCount.ShouldBe(3);

        dictionary.Remove("a", 1).ShouldBeTrue();
        dictionary.Remove("a", 1).ShouldBeFalse();
        heldA.ShouldBe([2]);
        dictionary.Count.ShouldBe(2);
        dictionary.ValueCount.ShouldBe(2);

        // The key leaves with its last value, and the value collection is empty from then on.
        dictionary.Remove("a", 2).ShouldBeTrue();
        dictionary.ContainsKey("a").ShouldBeFalse();
        dictionary.Count.ShouldBe(1);
        dictionary.ValueCount.ShouldBe(1);
        dictionary.GetValueCount("a").ShouldBe(0);
        dictionary.TryGetValues("a", out _).ShouldBeFalse();
        heldA.Count.ShouldBe(0);
        heldA.ShouldBeEmpty();
        dictionary.Keys.ShouldBe(["b"]);

        // And it comes back with a value that is added again.
        dictionary.Add("a", 3);
        heldA.ShouldBe([3]);
        dictionary.Count.ShouldBe(2);
        dictionary.TryGetValues("a", out var foundA).ShouldBeTrue();
        foundA.ShouldBe([3]);

        // The root members and the members of a value collection change the same thing.
        heldA.Add(4);
        dictionary.Remove("a", 3).ShouldBeTrue();
        dictionary.Add("a", 5);
        heldA.Remove(4).ShouldBeTrue();
        heldA.ShouldBe([5]);
        dictionary["a"].ShouldBe([5]);
        dictionary.ValueCount.ShouldBe(2);

        // An enumeration that is under way is invalidated by a change through the root.
        using (var keys = dictionary.Keys.GetEnumerator())
        {
            keys.MoveNext().ShouldBeTrue();
            dictionary.Add("c", 20);
            Should.Throw<InvalidOperationException>(() => keys.MoveNext());
        }

        using (var keys = dictionary.Keys.GetEnumerator())
        {
            keys.MoveNext().ShouldBeTrue();
            dictionary.Remove("c", 20).ShouldBeTrue();
            Should.Throw<InvalidOperationException>(() => keys.MoveNext());
        }

        dictionary.Clear("a").ShouldBeTrue();
        dictionary.Clear();
        dictionary.Count.ShouldBe(0);
        dictionary.ValueCount.ShouldBe(0);
        heldA.Count.ShouldBe(0);
    }

    /// <summary>
    /// Adds values with the member of a set dictionary that says whether the value was added. The dictionary must be empty.
    /// </summary>
    public static void AddAtTheRootOfASetDictionary(ISetDictionary<string, int> dictionary)
    {
        dictionary.Count.ShouldBe(0);

        var heldA = dictionary["a"];

        dictionary.Add("a", 1).ShouldBeTrue();
        dictionary.Add("a", 2).ShouldBeTrue();
        dictionary.Add("b", 10).ShouldBeTrue();
        heldA.ShouldBe([1, 2], ignoreOrder: true);
        dictionary.Count.ShouldBe(2);
        dictionary.ValueCount.ShouldBe(3);

        // A value that its key already has is not added, and that changes nothing: an enumeration that is under way goes on.
        using (var keys = dictionary.Keys.GetEnumerator())
        {
            keys.MoveNext().ShouldBeTrue();
            dictionary.Add("a", 1).ShouldBeFalse();
            dictionary.Add("b", 10).ShouldBeFalse();
            keys.MoveNext().ShouldBeTrue();
        }

        dictionary.Count.ShouldBe(2);
        dictionary.ValueCount.ShouldBe(3);
        dictionary.GetValueCount("a").ShouldBe(2);

        // The same through the interface that it derives from, whose member returns nothing.
        ICollectionDictionary<string, int, IKeyedSet<string, int>> collectionDictionary = dictionary;
        collectionDictionary.Add("a", 1);
        collectionDictionary.Add("a", 3);
        dictionary.ValueCount.ShouldBe(4);
        heldA.ShouldBe([1, 2, 3], ignoreOrder: true);

        // It is what the value set of the key does.
        heldA.Add(3).ShouldBeFalse();
        heldA.Add(4).ShouldBeTrue();
        dictionary.Add("a", 4).ShouldBeFalse();

        dictionary.Remove("a", 4).ShouldBeTrue();
        dictionary.Remove("a", 4).ShouldBeFalse();
        dictionary.Add("a", 4).ShouldBeTrue();

        dictionary.Clear();
        dictionary.Count.ShouldBe(0);
    }
}
