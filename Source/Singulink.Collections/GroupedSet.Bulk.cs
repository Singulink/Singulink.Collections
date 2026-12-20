using System.Buffers;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Singulink.Collections;

/// <content>
/// Contains the operations of GroupedSet that take several items at once.
/// </content>
partial class GroupedSet<TKey, TItem>
{
    /// <summary>
    /// Puts each of the specified items in the group with the specified key, adding the items that are not in the set and moving the ones that are in a
    /// different group.
    /// </summary>
    /// <param name="key">The key of the group that the items are in when the method returns.</param>
    /// <param name="items">The items to add or move.</param>
    /// <returns>The number of items that were added or moved, which leaves out the ones that were in the group already.</returns>
    /// <remarks>
    /// <para>
    /// The items that are added or moved become the last items of the group in the order they are given, and the group is added to the set if it is not in
    /// it. An item that is in the group already stays where it is. A group that loses its last item is removed. If no item is added or moved then no
    /// changes are made to the set.</para>
    /// <para>
    /// The items can come from the set itself, such as from <see cref="Items"/> or from a query over one of its groups. Passing a group of this set moves
    /// all of its items as <see cref="MoveGroup(TKey, TKey)"/> does.</para>
    /// <para>
    /// No changes are made if <paramref name="items"/> has a <see langword="null"/> item. If a comparer throws part way, the items that were added or
    /// moved up to then stay where they were put.</para>
    /// </remarks>
    /// <exception cref="ArgumentException"><paramref name="items"/> has a <see langword="null"/> item.</exception>
    public int AddOrMoveRange(TKey key, IEnumerable<TItem> items)
    {
        // A group of this set is moved as a whole, which is the same in the end and takes no copy of its items.
        if (IsGroupOfThisSet(items, out var fromKey))
            return MoveGroup(fromKey, key);

        // The items are read before anything is looked up: reading them is code of the caller.
        using var source = SourceItems.Read(items);

        if (source.Span.IsEmpty)
            return 0;

        ThrowIfAnyNull(source.Span, nameof(items));

        int version = _version;
        int groupIndex = FindGroup(key, out int groupHashCode);

        return AddOrMoveItems(version, groupIndex, key, groupHashCode, source.Span);
    }

    /// <summary>
    /// Attempts to add each of the specified items to the group with the specified key.
    /// </summary>
    /// <param name="key">The key of the group that the items are added to.</param>
    /// <param name="items">The items to add.</param>
    /// <returns>The number of items that were added.</returns>
    /// <remarks>
    /// <para>
    /// An item that is already in the set, in the specified group or in a different one, is skipped and stays where it is. The items that are added become
    /// the last items of the group in the order they are given, and the group is added to the set if it is not in it. If no item is added then no changes
    /// are made to the set.</para>
    /// <para>
    /// The items can come from a query over the set itself.</para>
    /// <para>
    /// No changes are made if <paramref name="items"/> has a <see langword="null"/> item. If a comparer throws part way, the items that were added up to
    /// then stay in the set.</para>
    /// </remarks>
    /// <exception cref="ArgumentException"><paramref name="items"/> has a <see langword="null"/> item.</exception>
    public int TryAddRange(TKey key, IEnumerable<TItem> items)
    {
        // Every item of a group of this set is in the set already.
        if (IsGroupOfThisSet(items, out _))
            return 0;

        // The items are read before anything is looked up: reading them is code of the caller.
        using var source = SourceItems.Read(items);

        if (source.Span.IsEmpty)
            return 0;

        ThrowIfAnyNull(source.Span, nameof(items));

        int version = _version;
        int groupIndex = FindGroup(key, out int groupHashCode);

        return AddItems(version, groupIndex, key, groupHashCode, source.Span, nameof(items), skipItemsOfOtherGroups: true);
    }

    /// <summary>
    /// Adds the items of a collection to the group with the specified key, for the views of the group: an item that the group has is skipped, and an
    /// item that is in a different group is an error. Every item is checked before any is added.
    /// </summary>
    private void UnionGroupWith(TKey key, IEnumerable<TItem> other)
    {
        // The items are read before anything is looked up: reading them is code of the caller.
        using var source = SourceItems.Read(other);

        if (source.Span.IsEmpty)
            return;

        int version = _version;
        int groupIndex = FindGroup(key, out int groupHashCode);

        foreach (var item in source.Span)
            ThrowIfNotAddable(version, groupIndex, item, nameof(other));

        AddItems(version, groupIndex, key, groupHashCode, source.Span, nameof(other), skipItemsOfOtherGroups: false);
    }

    /// <summary>
    /// Removes the items of a collection from the group with the specified key, for the views of the group. The items that are not in the group are
    /// skipped.
    /// </summary>
    private void ExceptGroupWith(TKey key, IEnumerable<TItem> other)
    {
        // The items are read first: they can be a view of the group itself.
        using var source = SourceItems.Read(other);

        foreach (var item in source.Span)
        {
            // A null item is in no group.
            if (typeof(TItem).IsValueType || item is not null)
                Remove(key, item);
        }
    }

    /// <summary>
    /// Removes the items that are not in a collection from the group with the specified key, for the views of the group.
    /// </summary>
    private void IntersectGroupWith(TKey key, IEnumerable<TItem> other)
    {
        // The collection is read first: it can be a view of the group itself.
        var itemsToKeep = SetComparisons.ToHashSet(other, ItemComparer);

        int version = _version;
        int groupIndex = FindGroup(key, out _);

        if (groupIndex < 0)
            return;

        ThrowIfChangedSince(version);
        int nextIndex = _groupEntries[groupIndex].First;

        while (nextIndex >= 0)
        {
            int itemIndex = nextIndex;
            var item = _itemEntries[itemIndex].Item;

            // The index of the next item is read before this one is removed. The group goes with its last item, which has no next one.
            nextIndex = _itemEntries[itemIndex].Next;

            if (!itemsToKeep.Contains(item))
            {
                RemoveItemAt(version, itemIndex);
                version = _version;
            }
        }
    }

    /// <summary>
    /// Removes the items of a collection that the group with the specified key has and adds the others to it, for the views of the group. An item that
    /// is in a different group is an error. Every item is checked before any is removed or added.
    /// </summary>
    private void SymmetricExceptGroupWith(TKey key, IEnumerable<TItem> other)
    {
        // The collection is made a set, in which an item counts once however often the collection has it. That also reads it first: it can be a view of
        // the group itself.
        var items = SetComparisons.ToHashSet(other, ItemComparer);

        if (items.Count == 0)
            return;

        int version = _version;
        int groupIndex = FindGroup(key, out _);

        foreach (var item in items)
            ThrowIfNotAddable(version, groupIndex, item, nameof(other));

        foreach (var item in items)
        {
            if (!Remove(key, item))
                Add(key, item);
        }
    }

    /// <summary>
    /// Throws if any of the specified items is <see langword="null"/>, for a method that takes several items and checks them before it changes anything.
    /// </summary>
    private static void ThrowIfAnyNull(ReadOnlySpan<TItem> items, string paramName)
    {
        // A value type is not compared with null, which would box it in code that is not optimized.
        if (typeof(TItem).IsValueType)
            return;

        foreach (var item in items)
        {
            if (item is null)
                Throw.NullItem(paramName);
        }
    }

    /// <summary>
    /// Throws if the specified item cannot be in the group at the specified index, which is negative for a group that is not in the set: if it is
    /// <see langword="null"/> or in a different group. An item that the group has, or that is not in the set, passes.
    /// </summary>
    /// <remarks>
    /// It has no injected null check: a null item is reported for the parameter of the caller that the items came through.
    /// </remarks>
    [RuntimeNullables.NullChecks(false)]
    private void ThrowIfNotAddable(int version, int groupIndex, TItem item, string paramName)
    {
        // A value type is not compared with null, which would box it in code that is not optimized.
        if (!typeof(TItem).IsValueType && item is null)
            Throw.NullItem(paramName);

        int itemIndex = FindItem(item, out _);

        if (itemIndex >= 0)
            ThrowIfInOtherGroup(version, itemIndex, groupIndex);
    }

    /// <summary>
    /// Determines whether the specified items are a view of a group of this set, of any of the types that a group is given as, and gets the key of the
    /// view.
    /// </summary>
    private bool IsGroupOfThisSet(IEnumerable<TItem> items, [MaybeNullWhen(false)] out TKey key)
    {
        switch (items)
        {
            case ReadOnlyCachingGroup group when group.Owner == this:
                key = group.Key;
                return true;
            case Group group when group.Owner == this:
                key = group.Key;
                return true;
            case ReadOnlyGroup group when group.Owner == this:
                key = group.Key;
                return true;
            default:
                key = default;
                return false;
        }
    }

    /// <summary>
    /// Adds the items that are not in the set to the end of the group at the specified index, or of a new group if the index is negative, and returns the
    /// number of items that were added. An item that the group has is skipped. An item that is in a different group is skipped too or is an error, as
    /// specified. What was added stays if it fails part way.
    /// </summary>
    private int AddItems(
        int version, int groupIndex, TKey key, int groupHashCode, ReadOnlySpan<TItem> items, string paramName, bool skipItemsOfOtherGroups)
    {
        ThrowIfChangedSince(version);

        int added = 0;

        try
        {
            foreach (var item in items)
            {
                // A value type is not compared with null, which would box it in code that is not optimized.
                if (!typeof(TItem).IsValueType && item is null)
                    Throw.NullItem(paramName);

                int itemIndex = FindItem(item, out int itemHashCode);
                ThrowIfChangedSince(version);

                if (itemIndex >= 0)
                {
                    if (!skipItemsOfOtherGroups && _itemEntries[itemIndex].Group != groupIndex)
                        Throw.ItemAlreadyInOtherGroup();

                    continue;
                }

                EnsureRoomForItem(groupIndex);

                // The version changes once, with the first item that is added.
                if (added == 0)
                    version = ++_version;

                groupIndex = InsertItemCore(groupIndex, key, groupHashCode, item, itemHashCode);
                added++;
            }
        }
        finally
        {
            DebugCheck();
        }

        return added;
    }

    /// <summary>
    /// Puts items in the group at the specified index, or in a new group if the index is negative: the ones that are not in the set are added and the
    /// ones that are in another group are moved. Returns the number of items that were added or moved. What was done stays if it fails part way.
    /// </summary>
    private int AddOrMoveItems(int version, int groupIndex, TKey key, int groupHashCode, ReadOnlySpan<TItem> items)
    {
        ThrowIfChangedSince(version);

        int changed = 0;

        try
        {
            foreach (var item in items)
            {
                if (!typeof(TItem).IsValueType && item is null)
                    Throw.NullItem(nameof(items));

                int itemIndex = FindItem(item, out int itemHashCode);
                ThrowIfChangedSince(version);

                if (itemIndex < 0)
                {
                    EnsureRoomForItem(groupIndex);

                    // The version changes once, with the first item that is added or moved.
                    if (changed == 0)
                        version = ++_version;

                    groupIndex = InsertItemCore(groupIndex, key, groupHashCode, item, itemHashCode);
                }
                else
                {
                    int oldGroupIndex = _itemEntries[itemIndex].Group;

                    if (oldGroupIndex == groupIndex)
                        continue;

                    EnsureRoomForMove(oldGroupIndex, groupIndex);

                    if (changed == 0)
                        version = ++_version;

                    groupIndex = MoveItemCore(itemIndex, groupIndex, key, groupHashCode);
                }

                changed++;
            }
        }
        finally
        {
            DebugCheck();
        }

        return changed;
    }

    /// <summary>
    /// The items that a caller gave as a sequence, as a span that stays the same while the set is changed.
    /// </summary>
    /// <remarks>
    /// An array is read where it is, and so is a <see cref="List{T}"/> on the targets where a list gives a span: neither can be a view of the set. Only
    /// the exact list type is taken as such, since a derived type can implement the collection interfaces again. Everything else is copied first, as the
    /// bulk operations of the collection dictionaries do: the sequence may be a view of this set, or a query over one, which must be read before the set
    /// changes under it. A collection that knows its count is copied to a buffer from the pool, which is given back when this is disposed.
    /// </remarks>
    private ref struct SourceItems
    {
        private TItem[]? _rented;
        private int _count;

        private ReadOnlySpan<TItem> _span;

        public readonly ReadOnlySpan<TItem> Span => _span;

        public static SourceItems Read(IEnumerable<TItem> items)
        {
            SourceItems source = default;

            if (items is TItem[] array)
            {
                source._span = array;
            }
            else if (items.GetType() == typeof(List<TItem>))
            {
#if NET
                source._span = CollectionsMarshal.AsSpan(Unsafe.As<List<TItem>>(items));
#else
                // The list has no span to give here, so it is copied like any other collection.
                source.Copy((List<TItem>)items);
#endif
            }
            else if (items is ICollection<TItem> collection)
            {
                source.Copy(collection);
            }
            else
            {
                source._span = items.ToArray();
            }

            return source;
        }

        public void Dispose()
        {
            var rented = _rented;

            if (rented is null)
                return;

            _rented = null;
            _span = default;

#if !NETSTANDARD2_0
            if (RuntimeHelpers.IsReferenceOrContainsReferences<TItem>())
#endif
            {
                Array.Clear(rented, 0, _count);
            }

            ArrayPool<TItem>.Shared.Return(rented);
        }

        private void Copy(ICollection<TItem> collection)
        {
            int count = collection.Count;

            if (count == 0)
                return;

            var rented = ArrayPool<TItem>.Shared.Rent(count);

            try
            {
                collection.CopyTo(rented, 0);
            }
            catch
            {
                // What it holds is not known then, so all of it is cleared.
                ArrayPool<TItem>.Shared.Return(rented, clearArray: true);
                throw;
            }

            _rented = rented;
            _count = count;
            _span = rented.AsSpan(0, count);
        }
    }
}
