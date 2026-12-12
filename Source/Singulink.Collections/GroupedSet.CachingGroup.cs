using System.Diagnostics;

namespace Singulink.Collections;

/// <content>
/// Contains the CachingGroup implementation for GroupedSet.
/// </content>
partial class GroupedSet<TKey, TItem>
{
    /// <summary>
    /// Represents a view of one group of a <see cref="GroupedSet{TKey, TItem}"/> that is a reference type and remembers where the group is in the grouped
    /// set.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A caching group is a live view of the grouped set and not a copy of the items: it always has the items that the group has at that moment, and it has
    /// no items while the grouped set has no group with its key. Items are added to and removed from the group through it as through a <see
    /// cref="Group"/>: adding an item to a group that is not in the grouped set adds the group, removing the last item of a group removes it, and an item
    /// that is in a different group cannot be added.</para>
    /// <para>
    /// It is what <see cref="Group.AsCaching"/> returns, and what the grouped set gives through the dictionary interfaces that it implements, which need a
    /// reference type. Where a <see cref="Group"/> looks the group up by its key with every call, a caching group goes to where it found the group the last
    /// time, and only looks the key up again if the group is no longer there. That saves hashing the key, at the cost of the object, so it pays for a group
    /// that is used many times. A caching group stays valid however the grouped set changes.</para>
    /// </remarks>
    [DebuggerDisplay("Key = {Key}, Count = {Count}")]
    public sealed partial class CachingGroup : ReadOnlyCachingGroup, IKeyedSet<TKey, TItem>
    {
        private ReadOnlyCachingGroup? _readOnly;

        internal CachingGroup(GroupedSet<TKey, TItem> set, TKey key, int groupIndex) : base(set, key, groupIndex) { }

        /// <summary>
        /// Adds the specified item to the group.
        /// </summary>
        /// <param name="item">The item to add.</param>
        /// <returns><see langword="true"/> if the item was added, or <see langword="false"/> if the group already contains it.</returns>
        /// <remarks>
        /// The item becomes the last item of the group, and the group is added to the grouped set with the <see cref="ReadOnlyCachingGroup.Key"/> if it is
        /// not in it.
        /// </remarks>
        /// <exception cref="ArgumentException">The grouped set already contains <paramref name="item"/> in a different group.</exception>
        public bool Add(TItem item)
        {
            var set = _set;
            int version = set._version;
            int itemIndex = set.FindItem(item, out int itemHashCode);
            int groupIndex = GetGroupIndex(out int groupHashCode);

            if (itemIndex >= 0)
            {
                set.ThrowIfInOtherGroup(version, itemIndex, groupIndex);
                return false;
            }

            _groupIndex = set.InsertItem(version, groupIndex, _key, groupHashCode, item, itemHashCode);
            return true;
        }

        /// <summary>
        /// Returns a read-only view of the group, through which the grouped set cannot be changed.
        /// </summary>
        /// <remarks>
        /// The same view is returned every time. It is created the first time it is asked for.
        /// </remarks>
        public ReadOnlyCachingGroup AsReadOnly() => _readOnly ??= new ReadOnlyCachingGroup(_set, _key, _groupIndex);

        /// <summary>
        /// Removes all the items of the group, and with them the group, from the grouped set.
        /// </summary>
        public void Clear()
        {
            var set = _set;
            int version = set._version;
            int groupIndex = GetGroupIndex();

            if (groupIndex >= 0)
                set.RemoveGroupAt(version, groupIndex);
        }

        /// <summary>
        /// Removes the items of the specified collection from the group.
        /// </summary>
        /// <param name="other">The collection of items to remove.</param>
        /// <remarks>
        /// An item that is not in the group is skipped, whether it is in a different group or not in the grouped set. The group is removed from the
        /// grouped set with its last item. If an exception is thrown part way, the items that were removed up to then stay removed.
        /// </remarks>
        public void ExceptWith(IEnumerable<TItem> other) => _set.ExceptGroupWith(_key, other);

        /// <summary>
        /// Removes the items from the group that are not in the specified collection.
        /// </summary>
        /// <param name="other">The collection of items to keep.</param>
        /// <remarks>
        /// The other collection is copied to a set first, unless it is a <see cref="HashSet{T}"/> with the item comparer of the grouped set. The group is
        /// removed from the grouped set with its last item. If an exception is thrown part way, the items that were removed up to then stay removed.
        /// </remarks>
        public void IntersectWith(IEnumerable<TItem> other) => _set.IntersectGroupWith(_key, other);

        /// <summary>
        /// Removes the specified item from the group.
        /// </summary>
        /// <param name="item">The item to remove.</param>
        /// <returns><see langword="true"/> if the item was found in the group and removed, otherwise <see langword="false"/>.</returns>
        /// <remarks>
        /// An item that is in a different group stays where it is. The group is removed from the grouped set with its last item.
        /// </remarks>
        public bool Remove(TItem item) => _set.Remove(_key, item);

        /// <summary>
        /// Changes the group to have the items that are either in it or in the specified collection, but not in both: the items of the collection that the
        /// group contains are removed from it, and the others are added to it.
        /// </summary>
        /// <param name="other">The collection to compare to the group's items.</param>
        /// <remarks>
        /// The other collection is copied to a set first, unless it is a <see cref="HashSet{T}"/> with the item comparer of the grouped set. The items
        /// that are added become the last items of the group. The group is added to the grouped set with its first item and removed with its last. No
        /// changes are made if any of the items cannot be added.
        /// </remarks>
        /// <exception cref="ArgumentException">The grouped set already contains an item of <paramref name="other"/> in a different group, or <paramref
        /// name="other"/> has a <see langword="null"/> item.</exception>
        public void SymmetricExceptWith(IEnumerable<TItem> other) => _set.SymmetricExceptGroupWith(_key, other);

        /// <summary>
        /// Adds the items of the specified collection to the group.
        /// </summary>
        /// <param name="other">The collection of items to add.</param>
        /// <remarks>
        /// An item that the group already contains is skipped. The items that are added become the last items of the group in the order they are given,
        /// and the group is added to the grouped set if it is not in it. No changes are made if any of the items cannot be added.
        /// </remarks>
        /// <exception cref="ArgumentException">The grouped set already contains an item of <paramref name="other"/> in a different group, or <paramref
        /// name="other"/> has a <see langword="null"/> item.</exception>
        public void UnionWith(IEnumerable<TItem> other) => _set.UnionGroupWith(_key, other);

        #region Explicit Interface Implementations

        /// <summary>
        /// Gets a value indicating whether the group is read-only. Always returns <see langword="false"/>.
        /// </summary>
        bool ICollection<TItem>.IsReadOnly => false;

        /// <inheritdoc cref="Add(TItem)"/>
        void ICollection<TItem>.Add(TItem item) => Add(item);

        #endregion
    }
}
