namespace Singulink.Collections.Tests.Extensions;

/// <summary>
/// The members of a collection dictionary that add and remove a value of a key without getting the value collection of the key.
/// </summary>
[PrefixTestClass]
public class RootAddRemoveTests
{
    [TestMethod]
    public void HashSetDictionaryAddsAndRemoves()
    {
        var dictionary = new HashSetDictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var held = dictionary["a"];

        dictionary.Add("a", 1).ShouldBeTrue();
        dictionary.Add("A", 2).ShouldBeTrue();
        dictionary.Add("a", 1).ShouldBeFalse();
        dictionary.Add("b", 1).ShouldBeTrue();

        dictionary.Count.ShouldBe(2);
        dictionary.ValueCount.ShouldBe(3);
        dictionary["a"].ShouldBe([1, 2], ignoreOrder: true);
        dictionary["b"].ShouldBe([1]);

        // The value set that was obtained before the key was added has the values too.
        held.ShouldBe([1, 2], ignoreOrder: true);
        held.ShouldBe(dictionary["a"]);

        dictionary.Remove("a", 9).ShouldBeFalse();
        dictionary.Remove("missing", 1).ShouldBeFalse();
        dictionary.ContainsKey("missing").ShouldBeFalse();
        dictionary.Count.ShouldBe(2);

        dictionary.Remove("A", 1).ShouldBeTrue();
        dictionary.Remove("a", 1).ShouldBeFalse();
        dictionary.ValueCount.ShouldBe(2);

        // The key is removed with its last value and added again with the next one.
        dictionary.Remove("a", 2).ShouldBeTrue();
        dictionary.ContainsKey("a").ShouldBeFalse();
        dictionary.Count.ShouldBe(1);
        held.Count.ShouldBe(0);

        dictionary.Add("a", 3).ShouldBeTrue();
        dictionary.ContainsKey("a").ShouldBeTrue();
        held.ShouldBe([3]);
        dictionary.ValueCount.ShouldBe(2);

        Should.Throw<ArgumentNullException>(() => dictionary.Add(null!, 1));
        Should.Throw<ArgumentNullException>(() => dictionary.Remove(null!, 1));
    }

    [TestMethod]
    public void HashSetDictionaryUsesItsValueComparer()
    {
        var dictionary = new HashSetDictionary<int, string>(null, StringComparer.OrdinalIgnoreCase);

        dictionary.Add(1, "one").ShouldBeTrue();
        dictionary.Add(1, "ONE").ShouldBeFalse();
        dictionary[1].ShouldBe(["one"]);

        dictionary.Remove(1, "One").ShouldBeTrue();
        dictionary.Count.ShouldBe(0);
    }

    [TestMethod]
    public void ListDictionaryAddsAndRemoves()
    {
        var dictionary = new ListDictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var held = dictionary["a"];

        dictionary.Add("a", 1);
        dictionary.Add("A", 2);
        dictionary.Add("a", 1);
        dictionary.Add("b", 1);

        dictionary.Count.ShouldBe(2);
        dictionary.ValueCount.ShouldBe(4);
        dictionary["a"].ShouldBe([1, 2, 1]);
        held.ShouldBe([1, 2, 1]);

        dictionary.Remove("a", 9).ShouldBeFalse();
        dictionary.Remove("missing", 1).ShouldBeFalse();
        dictionary.ContainsKey("missing").ShouldBeFalse();
        dictionary.Count.ShouldBe(2);

        // The first occurrence is the one that is removed.
        dictionary.Remove("A", 1).ShouldBeTrue();
        held.ShouldBe([2, 1]);
        dictionary.ValueCount.ShouldBe(3);

        dictionary.Remove("a", 1).ShouldBeTrue();
        dictionary.Remove("a", 1).ShouldBeFalse();

        // The key is removed with its last value and added again with the next one.
        dictionary.Remove("a", 2).ShouldBeTrue();
        dictionary.ContainsKey("a").ShouldBeFalse();
        dictionary.Count.ShouldBe(1);
        held.Count.ShouldBe(0);

        dictionary.Add("a", 3);
        held.ShouldBe([3]);
        dictionary.ValueCount.ShouldBe(2);

        Should.Throw<ArgumentNullException>(() => dictionary.Add(null!, 1));
        Should.Throw<ArgumentNullException>(() => dictionary.Remove(null!, 1));
    }

    [TestMethod]
    public void ThroughTheInterfacesOfAHashSetDictionary()
    {
        CollectionDictionaryScenarios.AddAtTheRootOfASetDictionary(new HashSetDictionary<string, int>());
        CollectionDictionaryScenarios.AddAndRemoveAtTheRoot<IKeyedSet<string, int>>(new HashSetDictionary<string, int>(), isSet: true);
    }

    [TestMethod]
    public void ThroughTheInterfacesOfAListDictionary()
    {
        CollectionDictionaryScenarios.AddAndRemoveAtTheRoot<IKeyedList<string, int>>(new ListDictionary<string, int>(), isSet: false);
    }

    [TestMethod]
    public void ThroughTheCollectionDictionaryAdapters()
    {
        var setSource = new HashSetDictionary<string, int>();
        var listSource = new ListDictionary<string, int>();

        CollectionDictionaryScenarios.AddAndRemoveAtTheRoot(setSource.AsCollectionDictionary(), isSet: true);
        CollectionDictionaryScenarios.AddAndRemoveAtTheRoot(listSource.AsCollectionDictionary(), isSet: false);

        // What is added and removed through an adapter is added to and removed from the dictionary that it wraps.
        var fromSet = setSource.AsCollectionDictionary();
        var fromList = listSource.AsCollectionDictionary();

        fromSet.Add("a", 1);
        fromSet.Add("a", 1);
        fromSet.Add("a", 2);
        fromList.Add("a", 1);
        fromList.Add("a", 1);

        setSource["a"].ShouldBe([1, 2], ignoreOrder: true);
        listSource["a"].ShouldBe([1, 1]);

        fromSet.Remove("a", 1).ShouldBeTrue();
        fromSet.Remove("a", 1).ShouldBeFalse();
        fromList.Remove("a", 1).ShouldBeTrue();
        fromList.Remove("a", 1).ShouldBeTrue();
        fromList.Remove("a", 1).ShouldBeFalse();
        fromList.Remove("missing", 1).ShouldBeFalse();

        setSource["a"].ShouldBe([2]);
        listSource.ContainsKey("a").ShouldBeFalse();
        listSource.Count.ShouldBe(0);
    }
}
