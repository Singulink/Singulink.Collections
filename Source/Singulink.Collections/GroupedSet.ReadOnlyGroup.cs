using System.Collections;
using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace Singulink.Collections;

/// <content>
/// Contains the ReadOnlyGroup implementation for GroupedSet.
/// </content>
partial class GroupedSet<TKey, TItem>
{
    /// <summary>
    /// Represents a read-only view of one group of a <see cref="GroupedSet{TKey, TItem}"/>: a key together with the set of items that belong to it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// This is the group that a <see cref="ReadOnlyGroupedSet{TKey, TItem}"/> gives. It is a live view of the grouped set and not a copy of the items: it
    /// always has the items that the group has at that moment, and it has no items while the grouped set has no group with its key. The grouped set cannot
    /// be changed through it. The items are enumerated in the order they were added to the group.</para>
    /// <para>
    /// The view is a small value type that holds the grouped set and the key and looks the group up with every call, and once for an enumeration. Getting
    /// one, and reading and enumerating through it, allocates no memory unless the view is converted to one of the interfaces it implements. A view that
    /// is used many times, or that is needed as a reference type, can be converted to a <see cref="ReadOnlyCachingGroup"/> with <see cref="AsCaching"/>,
    /// which remembers where the group is.</para>
    /// <para>
    /// <see cref="SetEquals"/>, <see cref="IsSubsetOf"/>, <see cref="IsProperSubsetOf"/> and <see cref="IsProperSupersetOf"/> copy the other collection to
    /// a set first, unless it is a <see cref="HashSet{T}"/> with the item comparer of the grouped set.</para>
    /// <para>
    /// The default value belongs to no grouped set, and has no key and no items. It cannot be converted to a caching group.</para>
    /// </remarks>
    [DebuggerDisplay("Key = {Key}, Count = {Count}")]
    public readonly struct ReadOnlyGroup : IReadOnlyKeyedSet<TKey, TItem>, ISet<TItem>, IEquatable<ReadOnlyGroup>
    {
        private readonly GroupedSet<TKey, TItem>? _set;
        private readonly TKey _key;

        /// <summary>
        /// Initializes a new instance of the <see cref="ReadOnlyGroup"/> struct that is a view of the same group as the specified one.
        /// </summary>
        internal ReadOnlyGroup(Group group)
        {
            _set = group.Owner;
            _key = group.Key;
        }

        /// <summary>
        /// Gets the number of items in the group, which is zero while the grouped set has no group with the <see cref="Key"/>.
        /// </summary>
        public int Count => _set is { } set ? set.GetItemCount(_key) : 0;

        /// <summary>
        /// Gets the key of the group.
        /// </summary>
        /// <remarks>
        /// If the grouped set had the group when the view was created, this is the key that the grouped set held for it, which can be a different instance
        /// from the key that was asked for that the key comparer considers equal. Otherwise it is the key that was asked for. The view keeps this key for
        /// as long as it is held.
        /// </remarks>
        public TKey Key
        {
            // The default value has no key, which only it can give for a non-nullable type.
            [return: RuntimeNullables.NullChecks(false)]
            get => _key;
        }

        /// <summary>
        /// Gets the grouped set that this group is a view of, or <see langword="null"/> for the default value.
        /// </summary>
        internal GroupedSet<TKey, TItem>? Owner => _set;

        /// <summary>
        /// Returns a read-only view of the group that is a reference type and remembers where the group is in the grouped set, so that it does not look
        /// the key up each time it is used.
        /// </summary>
        /// <remarks>
        /// A new object is created every time.
        /// </remarks>
        /// <exception cref="InvalidOperationException">The group is the default value.</exception>
        public ReadOnlyCachingGroup AsCaching()
        {
            if (_set is null)
                Throw.DefaultGroup();

            return new ReadOnlyCachingGroup(_set, _key, -1);
        }

        /// <summary>
        /// Determines whether the group contains the specified item.
        /// </summary>
        /// <param name="item">The item to locate.</param>
        /// <returns><see langword="true"/> if the item is in the grouped set and belongs to the group, otherwise <see langword="false"/>.</returns>
        public bool Contains(TItem item) => _set is { } set && set.Contains(_key, item);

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
        public void CopyTo(TItem[] array, int arrayIndex)
        {
            if (_set is { } set)
                set.CopyGroupTo(set.FindGroup(_key, out _), array, arrayIndex);
            else
                CollectionCopy.CheckParams(0, array, arrayIndex);
        }

        /// <summary>
        /// Determines whether the group's items are a proper subset of the specified collection.
        /// </summary>
        /// <param name="other">The collection to compare to the group's items.</param>
        public bool IsProperSubsetOf(IEnumerable<TItem> other) => SetComparisons.IsProperSubsetOf(this, GetEnumerator(), other, GetItemComparer());

        /// <summary>
        /// Determines whether the group's items are a proper superset of the specified collection.
        /// </summary>
        /// <param name="other">The collection to compare to the group's items.</param>
        public bool IsProperSupersetOf(IEnumerable<TItem> other) => SetComparisons.IsProperSupersetOf(this, other, GetItemComparer());

        /// <summary>
        /// Determines whether the group's items are a subset of the specified collection.
        /// </summary>
        /// <param name="other">The collection to compare to the group's items.</param>
        public bool IsSubsetOf(IEnumerable<TItem> other) => SetComparisons.IsSubsetOf(this, GetEnumerator(), other, GetItemComparer());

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
        public bool SetEquals(IEnumerable<TItem> other) => SetComparisons.SetEquals(this, other, GetItemComparer());

        /// <summary>
        /// Returns an enumerator that iterates through the items of the group in the order they were added to it.
        /// </summary>
        public Group.Enumerator GetEnumerator() => _set is { } set ? new Group.Enumerator(set, set.FindGroup(_key, out _)) : default;

        private IEqualityComparer<TItem> GetItemComparer() => _set is { } set ? set.ItemComparer : EqualityComparer<TItem>.Default;

        #region Equality and Hash Code

        /// <summary>
        /// Determines whether two groups are equal. Groups are considered equal if they are views of the same grouped set and have the same <see
        /// cref="Key"/> by the key comparer of that set.
        /// </summary>
        public static bool operator ==(ReadOnlyGroup x, ReadOnlyGroup y) => x.Equals(y);

        /// <summary>
        /// Determines whether two groups are not equal. Groups are considered equal if they are views of the same grouped set and have the same <see
        /// cref="Key"/> by the key comparer of that set.
        /// </summary>
        public static bool operator !=(ReadOnlyGroup x, ReadOnlyGroup y) => !x.Equals(y);

        /// <summary>
        /// Determines whether this group is equal to another group. Groups are considered equal if they are views of the same grouped set and have the same
        /// <see cref="Key"/> by the key comparer of that set.
        /// </summary>
        public bool Equals(ReadOnlyGroup other)
        {
            var set = _set;

            if (set != other._set)
                return false;

            return set is null || set.KeyEquals(_key, other._key);
        }

        /// <summary>
        /// Determines whether this group is equal to another object. Groups are considered equal if they are views of the same grouped set and have the same
        /// <see cref="Key"/> by the key comparer of that set.
        /// </summary>
        public override bool Equals(object? obj) => obj is ReadOnlyGroup other && Equals(other);

        /// <summary>
        /// Returns a hash code for this group.
        /// </summary>
        public override int GetHashCode()
        {
            var set = _set;
            return set is null ? 0 : HashCode.Combine(RuntimeHelpers.GetHashCode(set), set.GetKeyHashCode(_key));
        }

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
