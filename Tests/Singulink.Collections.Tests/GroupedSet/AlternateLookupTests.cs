#if NET && !TESTING_NETSTANDARD21

namespace Singulink.Collections.Tests.GroupedSet;

[PrefixTestClass]
public class AlternateLookupTests
{
    private static GroupedSet<string, string> Create(out GroupedSetModel<string, string> model)
    {
        var set = new GroupedSet<string, string>(StringComparer.OrdinalIgnoreCase, StringComparer.Ordinal);
        model = new GroupedSetModel<string, string>(StringComparer.OrdinalIgnoreCase, StringComparer.Ordinal);

        foreach (var (group, item) in new[] { ("a", "one"), ("a", "two"), ("b", "three"), ("a", "four") })
        {
            set.Add(group, item);
            model.Add(group, item);
        }

        return set;
    }

    [TestMethod]
    public void GetLookupsRequiresCompatibleComparers()
    {
        var strings = Create(out _);
        strings.GetAlternateItemLookup<ReadOnlySpan<char>>().Set.ShouldBeSameAs(strings);
        strings.GetAlternateKeyLookup<ReadOnlySpan<char>>().Set.ShouldBeSameAs(strings);
        strings.TryGetAlternateItemLookup<ReadOnlySpan<char>>(out var itemLookup).ShouldBeTrue();
        itemLookup.Set.ShouldBeSameAs(strings);
        itemLookup.Comparer.ShouldBeSameAs(strings.ItemComparer);
        strings.TryGetAlternateKeyLookup<ReadOnlySpan<char>>(out var keyLookup).ShouldBeTrue();
        keyLookup.Set.ShouldBeSameAs(strings);
        keyLookup.Comparer.ShouldBeSameAs(strings.KeyComparer);

        Should.Throw<InvalidOperationException>(() => strings.GetAlternateItemLookup<int>());
        Should.Throw<InvalidOperationException>(() => strings.GetAlternateKeyLookup<int>());
        strings.TryGetAlternateItemLookup<int>(out _).ShouldBeFalse();
        strings.TryGetAlternateKeyLookup<int>(out _).ShouldBeFalse();

        // The default comparer of strings supports spans too.
        var defaults = new GroupedSet<string, string>();
        defaults.TryGetAlternateItemLookup<ReadOnlySpan<char>>(out _).ShouldBeTrue();
        defaults.TryGetAlternateKeyLookup<ReadOnlySpan<char>>(out _).ShouldBeTrue();

        var ints = new GroupedSet<int, int>();
        ints.TryGetAlternateItemLookup<ReadOnlySpan<char>>(out _).ShouldBeFalse();
        Should.Throw<InvalidOperationException>(() => ints.GetAlternateKeyLookup<ReadOnlySpan<char>>());
    }

    [TestMethod]
    public void ItemLookupFindsItems()
    {
        var set = Create(out _);
        var lookup = set.GetAlternateItemLookup<ReadOnlySpan<char>>();

        lookup.ContainsItem("two".AsSpan()).ShouldBeTrue();
        lookup.ContainsItem("TWO".AsSpan()).ShouldBeFalse();
        lookup.ContainsItem("missing".AsSpan()).ShouldBeFalse();

        lookup.Contains("A", "two".AsSpan()).ShouldBeTrue();
        lookup.Contains("b", "two".AsSpan()).ShouldBeFalse();
        lookup.Contains("a", "missing".AsSpan()).ShouldBeFalse();

        lookup.TryGetGroupKey("four".AsSpan(), out string? group).ShouldBeTrue();
        group.ShouldBe("a");
        lookup.TryGetGroupKey("missing".AsSpan(), out group).ShouldBeFalse();
        group.ShouldBeNull();

        string stored = set.Items.First(i => i == "one");
        lookup.TryGetItem("one".AsSpan(), out string? actual).ShouldBeTrue();
        actual.ShouldBeSameAs(stored);
        lookup.TryGetItem("missing".AsSpan(), out actual).ShouldBeFalse();
        actual.ShouldBeNull();
    }

    [TestMethod]
    public void ItemLookupAddsAndMovesItems()
    {
        var set = Create(out var model);
        var lookup = set.GetAlternateItemLookup<ReadOnlySpan<char>>();

        lookup.TryAdd("b", "five".AsSpan()).ShouldBeTrue();
        model.Add("b", "five");
        lookup.TryAdd("a", "five".AsSpan()).ShouldBeFalse();
        lookup.TryAdd("b", "five".AsSpan()).ShouldBeFalse();
        lookup.Add("new", "six".AsSpan());
        model.Add("new", "six");

        set["b"].ShouldBe(["three", "five"]);
        set["new"].ShouldBe(["six"]);
        set.ContainsItem("five").ShouldBeTrue();
        ShouldMatchByValue(set, model);

        lookup.AddOrMove("a", "five".AsSpan());
        lookup.AddOrMove("a", "seven".AsSpan());
        lookup.AddOrMove("a", "one".AsSpan());
        model.AddOrMove("a", "five");
        model.AddOrMove("a", "seven");

        set["a"].ShouldBe(["one", "two", "four", "five", "seven"]);
        set["b"].ShouldBe(["three"]);
        ShouldMatchByValue(set, model);
    }

    [TestMethod]
    public void ItemLookupRemovesItems()
    {
        var set = Create(out var model);
        var lookup = set.GetAlternateItemLookup<ReadOnlySpan<char>>();

        lookup.RemoveItem("two".AsSpan()).ShouldBeTrue();
        lookup.RemoveItem("two".AsSpan()).ShouldBeFalse();
        model.Remove("two");
        ShouldMatchByValue(set, model);

        lookup.Remove("b", "one".AsSpan()).ShouldBeFalse();
        lookup.Remove("A", "one".AsSpan()).ShouldBeTrue();
        model.Remove("one");
        ShouldMatchByValue(set, model);

        lookup.RemoveItem("three".AsSpan(), out string? actualItem, out string? group).ShouldBeTrue();
        actualItem.ShouldBe("three");
        group.ShouldBe("b");
        model.Remove("three");
        set.ContainsKey("b").ShouldBeFalse();
        ShouldMatchByValue(set, model);

        lookup.RemoveItem("three".AsSpan(), out actualItem, out group).ShouldBeFalse();
        actualItem.ShouldBeNull();
        group.ShouldBeNull();
    }

    [TestMethod]
    public void KeyLookupFindsGroups()
    {
        var set = Create(out _);
        var lookup = set.GetAlternateKeyLookup<ReadOnlySpan<char>>();

        lookup.ContainsKey("A".AsSpan()).ShouldBeTrue();
        lookup.ContainsKey("missing".AsSpan()).ShouldBeFalse();

        lookup.ContainsKey("A".AsSpan(), out string? actualKey).ShouldBeTrue();
        actualKey.ShouldBeSameAs(set.Keys.First(k => k == "a"));
        lookup.ContainsKey("missing".AsSpan(), out actualKey).ShouldBeFalse();
        actualKey.ShouldBeNull();

        lookup.Contains("A".AsSpan(), "two").ShouldBeTrue();
        lookup.Contains("b".AsSpan(), "two").ShouldBeFalse();
        lookup.Contains("a".AsSpan(), "missing").ShouldBeFalse();

        lookup.GetItemCount("A".AsSpan()).ShouldBe(3);
        lookup.GetItemCount("missing".AsSpan()).ShouldBe(0);

        var group = lookup["A".AsSpan()];
        group.Key.ShouldBeSameAs(set.Keys.First(k => k == "a"));
        group.ShouldBe(["one", "two", "four"]);
        (group == set["a"]).ShouldBeTrue();
    }

    [TestMethod]
    public void KeyLookupGivesGroups()
    {
        var comparer = new CountingComparer();
        var set = new GroupedSet<string, string>(comparer, comparer).With("a", "one", "two").With("b", "three");
        var lookup = set.GetAlternateKeyLookup<ReadOnlySpan<char>>();
        string storedA = set.Keys.First(k => k == "a");

        // A group that is in the set: the view has the key that the set holds, and no key is created.
        var a = lookup["a".AsSpan()];
        a.Key.ShouldBeSameAs(storedA);
        a.Count.ShouldBe(2);
        (a == set["a"]).ShouldBeTrue();

        lookup.TryGetGroup("a".AsSpan(), out var found).ShouldBeTrue();
        found.Key.ShouldBeSameAs(storedA);
        (found == a).ShouldBeTrue();

        // Both are live views of the group.
        lookup.Add("a".AsSpan(), "four");
        lookup.Remove("a".AsSpan(), "one").ShouldBeTrue();
        a.ShouldBe(["two", "four"]);
        found.ShouldBe(["two", "four"]);
        comparer.CreateCount.ShouldBe(0);

        // A group that is not in the set: the view that the indexer gives needs a key, which is created from the span. TryGetGroup gives no view of
        // the set then, and creates no key.
        var added = lookup["new".AsSpan()];
        comparer.CreateCount.ShouldBe(1);
        added.Count.ShouldBe(0);
        added.Key.ShouldBe("new");
        set.ContainsKey("new").ShouldBeFalse();

        lookup.TryGetGroup("new".AsSpan(), out var none).ShouldBeFalse();
        (none == default).ShouldBeTrue();
        comparer.CreateCount.ShouldBe(1);

        set.Add(added.Key, "six");
        added.ShouldBe(["six"]);
        set["new"].Key.ShouldBeSameAs(added.Key);
        (added == set["new"]).ShouldBeTrue();
        lookup.TryGetGroup("new".AsSpan(), out var now).ShouldBeTrue();
        (now == added).ShouldBeTrue();

        // Only the indexer creates a key for a group that is not in the set, each time, which the members that take the key do not.
        lookup["missing".AsSpan()].Count.ShouldBe(0);
        lookup["missing".AsSpan()].Contains("one").ShouldBeFalse();
        comparer.CreateCount.ShouldBe(3);
        lookup.GetItemCount("missing".AsSpan()).ShouldBe(0);
        lookup.ContainsKey("missing".AsSpan()).ShouldBeFalse();
        lookup.Contains("missing".AsSpan(), "one").ShouldBeFalse();
        lookup.Remove("missing".AsSpan(), "one").ShouldBeFalse();
        lookup.RemoveGroup("missing".AsSpan()).ShouldBeFalse();
        lookup.TryGetGroup("missing".AsSpan(), out _).ShouldBeFalse();
        comparer.CreateCount.ShouldBe(3);
        set.ContainsKey("missing").ShouldBeFalse();

        // A view that the lookup gave is like any other: it follows its group when it goes and comes back, with the key that it was created with.
        lookup.RemoveGroup("a".AsSpan()).ShouldBeTrue();
        a.Count.ShouldBe(0);
        lookup.AddOrMove("a".AsSpan(), "six");
        comparer.CreateCount.ShouldBe(4);
        a.ShouldBe(["six"]);
        a.Key.ShouldBeSameAs(storedA);
        (a == set["a"]).ShouldBeTrue();
        set.ContainsKey("new").ShouldBeFalse();
    }

    [TestMethod]
    public void KeyLookupAddsAndMovesItems()
    {
        var set = Create(out var model);
        var lookup = set.GetAlternateKeyLookup<ReadOnlySpan<char>>();

        lookup.TryAdd("B".AsSpan(), "five").ShouldBeTrue();
        model.Add("b", "five");
        lookup.TryAdd("B".AsSpan(), "five").ShouldBeFalse();
        lookup.TryAdd("New".AsSpan(), "one").ShouldBeFalse();
        set.ContainsKey("new").ShouldBeFalse();

        lookup.Add("New".AsSpan(), "six");
        model.Add("New", "six");

        // The existing group is kept as it is, and a new one is created from the span.
        set.Keys.OrderBy(g => g, StringComparer.Ordinal).ShouldBe(["New", "a", "b"]);
        set["b"].ShouldBe(["three", "five"]);
        ShouldMatchByValue(set, model);

        lookup.AddOrMove("A".AsSpan(), "five");
        lookup.AddOrMove("Other".AsSpan(), "six");
        lookup.AddOrMove("OTHER".AsSpan(), "seven");
        lookup.AddOrMove("a".AsSpan(), "one");
        model.AddOrMove("a", "five");
        model.AddOrMove("Other", "six");
        model.AddOrMove("Other", "seven");

        set["a"].ShouldBe(["one", "two", "four", "five"]);
        set["other"].ShouldBe(["six", "seven"]);
        set["other"].Key.ShouldBe("Other");
        set.ContainsKey("new").ShouldBeFalse();
        ShouldMatchByValue(set, model);
    }

    [TestMethod]
    public void KeyLookupRemovesItemsAndGroups()
    {
        var set = Create(out var model);
        var lookup = set.GetAlternateKeyLookup<ReadOnlySpan<char>>();

        lookup.Remove("B".AsSpan(), "one").ShouldBeFalse();
        lookup.Remove("A".AsSpan(), "one").ShouldBeTrue();
        lookup.Remove("A".AsSpan(), "one").ShouldBeFalse();
        model.Remove("one");
        ShouldMatchByValue(set, model);

        lookup.RemoveGroup("B".AsSpan()).ShouldBeTrue();
        lookup.RemoveGroup("B".AsSpan()).ShouldBeFalse();
        model.RemoveGroup("b");
        ShouldMatchByValue(set, model);

        lookup.RemoveGroup("A".AsSpan(), out string? actualGroup).ShouldBeTrue();
        actualGroup.ShouldBe("a");
        model.RemoveGroup("a");
        set.ItemCount.ShouldBe(0);
        ShouldMatchByValue(set, model);

        lookup.RemoveGroup("A".AsSpan(), out actualGroup).ShouldBeFalse();
        actualGroup.ShouldBeNull();
    }

    [TestMethod]
    public void ItemLookupAddOfItemInTheSetCreatesNothingAndThrowsIfItIsInAnotherGroup()
    {
        var comparer = new CountingComparer();
        var set = new GroupedSet<string, string>(comparer, comparer).With("a", "one").With("b", "two");
        var model = new GroupedSetModel<string, string>(comparer, comparer);
        model.Add("a", set.Items.First(i => i == "one"));
        model.Add("b", set.Items.First(i => i == "two"));
        var lookup = set.GetAlternateItemLookup<ReadOnlySpan<char>>();

        lookup.Add("a", "one".AsSpan()).ShouldBeFalse();
        AddFailures.ShouldThrowItemInOtherGroup(() => lookup.Add("b", "one".AsSpan()));
        AddFailures.ShouldThrowItemInOtherGroup(() => lookup.Add("new", "one".AsSpan()));
        lookup.TryAdd("a", "one".AsSpan()).ShouldBeFalse();
        lookup.TryAdd("b", "one".AsSpan()).ShouldBeFalse();
        lookup.TryAdd("new", "one".AsSpan()).ShouldBeFalse();

        // A group that is equal to the one the set holds gives the instance that the set holds.
        string storedA = set.GroupKeyOf("one");
        string storedB = set.GroupKeyOf("two");
        lookup.TryAdd(new string('a', 1), "one".AsSpan(), out string actualGroup).ShouldBeFalse();
        actualGroup.ShouldBeSameAs(storedA);
        lookup.TryAdd("b", "one".AsSpan(), out actualGroup).ShouldBeFalse();
        actualGroup.ShouldBeSameAs(storedA);
        lookup.TryAdd("new", "two".AsSpan(), out actualGroup).ShouldBeFalse();
        actualGroup.ShouldBeSameAs(storedB);

        comparer.CreateCount.ShouldBe(0);
        set.ContainsKey("new").ShouldBeFalse();
        model.ShouldMatch(set);

        lookup.TryAdd("new", "three".AsSpan()).ShouldBeTrue();
        comparer.CreateCount.ShouldBe(1);
        lookup.Add("a", "four".AsSpan());
        comparer.CreateCount.ShouldBe(2);

        // An existing group gives the instance that the set holds, and a new one the instance that was passed in.
        lookup.TryAdd(new string('b', 1), "five".AsSpan(), out actualGroup).ShouldBeTrue();
        actualGroup.ShouldBeSameAs(storedB);
        comparer.CreateCount.ShouldBe(3);
        string fresh = new('f', 3);
        lookup.TryAdd(fresh, "six".AsSpan(), out actualGroup).ShouldBeTrue();
        actualGroup.ShouldBeSameAs(fresh);
        comparer.CreateCount.ShouldBe(4);
        model.Add("new", "three");
        model.Add("a", "four");
        model.Add("b", "five");
        model.Add("fff", "six");
        ShouldMatchByValue(set, model);
    }

    [TestMethod]
    public void KeyLookupAddOfItemInTheSetCreatesNothingAndThrowsIfItIsInAnotherGroup()
    {
        var comparer = new CountingComparer();
        var set = new GroupedSet<string, string>(comparer, comparer).With("a", "one").With("b", "two");
        var model = new GroupedSetModel<string, string>(comparer, comparer);
        model.Add(set.Keys.First(g => g == "a"), "one");
        model.Add(set.Keys.First(g => g == "b"), "two");
        var lookup = set.GetAlternateKeyLookup<ReadOnlySpan<char>>();

        lookup.Add("a".AsSpan(), "one").ShouldBeFalse();
        AddFailures.ShouldThrowItemInOtherGroup(() => lookup.Add("b".AsSpan(), "one"));
        AddFailures.ShouldThrowItemInOtherGroup(() => lookup.Add("new".AsSpan(), "one"));
        lookup.TryAdd("a".AsSpan(), "one").ShouldBeFalse();
        lookup.TryAdd("b".AsSpan(), "one").ShouldBeFalse();
        lookup.TryAdd("new".AsSpan(), "one").ShouldBeFalse();

        string storedA = set.GroupKeyOf("one");
        string storedB = set.GroupKeyOf("two");
        lookup.TryAdd("a".AsSpan(), "one", out string actualGroup).ShouldBeFalse();
        actualGroup.ShouldBeSameAs(storedA);
        lookup.TryAdd("b".AsSpan(), "one", out actualGroup).ShouldBeFalse();
        actualGroup.ShouldBeSameAs(storedA);
        lookup.TryAdd("new".AsSpan(), "two", out actualGroup).ShouldBeFalse();
        actualGroup.ShouldBeSameAs(storedB);

        comparer.CreateCount.ShouldBe(0);
        set.ContainsKey("new").ShouldBeFalse();
        model.ShouldMatch(set);

        // A group that is in the set is not created again.
        lookup.TryAdd("a".AsSpan(), "three").ShouldBeTrue();
        lookup.Add("b".AsSpan(), "four");
        comparer.CreateCount.ShouldBe(0);

        lookup.TryAdd("new".AsSpan(), "five").ShouldBeTrue();
        comparer.CreateCount.ShouldBe(1);
        lookup.Add("other".AsSpan(), "six");
        comparer.CreateCount.ShouldBe(2);

        // A new group is the one that the comparer created, and an existing group the instance that the set holds.
        lookup.TryAdd("more".AsSpan(), "seven", out actualGroup).ShouldBeTrue();
        comparer.CreateCount.ShouldBe(3);
        actualGroup.ShouldBe("more");
        actualGroup.ShouldBeSameAs(set.GroupKeyOf("seven"));
        lookup.TryAdd("a".AsSpan(), "eight", out actualGroup).ShouldBeTrue();
        actualGroup.ShouldBeSameAs(storedA);
        comparer.CreateCount.ShouldBe(3);

        model.Add("a", "three");
        model.Add("b", "four");
        model.Add("new", "five");
        model.Add("other", "six");
        model.Add("more", "seven");
        model.Add("a", "eight");
        ShouldMatchByValue(set, model);
    }

    [TestMethod]
    public void LookupsWorkAcrossGrowthAndCollisions()
    {
        var set = new GroupedSet<string, string>(StringComparer.Ordinal, StringComparer.Ordinal);
        var itemLookup = set.GetAlternateItemLookup<ReadOnlySpan<char>>();
        var keyLookup = set.GetAlternateKeyLookup<ReadOnlySpan<char>>();

        for (int i = 0; i < 2000; i++)
        {
            if (i % 2 == 0)
                itemLookup.Add("group" + (i % 50), ("item" + i).AsSpan());
            else
                keyLookup.Add(("group" + (i % 50)).AsSpan(), "item" + i);
        }

        set.ItemCount.ShouldBe(2000);
        set.Count.ShouldBe(50);

        for (int i = 0; i < 2000; i++)
        {
            itemLookup.TryGetGroupKey(("item" + i).AsSpan(), out string? group).ShouldBeTrue();
            group.ShouldBe("group" + (i % 50));
            keyLookup.Contains(("group" + (i % 50)).AsSpan(), "item" + i).ShouldBeTrue();
        }

        for (int i = 0; i < 50; i += 2)
            keyLookup.RemoveGroup(("group" + i).AsSpan()).ShouldBeTrue();

        set.ItemCount.ShouldBe(1000);
        itemLookup.ContainsItem("item0".AsSpan()).ShouldBeFalse();
        itemLookup.ContainsItem("item1".AsSpan()).ShouldBeTrue();
    }

    public static IEnumerable<object[]> Seeds => Enumerable.Range(0, 8).Select(seed => new object[] { seed });

    [TestMethod]
    [DynamicData(nameof(Seeds))]
    public void RandomOperationsThroughTheLookupsMatchModel(int seed)
    {
        // A long sequence of random operations, each through one of the two lookups, compared with the model after every one. The comparers give few
        // hash codes, and what they create for a span is always the same instance, so that the model can tell which instance the set should hold.
        const int Operations = 4000;
        const int KeyRange = 24;
        const int ItemRange = 160;

        string[] keys = Enumerable.Range(0, KeyRange).Select(i => "k" + i).ToArray();
        string[] items = Enumerable.Range(0, ItemRange).Select(i => "i" + i).ToArray();

        var keyComparer = new CanonicalComparer(keys, 5);
        var itemComparer = new CanonicalComparer(items, 11);
        var set = new GroupedSet<string, string>(keyComparer, itemComparer);
        var model = new GroupedSetModel<string, string>(keyComparer, itemComparer);
        var byKey = set.GetAlternateKeyLookup<ReadOnlySpan<char>>();
        var byItem = set.GetAlternateItemLookup<ReadOnlySpan<char>>();
        var random = new Random(seed);

        for (int operation = 0; operation < Operations; operation++)
        {
            // Spans of new strings, so that nothing is found by being the same instance.
            string key = keys[random.Next(KeyRange)];
            string item = items[random.Next(ItemRange)];
            var keySpan = (" " + key).AsSpan(1);
            var itemSpan = (" " + item).AsSpan(1);

            bool inSet = model.Items.TryGetValue(item, out string? itemKey);
            bool inGroup = inSet && itemKey == key;
            bool hasGroup = model.Groups.TryGetValue(key, out var groupItems);
            int creates = keyComparer.CreateCount + itemComparer.CreateCount;
            int expectedCreates = 0;
            string description = $"Seed {seed}, operation {operation}";

            // The set grows for a while and then shrinks for a while, so that it gets large and gets empty.
            switch (random.Next((operation / 500) % 2 == 1 ? 32 : 24))
            {
                case 0:
                    if (inSet && !inGroup)
                    {
                        AddFailures.ShouldThrowItemInOtherGroup(
                            () => set.GetAlternateKeyLookup<ReadOnlySpan<char>>().Add((" " + key).AsSpan(1), item), description);
                    }
                    else
                    {
                        byKey.Add(keySpan, item).ShouldBe(!inSet, description);
                        model.TryAdd(key, item);
                        expectedCreates = inSet || hasGroup ? 0 : 1;
                    }

                    break;
                case 1:
                    byKey.TryAdd(keySpan, item).ShouldBe(!inSet, description);
                    model.TryAdd(key, item);
                    expectedCreates = inSet || hasGroup ? 0 : 1;
                    break;
                case 2:
                    byKey.TryAdd(keySpan, item, out string actualKey).ShouldBe(!inSet, description);
                    actualKey.ShouldBeSameAs(inSet ? itemKey : key, description);
                    model.TryAdd(key, item);
                    expectedCreates = inSet || hasGroup ? 0 : 1;
                    break;
                case 3:
                    byKey.AddOrMove(keySpan, item);
                    model.AddOrMove(key, item);
                    expectedCreates = inGroup || hasGroup ? 0 : 1;
                    break;
                case 4:
                    byKey.Contains(keySpan, item).ShouldBe(inGroup, description);
                    byKey.ContainsKey(keySpan).ShouldBe(hasGroup, description);
                    byKey.GetItemCount(keySpan).ShouldBe(groupItems?.Count ?? 0, description);
                    break;
                case 5:
                    byKey.ContainsKey(keySpan, out string? storedKey).ShouldBe(hasGroup, description);
                    storedKey.ShouldBeSameAs(hasGroup ? key : null, description);
                    break;
                case 6:
                    byKey.Remove(keySpan, item).ShouldBe(inGroup, description);
                    model.Remove(key, item);
                    break;
                case 7:
                    byKey.RemoveGroup(keySpan).ShouldBe(hasGroup, description);
                    model.RemoveGroup(key);
                    break;
                case 8:
                    byKey.RemoveGroup(keySpan, out string? removedKey).ShouldBe(hasGroup, description);
                    removedKey.ShouldBeSameAs(hasGroup ? key : null, description);
                    model.RemoveGroup(key);
                    break;
                case 9:
                    // The view that the indexer gives has the key that the set holds, or a new one, and shows what is added to its group afterwards.
                    var group = byKey[keySpan];
                    group.Key.ShouldBeSameAs(key, description);
                    group.Count.ShouldBe(groupItems?.Count ?? 0, description);
                    byKey.TryAdd(keySpan, item).ShouldBe(!inSet, description);
                    model.TryAdd(key, item);
                    group.Count.ShouldBe(model.Groups.TryGetValue(key, out var itemsNow) ? itemsNow.Count : 0, description);
                    expectedCreates = (hasGroup ? 0 : 1) + (!inSet && !hasGroup ? 1 : 0);
                    break;
                case 10:
                    if (inSet && !inGroup)
                    {
                        AddFailures.ShouldThrowItemInOtherGroup(
                            () => set.GetAlternateItemLookup<ReadOnlySpan<char>>().Add(key, (" " + item).AsSpan(1)), description);
                    }
                    else
                    {
                        byItem.Add(key, itemSpan).ShouldBe(!inSet, description);
                        model.TryAdd(key, item);
                        expectedCreates = inSet ? 0 : 1;
                    }

                    break;
                case 11:
                    byItem.TryAdd(key, itemSpan).ShouldBe(!inSet, description);
                    model.TryAdd(key, item);
                    expectedCreates = inSet ? 0 : 1;
                    break;
                case 12:
                    byItem.TryAdd(key, itemSpan, out actualKey).ShouldBe(!inSet, description);
                    actualKey.ShouldBeSameAs(inSet ? itemKey : key, description);
                    model.TryAdd(key, item);
                    expectedCreates = inSet ? 0 : 1;
                    break;
                case 13:
                    byItem.AddOrMove(key, itemSpan);
                    model.AddOrMove(key, item);
                    expectedCreates = inSet ? 0 : 1;
                    break;
                case 14:
                    byItem.Contains(key, itemSpan).ShouldBe(inGroup, description);
                    byItem.ContainsItem(itemSpan).ShouldBe(inSet, description);
                    break;
                case 15:
                    byItem.TryGetGroupKey(itemSpan, out string? groupKey).ShouldBe(inSet, description);
                    groupKey.ShouldBeSameAs(itemKey, description);
                    byItem.TryGetItem(itemSpan, out string? storedItem).ShouldBe(inSet, description);
                    storedItem.ShouldBeSameAs(inSet ? item : null, description);
                    break;
                case 16:
                    byKey.TryGetGroup(keySpan, out var keyGroup).ShouldBe(hasGroup, description);
                    keyGroup.Key.ShouldBeSameAs(hasGroup ? key : null, description);
                    keyGroup.Count.ShouldBe(groupItems?.Count ?? 0, description);
                    (keyGroup == (hasGroup ? set[key] : default)).ShouldBeTrue(description);
                    break;
                case 17:
                    byItem.Remove(key, itemSpan).ShouldBe(inGroup, description);
                    model.Remove(key, item);
                    break;
                case 18:
                    byItem.RemoveItem(itemSpan, out string? removedItem, out string? removedFrom).ShouldBe(inSet, description);
                    removedItem.ShouldBeSameAs(inSet ? item : null, description);
                    removedFrom.ShouldBeSameAs(itemKey, description);
                    model.Remove(item);
                    break;
                case 19:
                    set.TrimExcess();
                    break;
                default:
                    byItem.RemoveItem(itemSpan).ShouldBe(inSet, description);
                    model.Remove(item);
                    break;
            }

            // A key or an item is only created when it is stored.
            (keyComparer.CreateCount + itemComparer.CreateCount - creates).ShouldBe(expectedCreates, description);

            try
            {
                model.ShouldMatch(set, readOnlyViews: operation % 16 == 0);
            }
            catch (ShouldAssertException ex)
            {
                throw new ShouldAssertException($"{description}: {ex.Message}");
            }
        }
    }

    // Items and groups that a lookup creates from spans are new instances, so compare the contents by value instead of by reference.
    private static void ShouldMatchByValue(GroupedSet<string, string> set, GroupedSetModel<string, string> model)
    {
        set.ItemCount.ShouldBe(model.Items.Count);
        set.Count.ShouldBe(model.Groups.Count);

        foreach (var pair in model.Groups)
        {
            set[pair.Key].ToArray().ShouldBe(pair.Value.ToArray());

            foreach (string item in pair.Value)
                set.Contains(pair.Key, item).ShouldBeTrue();
        }

        set.Items.OrderBy(i => i, StringComparer.Ordinal).ShouldBe(model.Items.Keys.OrderBy(i => i, StringComparer.Ordinal));
    }

    // An ordinal comparer that counts the items and groups that it creates from spans.
    private sealed class CountingComparer : IEqualityComparer<string>, IAlternateEqualityComparer<ReadOnlySpan<char>, string>
    {
        private static readonly IAlternateEqualityComparer<ReadOnlySpan<char>, string> Ordinal =
            (IAlternateEqualityComparer<ReadOnlySpan<char>, string>)StringComparer.Ordinal;

        public int CreateCount { get; private set; }

        public bool Equals(string? x, string? y) => StringComparer.Ordinal.Equals(x, y);

        public int GetHashCode(string obj) => StringComparer.Ordinal.GetHashCode(obj);

        public bool Equals(ReadOnlySpan<char> alternate, string other) => Ordinal.Equals(alternate, other);

        public int GetHashCode(ReadOnlySpan<char> alternate) => Ordinal.GetHashCode(alternate);

        public string Create(ReadOnlySpan<char> alternate)
        {
            CreateCount++;
            return Ordinal.Create(alternate);
        }
    }

    // A comparer of the strings of a table, which are a letter and their index in the table. It gives few hash codes, and what it creates for a span is the
    // string of the table, so that a test knows the instance.
    private sealed class CanonicalComparer(string[] table, int hashCodes) : IEqualityComparer<string>, IAlternateEqualityComparer<ReadOnlySpan<char>, string>
    {
        public int CreateCount { get; private set; }

        public bool Equals(string? x, string? y) => string.Equals(x, y, StringComparison.Ordinal);

        public int GetHashCode(string obj) => GetHashCode(obj.AsSpan());

        public bool Equals(ReadOnlySpan<char> alternate, string other) => alternate.SequenceEqual(other.AsSpan());

        public int GetHashCode(ReadOnlySpan<char> alternate) => int.Parse(alternate[1..]) % hashCodes;

        public string Create(ReadOnlySpan<char> alternate)
        {
            CreateCount++;
            return table[int.Parse(alternate[1..])];
        }
    }
}

#endif
