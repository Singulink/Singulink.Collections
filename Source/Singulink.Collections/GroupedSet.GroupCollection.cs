using System.Collections;
using System.Diagnostics;

namespace Singulink.Collections;

/// <content>
/// Contains the GroupCollection implementation for GroupedSet.
/// </content>
partial class GroupedSet<TKey, TItem>
{
    /// <summary>
    /// Represents the collection of the groups in a <see cref="GroupedSet{TKey, TItem}"/>.
    /// </summary>
    /// <remarks>
    /// Enumerating the collection gives one <see cref="Group"/> per key, in no particular order, and allocates no memory. The collection is a view of the
    /// grouped set: no group can be added to it or removed from it, but the groups that it gives can be changed.
    /// </remarks>
    [DebuggerDisplay("Count = {Count}")]
    public sealed partial class GroupCollection : ICollection<Group>, IReadOnlyCollection<Group>
    {
        private readonly GroupedSet<TKey, TItem> _set;

        internal GroupCollection(GroupedSet<TKey, TItem> set)
        {
            _set = set;
        }

        /// <summary>
        /// Gets the number of groups in this collection.
        /// </summary>
        public int Count => _set._groupCount;

        /// <summary>
        /// Returns a value indicating whether this collection contains the given group, which is the case if it is a view of this collection's grouped set
        /// and the grouped set has a group with its key.
        /// </summary>
        public bool Contains(Group item) => item.Owner == _set && item.Count > 0;

        /// <summary>
        /// Copies the groups in this collection to an array starting at the specified index.
        /// </summary>
        /// <param name="array">The array to copy the groups to.</param>
        /// <param name="arrayIndex">The index in <paramref name="array"/> at which copying begins.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="arrayIndex"/> is less than zero or greater than the length of <paramref
        /// name="array"/>.</exception>
        /// <exception cref="ArgumentException"><paramref name="array"/> is not long enough to hold the groups from <paramref
        /// name="arrayIndex"/>.</exception>
        public void CopyTo(Group[] array, int arrayIndex)
        {
            var set = _set;
            CollectionCopy.CheckParams(set._groupCount, array, arrayIndex);

            var entries = set._groupEntries;

            for (int i = 0; i < set._groupEntryCount; i++)
            {
                if (entries[i].Count != 0)
                    array[arrayIndex++] = new Group(set, entries[i].Key);
            }
        }

        /// <summary>
        /// Returns an enumerator that iterates through the groups in this collection.
        /// </summary>
        public Enumerator GetEnumerator() => new(_set);

        #region Explicit Interface Implementations

        /// <summary>
        /// Gets a value indicating whether this collection is read-only. Always returns <see langword="true"/>.
        /// </summary>
        bool ICollection<Group>.IsReadOnly => true;

        /// <inheritdoc cref="GetEnumerator"/>
        IEnumerator<Group> IEnumerable<Group>.GetEnumerator() => GetEnumerator();

        /// <inheritdoc cref="GetEnumerator"/>
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

        #endregion

        #region Not Supported

        /// <summary>
        /// Not supported.
        /// </summary>
        /// <exception cref="NotSupportedException">This operation is not supported.</exception>
        void ICollection<Group>.Add(Group item) => throw new NotSupportedException();

        /// <summary>
        /// Not supported.
        /// </summary>
        /// <exception cref="NotSupportedException">This operation is not supported.</exception>
        void ICollection<Group>.Clear() => throw new NotSupportedException();

        /// <summary>
        /// Not supported.
        /// </summary>
        /// <exception cref="NotSupportedException">This operation is not supported.</exception>
        bool ICollection<Group>.Remove(Group item) => throw new NotSupportedException();

        #endregion

        /// <summary>
        /// Enumerates the groups of a <see cref="GroupedSet{TKey, TItem}"/> or of its <see cref="GroupCollection"/>.
        /// </summary>
        public struct Enumerator : IEnumerator<Group>
        {
            private readonly GroupedSet<TKey, TItem> _set;
            private readonly int _version;

            private int _index;
            private Group _current;

            internal Enumerator(GroupedSet<TKey, TItem> set)
            {
                _set = set;
                _version = set._version;
                _index = 0;
                _current = default;
            }

            /// <summary>
            /// Gets the group at the current position of the enumerator.
            /// </summary>
            public readonly Group Current => _current;

            /// <inheritdoc cref="Current"/>
            readonly object? IEnumerator.Current => _current;

            /// <summary>
            /// Releases all the resources used by the enumerator.
            /// </summary>
            public readonly void Dispose() { }

            /// <summary>
            /// Advances the enumerator to the next group.
            /// </summary>
            /// <exception cref="InvalidOperationException">The grouped set was changed after the enumerator was created.</exception>
            public bool MoveNext()
            {
                var set = _set;
                Throw.IfEnumerationCollectionChanged(_version, set._version);

                var entries = set._groupEntries;
                int count = set._groupEntryCount;

                while ((uint)_index < (uint)count)
                {
                    int index = _index++;
                    ref var entry = ref entries[index];

                    if (entry.Count != 0)
                    {
                        _current = new Group(set, entry.Key);
                        return true;
                    }
                }

                _current = default;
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
