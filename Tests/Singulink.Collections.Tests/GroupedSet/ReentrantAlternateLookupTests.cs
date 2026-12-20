#if NET && !TESTING_NETSTANDARD21

namespace Singulink.Collections.Tests.GroupedSet;

/// <summary>
/// The tests of <see cref="ReentrantComparerTests"/> for the alternate lookups, whose comparers also create keys and items, which is one more place where
/// a comparer can change the set under a member that changes it.
/// </summary>
[PrefixTestClass]
public class ReentrantAlternateLookupTests
{
    private const string ChangedMessage = "The collection was changed while an operation on it was in progress";

    // a: [one, two], b: [three].
    private static GroupedSet<string, string> Create(out HookComparer keyComparer, out HookComparer itemComparer, bool itemsInOneBucket = false)
    {
        keyComparer = new HookComparer();
        itemComparer = new HookComparer { SameHashCodes = itemsInOneBucket };

        return new GroupedSet<string, string>(keyComparer, itemComparer).With("a", "one", "two").With("b", "three");
    }

    private static GroupedSetModel<string, string> Model(params (string Key, string[] Items)[] groups)
    {
        var model = new GroupedSetModel<string, string>();

        foreach (var (key, items) in groups)
            model.Add(key, items);

        return model;
    }

    private static void ShouldThrowChanged(string name, Action action)
    {
        try
        {
            action();
        }
        catch (InvalidOperationException ex)
        {
            ex.Message.ShouldStartWith(ChangedMessage, customMessage: name);
            return;
        }

        throw new ShouldAssertException($"{name} did not throw.");
    }

    [TestMethod]
    public void KeyLookupMembersThatChangeTheSetThrowIfItChangedDuringTheirLookup()
    {
        var cases = new (string Name, bool ByItem, Action<GroupedSet<string, string>> Change)[] {
            ("Remove", true, s => s.GetAlternateKeyLookup<ReadOnlySpan<char>>().Remove("a".AsSpan(), "one")),
            ("Add of an item in the set", true, s => s.GetAlternateKeyLookup<ReadOnlySpan<char>>().Add("a".AsSpan(), "one")),
            ("TryAdd of an item in the set", true, s => s.GetAlternateKeyLookup<ReadOnlySpan<char>>().TryAdd("b".AsSpan(), "one", out _)),
            ("AddOrMove of an item in the set", true, s => s.GetAlternateKeyLookup<ReadOnlySpan<char>>().AddOrMove("b".AsSpan(), "one")),
            ("RemoveGroup", false, s => s.GetAlternateKeyLookup<ReadOnlySpan<char>>().RemoveGroup("a".AsSpan())),
            ("RemoveGroup(out)", false, s => s.GetAlternateKeyLookup<ReadOnlySpan<char>>().RemoveGroup("a".AsSpan(), out _)),
            ("Add", false, s => s.GetAlternateKeyLookup<ReadOnlySpan<char>>().Add("a".AsSpan(), "new")),
            ("TryAdd", false, s => s.GetAlternateKeyLookup<ReadOnlySpan<char>>().TryAdd("a".AsSpan(), "new")),
            ("AddOrMove", false, s => s.GetAlternateKeyLookup<ReadOnlySpan<char>>().AddOrMove("a".AsSpan(), "new")),
        };

        foreach (var (name, byItem, change) in cases)
        {
            var set = Create(out var keyComparer, out var itemComparer);

            if (byItem)
                itemComparer.OnEquals = () => set.RemoveItem("one");
            else
                keyComparer.OnEquals = () => set.RemoveGroup("a");

            ShouldThrowChanged(name, () => change(set));

            // The change that the comparer made stands, and nothing else happened.
            if (byItem)
                Model(("a", ["two"]), ("b", ["three"])).ShouldMatch(set);
            else
                Model(("b", ["three"])).ShouldMatch(set);

            keyComparer.CreateCount.ShouldBe(0, name);
        }
    }

    [TestMethod]
    public void KeyLookupAddWhoseComparerChangesTheSetWhileItCreatesTheKeyThrowsAndAddsNothing()
    {
        var adds = new (string Name, Action<GroupedSet<string, string>> Add)[] {
            ("Add", s => s.GetAlternateKeyLookup<ReadOnlySpan<char>>().Add("c".AsSpan(), "new")),
            ("TryAdd", s => s.GetAlternateKeyLookup<ReadOnlySpan<char>>().TryAdd("c".AsSpan(), "new")),
            ("AddOrMove of a new item", s => s.GetAlternateKeyLookup<ReadOnlySpan<char>>().AddOrMove("c".AsSpan(), "new")),
            ("AddOrMove of an item in the set", s => s.GetAlternateKeyLookup<ReadOnlySpan<char>>().AddOrMove("c".AsSpan(), "one")),
        };

        foreach (var (name, add) in adds)
        {
            var set = Create(out var keyComparer, out _);
            keyComparer.OnCreate = () => set.Add("b", "four");

            ShouldThrowChanged(name, () => add(set));
            Model(("a", ["one", "two"]), ("b", ["three", "four"])).ShouldMatch(set);
        }
    }

    [TestMethod]
    public void ItemLookupMembersThatChangeTheSetThrowIfItChangedDuringTheirLookup()
    {
        var cases = new (string Name, Action<GroupedSet<string, string>> Change)[] {
            ("Remove", s => s.GetAlternateItemLookup<ReadOnlySpan<char>>().Remove("a", "one".AsSpan())),
            ("RemoveItem", s => s.GetAlternateItemLookup<ReadOnlySpan<char>>().RemoveItem("one".AsSpan())),
            ("RemoveItem(out, out)", s => s.GetAlternateItemLookup<ReadOnlySpan<char>>().RemoveItem("one".AsSpan(), out _, out _)),
            ("Add", s => s.GetAlternateItemLookup<ReadOnlySpan<char>>().Add("a", "one".AsSpan())),
            ("TryAdd", s => s.GetAlternateItemLookup<ReadOnlySpan<char>>().TryAdd("b", "one".AsSpan())),
            ("TryAdd(out)", s => s.GetAlternateItemLookup<ReadOnlySpan<char>>().TryAdd("b", "one".AsSpan(), out _)),
            ("AddOrMove", s => s.GetAlternateItemLookup<ReadOnlySpan<char>>().AddOrMove("b", "one".AsSpan())),
        };

        foreach (var (name, change) in cases)
        {
            var set = Create(out _, out var itemComparer);
            itemComparer.OnEquals = () => set.RemoveItem("one");

            ShouldThrowChanged(name, () => change(set));

            Model(("a", ["two"]), ("b", ["three"])).ShouldMatch(set);
            itemComparer.CreateCount.ShouldBe(0, name);
        }
    }

    [TestMethod]
    public void ItemLookupAddWhoseComparerChangesTheSetWhileItCreatesTheItemThrowsAndAddsNothing()
    {
        var adds = new (string Name, Action<GroupedSet<string, string>> Add)[] {
            ("Add", s => s.GetAlternateItemLookup<ReadOnlySpan<char>>().Add("a", "new".AsSpan())),
            ("Add to a new group", s => s.GetAlternateItemLookup<ReadOnlySpan<char>>().Add("c", "new".AsSpan())),
            ("TryAdd", s => s.GetAlternateItemLookup<ReadOnlySpan<char>>().TryAdd("a", "new".AsSpan())),
            ("AddOrMove", s => s.GetAlternateItemLookup<ReadOnlySpan<char>>().AddOrMove("a", "new".AsSpan())),
        };

        foreach (var (name, add) in adds)
        {
            var set = Create(out _, out var itemComparer);
            itemComparer.OnCreate = () => set.Add("b", "four");

            ShouldThrowChanged(name, () => add(set));
            Model(("a", ["one", "two"]), ("b", ["three", "four"])).ShouldMatch(set);
        }
    }

    [TestMethod]
    public void RemoveThrowsIfTheKeyComparisonAfterItsLookupChangesTheSet()
    {
        // The members that compare the key of the item's group after they have looked the item up. The items are all in one bucket chain, three, two, one, and
        // the comparison takes two, the entry before one in the chain, out of the set.
        var cases = new (string Name, Action<GroupedSet<string, string>> Change)[] {
            ("Key lookup Remove", s => s.GetAlternateKeyLookup<ReadOnlySpan<char>>().Remove("a".AsSpan(), "one")),
            ("Item lookup Remove", s => s.GetAlternateItemLookup<ReadOnlySpan<char>>().Remove("a", "one".AsSpan())),
        };

        foreach (var (name, change) in cases)
        {
            var set = Create(out var keyComparer, out _, itemsInOneBucket: true);
            keyComparer.OnEquals = () => set.RemoveItem("two");

            ShouldThrowChanged(name, () => change(set));
            Model(("a", ["one"]), ("b", ["three"])).ShouldMatch(set);
        }
    }

    /// <summary>
    /// An ordinal comparer of strings that spans can be looked up with, whose next comparison and whose next creation of a string each run an action first,
    /// once, and which can give every string the same hash code.
    /// </summary>
    private sealed class HookComparer : IEqualityComparer<string>, IAlternateEqualityComparer<ReadOnlySpan<char>, string>
    {
        public Action? OnEquals { get; set; }

        public Action? OnCreate { get; set; }

        public int CreateCount { get; private set; }

        public bool SameHashCodes { get; init; }

        public bool Equals(string? x, string? y)
        {
            RunOnce();
            return string.Equals(x, y, StringComparison.Ordinal);
        }

        public bool Equals(ReadOnlySpan<char> alternate, string other)
        {
            RunOnce();
            return alternate.SequenceEqual(other.AsSpan());
        }

        public int GetHashCode(string obj) => GetHashCode(obj.AsSpan());

        public int GetHashCode(ReadOnlySpan<char> alternate) => SameHashCodes ? 0 : string.GetHashCode(alternate);

        public string Create(ReadOnlySpan<char> alternate)
        {
            CreateCount++;

            var action = OnCreate;
            OnCreate = null;
            action?.Invoke();

            return alternate.ToString();
        }

        private void RunOnce()
        {
            var action = OnEquals;
            OnEquals = null;
            action?.Invoke();
        }
    }
}

#endif
