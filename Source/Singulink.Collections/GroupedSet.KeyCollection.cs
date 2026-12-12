using System.Collections;
using System.Diagnostics;

namespace Singulink.Collections;

/// <content>
/// Contains the KeyCollection implementation for GroupedSet.
/// </content>
partial class GroupedSet<TKey, TItem>
{
    /// <summary>
    /// Represents the collection of the keys of the groups in a <see cref="GroupedSet{TKey, TItem}"/>.
    /// </summary>
    /// <remarks>
    /// The collection is a view of the grouped set, which cannot be changed through it. The keys come in no particular order.
    /// </remarks>
    [DebuggerDisplay("Count = {Count}")]
    public sealed partial class KeyCollection : ICollection<TKey>, IReadOnlyCollection<TKey>
    {
        private readonly GroupedSet<TKey, TItem> _set;

        internal KeyCollection(GroupedSet<TKey, TItem> set)
        {
            _set = set;
        }

        /// <summary>
        /// Gets the number of keys in this collection, which is the number of groups in the grouped set.
        /// </summary>
        public int Count => _set._groupCount;

        /// <inheritdoc cref="GroupedSet{TKey, TItem}.ContainsKey(TKey)"/>
        public bool Contains(TKey item) => _set.ContainsKey(item);

        /// <summary>
        /// Copies the keys in this collection to an array starting at the specified index.
        /// </summary>
        /// <param name="array">The array to copy the keys to.</param>
        /// <param name="arrayIndex">The index in <paramref name="array"/> at which copying begins.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="arrayIndex"/> is less than zero or greater than the length of <paramref
        /// name="array"/>.</exception>
        /// <exception cref="ArgumentException"><paramref name="array"/> is not long enough to hold the keys from <paramref
        /// name="arrayIndex"/>.</exception>
        public void CopyTo(TKey[] array, int arrayIndex)
        {
            var set = _set;
            CollectionCopy.CheckParams(set._groupCount, array, arrayIndex);

            var entries = set._groupEntries;

            for (int i = 0; i < set._groupEntryCount; i++)
            {
                if (entries[i].Count != 0)
                    array[arrayIndex++] = entries[i].Key;
            }
        }

        /// <summary>
        /// Returns an enumerator that iterates through the keys in this collection.
        /// </summary>
        public Enumerator GetEnumerator() => new(_set);

        #region Explicit Interface Implementations

        /// <summary>
        /// Gets a value indicating whether this collection is read-only. Always returns <see langword="true"/>.
        /// </summary>
        bool ICollection<TKey>.IsReadOnly => true;

        /// <inheritdoc cref="GetEnumerator"/>
        IEnumerator<TKey> IEnumerable<TKey>.GetEnumerator() => GetEnumerator();

        /// <inheritdoc cref="GetEnumerator"/>
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

        #endregion

        #region Not Supported

        /// <summary>
        /// Not supported.
        /// </summary>
        /// <exception cref="NotSupportedException">This operation is not supported.</exception>
        void ICollection<TKey>.Add(TKey item) => throw new NotSupportedException();

        /// <summary>
        /// Not supported.
        /// </summary>
        /// <exception cref="NotSupportedException">This operation is not supported.</exception>
        void ICollection<TKey>.Clear() => throw new NotSupportedException();

        /// <summary>
        /// Not supported.
        /// </summary>
        /// <exception cref="NotSupportedException">This operation is not supported.</exception>
        bool ICollection<TKey>.Remove(TKey item) => throw new NotSupportedException();

        #endregion

        /// <summary>
        /// Enumerates the keys of a <see cref="KeyCollection"/>.
        /// </summary>
        public struct Enumerator : IEnumerator<TKey>
        {
            private readonly GroupedSet<TKey, TItem> _set;
            private readonly int _version;

            private int _index;
            private TKey _current;

            internal Enumerator(GroupedSet<TKey, TItem> set)
            {
                _set = set;
                _version = set._version;
                _index = 0;
                _current = default!;
            }

            /// <summary>
            /// Gets the key at the current position of the enumerator.
            /// </summary>
            public readonly TKey Current
            {
                // There is no key before the first call to MoveNext and after the last one, and the default value is given then.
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
            /// Advances the enumerator to the next key.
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
                    ref var entry = ref entries[_index++];

                    if (entry.Count != 0)
                    {
                        _current = entry.Key;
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
