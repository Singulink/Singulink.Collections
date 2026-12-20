using System.Collections;
using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace Singulink.Collections;

/// <content>
/// Contains the Group implementation for GroupedSet.
/// </content>
partial class GroupedSet<TKey, TItem>
{
    /// <summary>
    /// Represents one group of a <see cref="GroupedSet{TKey, TItem}"/>: a key together with the set of items that belong to it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A group is a live view of the grouped set and not a copy of the items: it always has the items that the group has at that moment, and it has no
    /// items while the grouped set has no group with its key. The items are enumerated in the order they were added to the group.</para>
    /// <para>
    /// Items are added to and removed from the group through the view as well as through the grouped set. Adding an item to a group that is not in the
    /// grouped set adds the group, and removing the last item of a group removes it. An item belongs to one group of the grouped set only, so an item that
    /// is in a different group cannot be added: see <see cref="Add(TItem)"/>.</para>
    /// <para>
    /// The view is a small value type that holds the grouped set and the key and looks the group up with every call, and once for an enumeration. Getting
    /// one, and reading, changing and enumerating through it, allocates no memory unless the view is converted to one of the interfaces it implements. A
    /// view that is used many times, or that is needed as a reference type, can be converted to a <see cref="CachingGroup"/> with <see cref="AsCaching"/>,
    /// which remembers where the group is.</para>
    /// <para>
    /// <see cref="SetEquals"/>, <see cref="IsSubsetOf"/>, <see cref="IsProperSubsetOf"/>, <see cref="IsProperSupersetOf"/>, <see cref="IntersectWith"/> and
    /// <see cref="SymmetricExceptWith"/> copy the other collection to a set first, unless it is a <see cref="HashSet{T}"/> with the item comparer of the
    /// grouped set.</para>
    /// <para>
    /// The default value belongs to no grouped set, and has no key and no items. It cannot be changed or converted to a caching group.</para>
    /// </remarks>
    [DebuggerDisplay("Key = {Key}, Count = {Count}")]
    public readonly struct Group : IKeyedSet<TKey, TItem>, IEquatable<Group>
    {
        private readonly GroupedSet<TKey, TItem>? _set;
        private readonly TKey _key;

        internal Group(GroupedSet<TKey, TItem> set, TKey key)
        {
            _set = set;
            _key = key;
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
        /// Adds the specified item to the group.
        /// </summary>
        /// <param name="item">The item to add.</param>
        /// <returns><see langword="true"/> if the item was added, or <see langword="false"/> if the group already contains it.</returns>
        /// <remarks>
        /// The item becomes the last item of the group, and the group is added to the grouped set with the <see cref="Key"/> if it is not in it.
        /// </remarks>
        /// <exception cref="ArgumentException">The grouped set already contains <paramref name="item"/> in a different group.</exception>
        /// <exception cref="InvalidOperationException">The group is the default value.</exception>
        public bool Add(TItem item) => GetSet().Add(_key, item);

        /// <summary>
        /// Returns a view of the group that is a reference type and remembers where the group is in the grouped set, so that it does not look the key up
        /// each time it is used.
        /// </summary>
        /// <remarks>
        /// A new object is created every time.
        /// </remarks>
        /// <exception cref="InvalidOperationException">The group is the default value.</exception>
        public CachingGroup AsCaching() => new(GetSet(), _key, -1);

        /// <summary>
        /// Returns a read-only view of the group, through which the grouped set cannot be changed.
        /// </summary>
        public ReadOnlyGroup AsReadOnly() => new(this);

        /// <summary>
        /// Returns a read-only view of the group that is a reference type and remembers where the group is in the grouped set, so that it does not look
        /// the key up each time it is used.
        /// </summary>
        /// <remarks>
        /// A new object is created every time.
        /// </remarks>
        /// <exception cref="InvalidOperationException">The group is the default value.</exception>
        public ReadOnlyCachingGroup AsReadOnlyCaching() => new(GetSet(), _key, -1);

        /// <summary>
        /// Removes all the items of the group, and with them the group, from the grouped set.
        /// </summary>
        /// <exception cref="InvalidOperationException">The group is the default value.</exception>
        public void Clear() => GetSet().RemoveGroup(_key);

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
        /// Removes the items of the specified collection from the group.
        /// </summary>
        /// <param name="other">The collection of items to remove.</param>
        /// <remarks>
        /// An item that is not in the group is skipped, whether it is in a different group or not in the grouped set. The group is removed from the
        /// grouped set with its last item. If an exception is thrown part way, the items that were removed up to then stay removed.
        /// </remarks>
        /// <exception cref="InvalidOperationException">The group is the default value.</exception>
        public void ExceptWith(IEnumerable<TItem> other) => GetSet().ExceptGroupWith(_key, other);

        /// <summary>
        /// Removes the items from the group that are not in the specified collection.
        /// </summary>
        /// <param name="other">The collection of items to keep.</param>
        /// <remarks>
        /// The group is removed from the grouped set with its last item. If an exception is thrown part way, the items that were removed up to then stay
        /// removed.
        /// </remarks>
        /// <exception cref="InvalidOperationException">The group is the default value.</exception>
        public void IntersectWith(IEnumerable<TItem> other) => GetSet().IntersectGroupWith(_key, other);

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
        /// Removes the specified item from the group.
        /// </summary>
        /// <param name="item">The item to remove.</param>
        /// <returns><see langword="true"/> if the item was found in the group and removed, otherwise <see langword="false"/>.</returns>
        /// <remarks>
        /// An item that is in a different group stays where it is. The group is removed from the grouped set with its last item.
        /// </remarks>
        /// <exception cref="InvalidOperationException">The group is the default value.</exception>
        public bool Remove(TItem item) => GetSet().Remove(_key, item);

        /// <summary>
        /// Determines whether the group's items and the specified collection contain the same items.
        /// </summary>
        /// <param name="other">The collection to compare to the group's items.</param>
        public bool SetEquals(IEnumerable<TItem> other) => SetComparisons.SetEquals(this, other, GetItemComparer());

        /// <summary>
        /// Changes the group to have the items that are either in it or in the specified collection, but not in both: the items of the collection that the
        /// group contains are removed from it, and the others are added to it.
        /// </summary>
        /// <param name="other">The collection to compare to the group's items.</param>
        /// <remarks>
        /// The items that are added become the last items of the group. The group is added to the grouped set with its first item and removed with its
        /// last. No changes are made if any of the items cannot be added.
        /// </remarks>
        /// <exception cref="ArgumentException">The grouped set already contains an item of <paramref name="other"/> in a different group, or <paramref
        /// name="other"/> has a <see langword="null"/> item.</exception>
        /// <exception cref="InvalidOperationException">The group is the default value.</exception>
        public void SymmetricExceptWith(IEnumerable<TItem> other) => GetSet().SymmetricExceptGroupWith(_key, other);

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
        /// <exception cref="InvalidOperationException">The group is the default value.</exception>
        public void UnionWith(IEnumerable<TItem> other) => GetSet().UnionGroupWith(_key, other);

        /// <summary>
        /// Returns an enumerator that iterates through the items of the group in the order they were added to it.
        /// </summary>
        public Enumerator GetEnumerator() => _set is { } set ? new Enumerator(set, set.FindGroup(_key, out _)) : default;

        private IEqualityComparer<TItem> GetItemComparer() => _set is { } set ? set.ItemComparer : EqualityComparer<TItem>.Default;

        private GroupedSet<TKey, TItem> GetSet()
        {
            if (_set is null)
                Throw.DefaultGroup();

            return _set;
        }

        #region Equality and Hash Code

        /// <summary>
        /// Determines whether two groups are equal. Groups are considered equal if they are views of the same grouped set and have the same <see
        /// cref="Key"/> by the key comparer of that set.
        /// </summary>
        public static bool operator ==(Group x, Group y) => x.Equals(y);

        /// <summary>
        /// Determines whether two groups are not equal. Groups are considered equal if they are views of the same grouped set and have the same <see
        /// cref="Key"/> by the key comparer of that set.
        /// </summary>
        public static bool operator !=(Group x, Group y) => !x.Equals(y);

        /// <summary>
        /// Determines whether this group is equal to another group. Groups are considered equal if they are views of the same grouped set and have the same
        /// <see cref="Key"/> by the key comparer of that set.
        /// </summary>
        public bool Equals(Group other)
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
        public override bool Equals(object? obj) => obj is Group other && Equals(other);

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
        /// Gets a value indicating whether the group is read-only. Always returns <see langword="false"/>.
        /// </summary>
        bool ICollection<TItem>.IsReadOnly => false;

        /// <inheritdoc cref="Add(TItem)"/>
        void ICollection<TItem>.Add(TItem item) => Add(item);

        /// <inheritdoc cref="GetEnumerator"/>
        IEnumerator<TItem> IEnumerable<TItem>.GetEnumerator() => GetEnumerator();

        /// <inheritdoc cref="GetEnumerator"/>
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

        #endregion

        /// <summary>
        /// Enumerates the items of a group of a <see cref="GroupedSet{TKey, TItem}"/>, which every view of a group gives: <see cref="Group"/>, <see
        /// cref="ReadOnlyGroup"/>, <see cref="CachingGroup"/> and <see cref="ReadOnlyCachingGroup"/>.
        /// </summary>
        public struct Enumerator : IEnumerator<TItem>
        {
            private readonly GroupedSet<TKey, TItem>? _set;
            private readonly int _version;

            private int _next; // Index of the entry of the next item, or -1.
            private TItem _current;

            /// <summary>
            /// Initializes a new instance of the <see cref="Enumerator"/> struct for the group at the specified index, or for a group with no items if the
            /// index is negative.
            /// </summary>
            internal Enumerator(GroupedSet<TKey, TItem> set, int groupIndex)
            {
                _set = set;
                _version = set._version;
                _next = groupIndex >= 0 ? set._groupEntries[groupIndex].First : -1;
                _current = default!;
            }

            /// <summary>
            /// Gets the item at the current position of the enumerator.
            /// </summary>
            public readonly TItem Current
            {
                // There is no item before the first call to MoveNext and after the last one, and the default value is given then.
                [return: RuntimeNullables.NullChecks(false)]
                get => _current;
            }

            /// <inheritdoc cref="Current"/>
            readonly object? IEnumerator.Current => _current;

            /// <summary>
            /// Releases all the resources used by the enumerator.
            /// </summary>
            public readonly void Dispose() { }

            /// <summary>
            /// Advances the enumerator to the next item.
            /// </summary>
            /// <exception cref="InvalidOperationException">The grouped set was changed after the enumerator was created.</exception>
            public bool MoveNext()
            {
                var set = _set;

                if (set is null)
                    return false;

                Throw.IfEnumerationCollectionChanged(_version, set._version);

                if (_next < 0)
                {
                    _current = default!;
                    return false;
                }

                ref var entry = ref set._itemEntries[_next];
                _current = entry.Item;
                _next = entry.Next;
                return true;
            }

            /// <summary>
            /// Not supported.
            /// </summary>
            /// <exception cref="NotSupportedException">This operation is not supported.</exception>
            readonly void IEnumerator.Reset() => throw new NotSupportedException();
        }
    }
}
