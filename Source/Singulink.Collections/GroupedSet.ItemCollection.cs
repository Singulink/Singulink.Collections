using System.Collections;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;

namespace Singulink.Collections;

/// <content>
/// Contains the ItemCollection implementation for GroupedSet.
/// </content>
partial class GroupedSet<TKey, TItem>
{
    /// <summary>
    /// Represents the set of the items of all the groups in a <see cref="GroupedSet{TKey, TItem}"/>.
    /// </summary>
    /// <remarks>
    /// The collection is a view of the grouped set, which cannot be changed through it: an item is added to a group, which the collection does not have. The
    /// items come in no particular order. <see cref="SetEquals"/>, <see cref="IsSubsetOf"/>, <see cref="IsProperSubsetOf"/> and <see
    /// cref="IsProperSupersetOf"/> copy the other collection to a set first, unless it is a <see cref="HashSet{T}"/> with the item comparer of the grouped
    /// set.
    /// </remarks>
    [DebuggerDisplay("Count = {Count}")]
    public sealed partial class ItemCollection : ISet<TItem>, IReadOnlySet<TItem>
    {
        private readonly GroupedSet<TKey, TItem> _set;

        internal ItemCollection(GroupedSet<TKey, TItem> set)
        {
            _set = set;
        }

        /// <summary>
        /// Gets the number of items in this collection, which is the number of items in all the groups of the grouped set.
        /// </summary>
        public int Count => _set._itemCount;

        /// <inheritdoc cref="GroupedSet{TKey, TItem}.ContainsItem(TItem)"/>
        public bool Contains(TItem item) => _set.ContainsItem(item);

        /// <summary>
        /// Copies the items in this collection to an array.
        /// </summary>
        /// <param name="array">The array to copy the items to.</param>
        /// <exception cref="ArgumentException"><paramref name="array"/> is not long enough to hold the items.</exception>
        public void CopyTo(TItem[] array) => CopyTo(array, 0);

        /// <summary>
        /// Copies the items in this collection to an array starting at the specified index.
        /// </summary>
        /// <param name="array">The array to copy the items to.</param>
        /// <param name="arrayIndex">The index in <paramref name="array"/> at which copying begins.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="arrayIndex"/> is less than zero or greater than the length of <paramref
        /// name="array"/>.</exception>
        /// <exception cref="ArgumentException"><paramref name="array"/> is not long enough to hold the items from <paramref
        /// name="arrayIndex"/>.</exception>
        public void CopyTo(TItem[] array, int arrayIndex)
        {
            var set = _set;
            CollectionCopy.CheckParams(set._itemCount, array, arrayIndex);

            var entries = set._itemEntries;

            for (int i = 0; i < set._itemEntryCount; i++)
            {
                if (entries[i].Group >= 0)
                    array[arrayIndex++] = entries[i].Item;
            }
        }

        /// <summary>
        /// Determines whether the items are a proper subset of the specified collection.
        /// </summary>
        /// <param name="other">The collection to compare to the items.</param>
        public bool IsProperSubsetOf(IEnumerable<TItem> other) => SetComparisons.IsProperSubsetOf(this, GetEnumerator(), other, _set.ItemComparer);

        /// <summary>
        /// Determines whether the items are a proper superset of the specified collection.
        /// </summary>
        /// <param name="other">The collection to compare to the items.</param>
        public bool IsProperSupersetOf(IEnumerable<TItem> other) => SetComparisons.IsProperSupersetOf(this, other, _set.ItemComparer);

        /// <summary>
        /// Determines whether the items are a subset of the specified collection.
        /// </summary>
        /// <param name="other">The collection to compare to the items.</param>
        public bool IsSubsetOf(IEnumerable<TItem> other) => SetComparisons.IsSubsetOf(this, GetEnumerator(), other, _set.ItemComparer);

        /// <summary>
        /// Determines whether the items are a superset of the specified collection.
        /// </summary>
        /// <param name="other">The collection to compare to the items.</param>
        public bool IsSupersetOf(IEnumerable<TItem> other) => SetComparisons.IsSupersetOf(this, other);

        /// <summary>
        /// Determines whether the items and the specified collection share any common items.
        /// </summary>
        /// <param name="other">The collection to compare to the items.</param>
        public bool Overlaps(IEnumerable<TItem> other) => SetComparisons.Overlaps(this, other);

        /// <summary>
        /// Determines whether the items and the specified collection contain the same items.
        /// </summary>
        /// <param name="other">The collection to compare to the items.</param>
        public bool SetEquals(IEnumerable<TItem> other) => SetComparisons.SetEquals(this, other, _set.ItemComparer);

        /// <summary>
        /// Searches the grouped set for the specified item and gets the equal item that it holds.
        /// </summary>
        /// <param name="equalItem">The item to search for.</param>
        /// <param name="actualItem">When this method returns, contains the item in the grouped set that is equal to <paramref name="equalItem"/> if one was
        /// found; otherwise, the default value for <typeparamref name="TItem"/>.</param>
        /// <returns><see langword="true"/> if the grouped set contains an item that is equal to the specified item, otherwise <see
        /// langword="false"/>.</returns>
        public bool TryGetValue(TItem equalItem, [MaybeNullWhen(false)] out TItem actualItem)
        {
            var set = _set;
            int itemIndex = set.FindItem(equalItem, out _);

            if (itemIndex < 0)
            {
                actualItem = default;
                return false;
            }

            actualItem = set._itemEntries[itemIndex].Item;
            return true;
        }

        /// <summary>
        /// Returns an enumerator that iterates through the items in this collection.
        /// </summary>
        public Enumerator GetEnumerator() => new(_set);

        #region Explicit Interface Implementations

        /// <summary>
        /// Gets a value indicating whether this collection is read-only. Always returns <see langword="true"/>.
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

        /// <summary>
        /// Enumerates the items of an <see cref="ItemCollection"/>.
        /// </summary>
        public struct Enumerator : IEnumerator<TItem>
        {
            private readonly GroupedSet<TKey, TItem> _set;
            private readonly int _version;

            private int _index;
            private TItem _current;

            internal Enumerator(GroupedSet<TKey, TItem> set)
            {
                _set = set;
                _version = set._version;
                _index = 0;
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
                Throw.IfEnumerationCollectionChanged(_version, set._version);

                var entries = set._itemEntries;
                int count = set._itemEntryCount;

                while ((uint)_index < (uint)count)
                {
                    ref var entry = ref entries[_index++];

                    if (entry.Group >= 0)
                    {
                        _current = entry.Item;
                        return true;
                    }
                }

                _current = default!;
                return false;
            }

            /// <summary>
            /// Not supported.
            /// </summary>
            /// <exception cref="NotSupportedException">This operation is not supported.</exception>
            readonly void IEnumerator.Reset() => throw new NotSupportedException();
        }
    }
}
