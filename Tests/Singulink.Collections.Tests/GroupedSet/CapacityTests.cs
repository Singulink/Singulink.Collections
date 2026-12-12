namespace Singulink.Collections.Tests.GroupedSet;

[PrefixTestClass]
public class CapacityTests
{
    private static void Fill(GroupedSet<int, int> set, GroupedSetModel<int, int> model, int groupCount, int itemsPerGroup, int firstItem = 0)
    {
        // Items go to the groups in turn, so that the items of a group end up apart from each other.
        for (int i = 0; i < groupCount * itemsPerGroup; i++)
        {
            set.Add(i % groupCount, firstItem + i);
            model.Add(i % groupCount, firstItem + i);
        }
    }

    [TestMethod]
    public void ConstructorSetsCapacities()
    {
        var set = new GroupedSet<int, int>(10, 100);

        set.GroupCapacity.ShouldBe(10);
        set.ItemCapacity.ShouldBe(100);
        set.ItemCount.ShouldBe(0);

        var model = new GroupedSetModel<int, int>();
        Fill(set, model, 10, 10);

        // Nothing grew.
        set.GroupCapacity.ShouldBe(10);
        set.ItemCapacity.ShouldBe(100);
        model.ShouldMatch(set);

        set.Add(10, 1000);
        set.GroupCapacity.ShouldBeGreaterThan(10);
        set.ItemCapacity.ShouldBeGreaterThan(100);
        model.Add(10, 1000);
        model.ShouldMatch(set);
    }

    [TestMethod]
    public void GrowsFromEmptyThroughManySizes()
    {
        var set = new GroupedSet<int, int>();
        var model = new GroupedSetModel<int, int>();
        int lastItemCapacity = 0;
        int growths = 0;

        for (int i = 0; i < 3000; i++)
        {
            set.Add(i % 37, i);
            model.Add(i % 37, i);

            if (set.ItemCapacity != lastItemCapacity)
            {
                // Everything is still in place right after each growth.
                model.ShouldMatch(set);
                lastItemCapacity = set.ItemCapacity;
                growths++;
            }
        }

        growths.ShouldBeGreaterThan(5);
        set.ItemCapacity.ShouldBeGreaterThanOrEqualTo(3000);
        set.GroupCapacity.ShouldBeGreaterThanOrEqualTo(37);
        model.ShouldMatch(set);
    }

    [TestMethod]
    public void RemoveGroupWhileGrowing()
    {
        var set = new GroupedSet<int, int>();
        var model = new GroupedSetModel<int, int>();
        int nextItem = 0;

        // Each round adds more than it removes, so the tables keep growing while whole groups are taken out of the middle of them.
        for (int round = 0; round < 60; round++)
        {
            for (int i = 0; i < 40; i++)
            {
                int group = (round * 3) + (i % 5);
                set.Add(group, nextItem);
                model.Add(group, nextItem);
                nextItem++;
            }

            int removedGroup = (round * 3) + 1;
            set.RemoveGroup(removedGroup).ShouldBeTrue();
            model.RemoveGroup(removedGroup);

            model.ShouldMatch(set);
        }

        set.ItemCount.ShouldBe(model.Items.Count);
        set.ItemCount.ShouldBeGreaterThan(1000);
    }

    [TestMethod]
    public void RemoveGroupAfterGrowth()
    {
        var set = new GroupedSet<int, int>();
        var model = new GroupedSetModel<int, int>();
        Fill(set, model, 50, 40);

        int itemCapacity = set.ItemCapacity;
        int groupCapacity = set.GroupCapacity;

        for (int group = 0; group < 50; group += 2)
        {
            set.RemoveGroup(group).ShouldBeTrue();
            model.RemoveGroup(group);
            model.ShouldMatch(set);
        }

        set.ItemCount.ShouldBe(1000);
        set.Count.ShouldBe(25);

        // Removing never changes the capacities.
        set.ItemCapacity.ShouldBe(itemCapacity);
        set.GroupCapacity.ShouldBe(groupCapacity);
    }

    [TestMethod]
    public void FreedEntriesAreReusedBeforeTheTablesGrow()
    {
        var set = new GroupedSet<int, int>(8, 64);
        var model = new GroupedSetModel<int, int>();
        Fill(set, model, 8, 8);

        set.ItemCount.ShouldBe(64);
        set.ItemCapacity.ShouldBe(64);
        set.GroupCapacity.ShouldBe(8);

        int nextItem = 1000;

        for (int round = 0; round < 50; round++)
        {
            // Take out a whole group and single items of other groups, then put as many items back under other groups.
            int removedGroup = round % 8;
            int removed = set.GetItemCount(removedGroup);
            set.RemoveGroup(removedGroup);
            model.RemoveGroup(removedGroup);

            foreach (int item in set[set.Keys.First()].ToArray().Take(2))
            {
                set.RemoveItem(item).ShouldBeTrue();
                model.Remove(item);
                removed++;
            }

            model.ShouldMatch(set);

            for (int i = 0; i < removed; i++)
            {
                int group = 100 + ((round + i) % 8);

                // The group table has eight entries, so only add a new group when there is room for one.
                if (!set.ContainsKey(group) && set.Count == 8)
                    group = set.Keys.First();

                set.Add(group, nextItem);
                model.Add(group, nextItem);
                nextItem++;
            }

            set.ItemCount.ShouldBe(64);
            model.ShouldMatch(set);
        }

        // The set held 64 items in at most 8 groups all along, so it never needed more room.
        set.ItemCapacity.ShouldBe(64);
        set.GroupCapacity.ShouldBe(8);
    }

    [TestMethod]
    public void EmptiedSetStartsOver()
    {
        var set = new GroupedSet<int, int>(4, 16);
        var model = new GroupedSetModel<int, int>();

        for (int round = 0; round < 10; round++)
        {
            Fill(set, model, 4, 4, round * 100);
            model.ShouldMatch(set);

            // Empty it in a different way each round.
            switch (round % 3)
            {
                case 0:
                    foreach (int item in set.Items.ToArray())
                        set.RemoveItem(item).ShouldBeTrue();

                    break;
                case 1:
                    foreach (int group in set.Keys.ToArray())
                        set.RemoveGroup(group).ShouldBeTrue();

                    break;
                default:
                    set.Clear();
                    break;
            }

            model.Clear();
            model.ShouldMatch(set);
        }

        set.ItemCapacity.ShouldBe(16);
        set.GroupCapacity.ShouldBe(4);
    }

    [TestMethod]
    public void EnsureCapacityGrowsOnlyWhatIsTooSmall()
    {
        var set = new GroupedSet<int, int>();
        var model = new GroupedSetModel<int, int>();
        Fill(set, model, 3, 3);

        int groupCapacity = set.GroupCapacity;
        int itemCapacity = set.ItemCapacity;

        set.EnsureCapacity(0, 0);
        set.EnsureCapacity(groupCapacity, itemCapacity);
        set.GroupCapacity.ShouldBe(groupCapacity);
        set.ItemCapacity.ShouldBe(itemCapacity);

        set.EnsureCapacity(100, 0);
        set.GroupCapacity.ShouldBe(100);
        set.ItemCapacity.ShouldBe(itemCapacity);
        model.ShouldMatch(set);

        set.EnsureCapacity(0, 1000);
        set.GroupCapacity.ShouldBe(100);
        set.ItemCapacity.ShouldBe(1000);
        model.ShouldMatch(set);

        // A capacity just past the current one, which keeps the same buckets.
        set.EnsureCapacity(101, 1001);
        set.GroupCapacity.ShouldBe(101);
        set.ItemCapacity.ShouldBe(1001);
        model.ShouldMatch(set);

        Fill(set, model, 90, 10, 5000);
        set.GroupCapacity.ShouldBe(101);
        set.ItemCapacity.ShouldBe(1001);
        model.ShouldMatch(set);

        Should.Throw<ArgumentOutOfRangeException>(() => set.EnsureCapacity(-1, 0)).ParamName.ShouldBe("groupCapacity");
        Should.Throw<ArgumentOutOfRangeException>(() => set.EnsureCapacity(0, -1)).ParamName.ShouldBe("itemCapacity");
    }

    [TestMethod]
    public void EnsureCapacityWithFreeEntries()
    {
        var set = new GroupedSet<int, int>();
        var model = new GroupedSetModel<int, int>();
        Fill(set, model, 6, 6);

        set.RemoveGroup(2);
        set.RemoveItem(0);
        set.RemoveItem(35);
        model.RemoveGroup(2);
        model.Remove(0);
        model.Remove(35);

        set.EnsureCapacity(500, 500);
        model.ShouldMatch(set);

        // The free entries are still used first.
        Fill(set, model, 20, 5, 1000);
        model.ShouldMatch(set);
        set.ItemCapacity.ShouldBe(500);
    }

    [TestMethod]
    public void TrimExcessSetsCapacitiesToCounts()
    {
        var set = new GroupedSet<int, int>(100, 1000);
        var model = new GroupedSetModel<int, int>();
        Fill(set, model, 7, 9);

        set.RemoveGroup(3);
        set.RemoveItem(0);
        model.RemoveGroup(3);
        model.Remove(0);

        set.TrimExcess();

        set.GroupCapacity.ShouldBe(6);
        set.ItemCapacity.ShouldBe(53);
        set.ItemCount.ShouldBe(53);
        model.ShouldMatch(set);

        // It grows again from there.
        Fill(set, model, 30, 3, 5000);
        model.ShouldMatch(set);

        // Trimming a set that is trimmed already changes nothing, so enumerators stay valid.
        set.TrimExcess();
        using var enumerator = set.GetEnumerator();
        set.TrimExcess();
        enumerator.MoveNext().ShouldBeTrue();
        model.ShouldMatch(set);
    }

    [TestMethod]
    public void TrimExcessToSpecifiedCapacities()
    {
        var set = new GroupedSet<int, int>();
        var model = new GroupedSetModel<int, int>();
        Fill(set, model, 5, 5);

        set.TrimExcess(40, 300);
        set.GroupCapacity.ShouldBe(40);
        set.ItemCapacity.ShouldBe(300);
        model.ShouldMatch(set);

        set.TrimExcess(5, 25);
        set.GroupCapacity.ShouldBe(5);
        set.ItemCapacity.ShouldBe(25);
        model.ShouldMatch(set);

        Should.Throw<ArgumentOutOfRangeException>(() => set.TrimExcess(4, 25)).ParamName.ShouldBe("groupCapacity");
        Should.Throw<ArgumentOutOfRangeException>(() => set.TrimExcess(5, 24)).ParamName.ShouldBe("itemCapacity");
        Should.Throw<ArgumentOutOfRangeException>(() => set.TrimExcess(-1, 25));
        model.ShouldMatch(set);
    }

    [TestMethod]
    public void TrimExcessOfEmptySetReleasesTheTables()
    {
        var set = new GroupedSet<int, int>(10, 100);
        var model = new GroupedSetModel<int, int>();
        Fill(set, model, 3, 3);
        set.Clear();
        model.Clear();

        set.TrimExcess();

        set.GroupCapacity.ShouldBe(0);
        set.ItemCapacity.ShouldBe(0);
        model.ShouldMatch(set);

        Fill(set, model, 3, 3);
        model.ShouldMatch(set);
    }

    [TestMethod]
    public void EmptySetsShareNothingThatAnotherSetChanges()
    {
        // Sets without capacity start with the same empty bucket array, which adding to one of them must not touch.
        var first = new GroupedSet<int, int>();
        var second = new GroupedSet<int, int>();
        var third = new GroupedSet<int, int>(5, 50);
        third.Add(1, 1);
        third.Clear();
        third.TrimExcess();

        first.Add(1, 1);
        first.Add(2, 2);

        second.ContainsItem(1).ShouldBeFalse();
        second.ContainsKey(1).ShouldBeFalse();
        second.ItemCount.ShouldBe(0);
        third.ContainsItem(1).ShouldBeFalse();
        third.ContainsKey(2).ShouldBeFalse();

        third.Add(3, 3);
        second.ContainsItem(3).ShouldBeFalse();
        first.ContainsItem(3).ShouldBeFalse();
        new GroupedSet<int, int>().ContainsItem(3).ShouldBeFalse();
    }
}
