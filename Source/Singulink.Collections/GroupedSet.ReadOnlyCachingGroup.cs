using System.Collections;
using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace Singulink.Collections;

/// <content>
/// Contains the ReadOnlyCachingGroup implementation for GroupedSet.
/// </content>
partial class GroupedSet<TKey, TItem>
{
    /// <summary>
    /// Represents a read-only view of one group of a <see cref="GroupedSet{TKey, TItem}"/> that is a reference type and remembers where the group is in
    /// the grouped set.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A caching group is a live view of the grouped set and not a copy of the items: it always has the items that the group has at that moment, and it has
    /// no items while the grouped set has no group with its key. The grouped set cannot be changed through it. The items are enumerated in the order they
    /// were added to the group.</para>
    /// <para>
    /// It is what <see cref="ReadOnlyGroup.AsCaching"/> returns, and what a <see cref="ReadOnlyGroupedSet{TKey, TItem}"/> gives through the dictionary
    /// interfaces that it implements, which need a reference type. Where a <see cref="ReadOnlyGroup"/> looks the group up by its key with every call, a
    /// caching group goes to where it found the group the last time, and only looks the key up again if the group is no longer there. That saves hashing
    /// the key, at the cost of the object, so it pays for a group that is used many times. A caching group stays valid however the grouped set changes.
    /// </para>
    /// <para>
    /// <see cref="SetEquals"/>, <see cref="IsSubsetOf"/>, <see cref="IsProperSubsetOf"/> and <see cref="IsProperSupersetOf"/> copy the other collection to
    /// a set first, unless it is a <see cref="HashSet{T}"/> with the item comparer of the grouped set.</para>
    /// </remarks>
    [DebuggerDisplay("Key = {Key}, Count = {Count}")]
    public partial class ReadOnlyCachingGroup : IReadOnlyKeyedSet<TKey, TItem>, ISet<TItem>, IEquatable<ReadOnlyCachingGroup>
    {
#pragma warning disable SA1401 // Fields should be private

        private protected readonly GroupedSet<TKey, TItem> _set;
        private protected readonly TKey _key;

        // The index of the entry that the group was in when it was last looked up, or -1. It is only where to look first: the entry is checked every time
        // before it is used, so a value from before any change to the grouped set does no harm.
        private protected int _groupIndex;

#pragma warning restore SA1401

        internal ReadOnlyCachingGroup(GroupedSet<TKey, TItem> set, TKey key, int groupIndex)
        {
            _set = set;
            _key = key;
            _groupIndex = groupIndex;
        }

        /// <summary>
        /// Gets the number of items in the group, which is zero while the grouped set has no group with the <see cref="Key"/>.
        /// </summary>
        public int Count => _set.GetItemCountAt(GetGroupIndex());

        /// <summary>
        /// Gets the key of the group.
        /// </summary>
        /// <remarks>
        /// If the grouped set had the group when the view was created, this is the key that the grouped set held for it, which can be a different instance
        /// from the key that was asked for that the key comparer considers equal. Otherwise it is the key that was asked for. The view keeps this key for
        /// as long as it is held.
        /// </remarks>
        public TKey Key => _key;

        /// <summary>
        /// Gets the grouped set that this group is a view of.
        /// </summary>
        internal GroupedSet<TKey, TItem> Owner => _set;

        /// <summary>
        /// Determines whether the group contains the specified item.
        /// </summary>
        /// <param name="item">The item to locate.</param>
        /// <returns><see langword="true"/> if the item is in the grouped set and belongs to the group, otherwise <see langword="false"/>.</returns>
        public bool Contains(TItem item) => _set.Contains(_key, item);

        /// <summary>
        /// Copies the items of the group to an array, in the order they were added to the group.
        /// </summary>
        /// <param name="array">The array to copy the items to.</param>
        /// <exception cref="ArgumentException"><paramref name="array"/> is not long enough to hold the items.</exception>
        public void CopyTo(TItem[] array) => CopyTo(array, 0);

        /// <summary>
        /// Copies the items of the group to an array starting at the specified index, in the order they were added to the group.
        /// </summary>
        /// <param name="array">The array to copy the items to.</param>
        /// <param name="arrayIndex">The index in <paramref name="array"/> at which copying begins.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="arrayIndex"/> is less than zero or greater than the length of <paramref
        /// name="array"/>.</exception>
        /// <exception cref="ArgumentException"><paramref name="array"/> is not long enough to hold the items from <paramref
        /// name="arrayIndex"/>.</exception>
        public void CopyTo(TItem[] array, int arrayIndex) => _set.CopyGroupTo(GetGroupIndex(), array, arrayIndex);

        /// <summary>
        /// Determines whether the group's items are a proper subset of the specified collection.
        /// </summary>
        /// <param name="other">The collection to compare to the group's items.</param>
        public bool IsProperSubsetOf(IEnumerable<TItem> other) => SetComparisons.IsProperSubsetOf(this, GetEnumerator(), other, _set.ItemComparer);

        /// <summary>
        /// Determines whether the group's items are a proper superset of the specified collection.
        /// </summary>
        /// <param name="other">The collection to compare to the group's items.</param>
        public bool IsProperSupersetOf(IEnumerable<TItem> other) => SetComparisons.IsProperSupersetOf(this, other, _set.ItemComparer);

        /// <summary>
        /// Determines whether the group's items are a subset of the specified collection.
        /// </summary>
        /// <param name="other">The collection to compare to the group's items.</param>
        public bool IsSubsetOf(IEnumerable<TItem> other) => SetComparisons.IsSubsetOf(this, GetEnumerator(), other, _set.ItemComparer);

        /// <summary>
        /// Determines whether the group's items are a superset of the specified collection.
        /// </summary>
        /// <param name="other">The collection to compare to the group's items.</param>
        public bool IsSupersetOf(IEnumerable<TItem> other) => SetComparisons.IsSupersetOf(this, other);

        /// <summary>
        /// Determines whether the group's items and the specified collection share any common items.
        /// </summary>
        /// <param name="other">The collection to compare to the group's items.</param>
        public bool Overlaps(IEnumerable<TItem> other) => SetComparisons.Overlaps(this, other);

        /// <summary>
        /// Determines whether the group's items and the specified collection contain the same items.
        /// </summary>
        /// <param name="other">The collection to compare to the group's items.</param>
        public bool SetEquals(IEnumerable<TItem> other) => SetComparisons.SetEquals(this, other, _set.ItemComparer);

        /// <summary>
        /// Returns an enumerator that iterates through the items of the group in the order they were added to it.
        /// </summary>
        public Group.Enumerator GetEnumerator() => new(_set, GetGroupIndex());

        /// <summary>
        /// Gets the index of the group's entry, or -1 if the grouped set has no group with the key.
        /// </summary>
        private protected int GetGroupIndex() => GetGroupIndex(out _);

        /// <summary>
        /// Gets the index of the group's entry, or -1 if the grouped set has no group with the key, in which case the hash code of the key is given too,
        /// for adding the group. The hash code is not given for a group that is in the grouped set.
        /// </summary>
        private protected int GetGroupIndex(out int hashCode)
        {
            var set = _set;
            int groupIndex = _groupIndex;

            // The entry is the group's if it is in use and has the key, since no two groups have the same key.
            if ((uint)groupIndex < (uint)set._groupEntryCount)
            {
                ref var entry = ref set._groupEntries[groupIndex];

                if (entry.Count != 0 && set.KeyEquals(entry.Key, _key))
                {
                    hashCode = 0;
                    return groupIndex;
                }
            }

            return _groupIndex = set.FindGroup(_key, out hashCode);
        }

        #region Equality and Hash Code

        /// <summary>
        /// Determines whether two caching groups are equal. Caching groups are considered equal if they are of the same type, are views of the same grouped
        /// set and have the same <see cref="Key"/> by the key comparer of that set.
        /// </summary>
        public static bool operator ==(ReadOnlyCachingGroup? x, ReadOnlyCachingGroup? y)
        {
            if (x is null)
                return y is null;

            return x.Equals(y);
        }

        /// <summary>
        /// Determines whether two caching groups are not equal. Caching groups are considered equal if they are of the same type, are views of the same
        /// grouped set and have the same <see cref="Key"/> by the key comparer of that set.
        /// </summary>
        public static bool operator !=(ReadOnlyCachingGroup? x, ReadOnlyCachingGroup? y) => !(x == y);

        /// <summary>
        /// Determines whether this caching group is equal to another caching group. Caching groups are considered equal if they are of the same type, are
        /// views of the same grouped set and have the same <see cref="Key"/> by the key comparer of that set.
        /// </summary>
        public bool Equals(ReadOnlyCachingGroup? other)
        {
            return other is not null && GetType() == other.GetType() && _set == other._set && _set.KeyEquals(_key, other._key);
        }

        /// <summary>
        /// Determines whether this caching group is equal to another object. Caching groups are considered equal if they are of the same type, are views of
        /// the same grouped set and have the same <see cref="Key"/> by the key comparer of that set.
        /// </summary>
        public override bool Equals(object? obj) => Equals(obj as ReadOnlyCachingGroup);

        /// <summary>
        /// Returns a hash code for this caching group.
        /// </summary>
        public override int GetHashCode() => HashCode.Combine(RuntimeHelpers.GetHashCode(_set), _set.GetKeyHashCode(_key));

        #endregion

        #region Explicit Interface Implementations

        /// <summary>
        /// Gets a value indicating whether the group is read-only. Always returns <see langword="true"/>.
        /// </summary>
        bool ICollection<TItem>.IsReadOnly => true;

        /// <inheritdoc cref="GetEnumerator"/>
        IEnumerator<TItem> IEnumerable<TItem>.GetEnumerator() => GetEnumerator();

        /// <inheritdoc cref="GetEnumerator"/>
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

        #endregion

        #region Not Supported

        /// <summary>
        /// Not supported.
        /// </summary>
        /// <exception cref="NotSupportedException">This operation is not supported.</exception>
        bool ISet<TItem>.Add(TItem item) => throw new NotSupportedException();

        /// <summary>
        /// Not supported.
        /// </summary>
        /// <exception cref="NotSupportedException">This operation is not supported.</exception>
        void ISet<TItem>.ExceptWith(IEnumerable<TItem> other) => throw new NotSupportedException();

        /// <summary>
        /// Not supported.
        /// </summary>
        /// <exception cref="NotSupportedException">This operation is not supported.</exception>
        void ISet<TItem>.IntersectWith(IEnumerable<TItem> other) => throw new NotSupportedException();

        /// <summary>
        /// Not supported.
        /// </summary>
        /// <exception cref="NotSupportedException">This operation is not supported.</exception>
        void ISet<TItem>.SymmetricExceptWith(IEnumerable<TItem> other) => throw new NotSupportedException();

        /// <summary>
        /// Not supported.
        /// </summary>
        /// <exception cref="NotSupportedException">This operation is not supported.</exception>
        void ISet<TItem>.UnionWith(IEnumerable<TItem> other) => throw new NotSupportedException();

        /// <summary>
        /// Not supported.
        /// </summary>
        /// <exception cref="NotSupportedException">This operation is not supported.</exception>
        void ICollection<TItem>.Add(TItem item) => throw new NotSupportedException();

        /// <summary>
        /// Not supported.
        /// </summary>
        /// <exception cref="NotSupportedException">This operation is not supported.</exception>
        void ICollection<TItem>.Clear() => throw new NotSupportedException();

        /// <summary>
        /// Not supported.
        /// </summary>
        /// <exception cref="NotSupportedException">This operation is not supported.</exception>
        bool ICollection<TItem>.Remove(TItem item) => throw new NotSupportedException();

        #endregion
    }
}
