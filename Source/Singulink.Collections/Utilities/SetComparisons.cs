namespace Singulink.Collections.Utilities;

/// <summary>
/// Provides the comparisons of a set with another collection for sets that are not built on <see cref="HashSet{T}"/>.
/// </summary>
/// <remarks>
/// The methods only use the count, an enumerator and <see cref="IReadOnlySet{T}.Contains(T)"/> of the set they are given, so a set can implement its own
/// comparison members with them. The set and its enumerator are type parameters, so that a set that is a value type, or has an enumerator that is one, is
/// not boxed. The comparisons that have to count the distinct items of the other collection copy it to a <see cref="HashSet{T}"/> first, unless it is one
/// with the same comparer already, and a <see cref="HashSet{T}"/> is enumerated with its own enumerator, which is a value type too.
/// </remarks>
internal static class SetComparisons
{
    public static bool IsProperSubsetOf<TSet, TEnumerator, T>(TSet set, TEnumerator items, IEnumerable<T> other, IEqualityComparer<T> comparer)
        where TSet : IReadOnlySet<T>
        where TEnumerator : IEnumerator<T>
    {
        var otherSet = ToHashSet(other, comparer);
        return set.Count < otherSet.Count && ContainsAll(otherSet, items);
    }

    public static bool IsProperSupersetOf<TSet, T>(TSet set, IEnumerable<T> other, IEqualityComparer<T> comparer) where TSet : IReadOnlySet<T>
    {
        if (set.Count == 0)
            return false;

        var otherSet = ToHashSet(other, comparer);
        return otherSet.Count < set.Count && ContainsAll(set, otherSet);
    }

    public static bool IsSubsetOf<TSet, TEnumerator, T>(TSet set, TEnumerator items, IEnumerable<T> other, IEqualityComparer<T> comparer)
        where TSet : IReadOnlySet<T>
        where TEnumerator : IEnumerator<T>
    {
        if (set.Count == 0)
            return true;

        var otherSet = ToHashSet(other, comparer);
        return set.Count <= otherSet.Count && ContainsAll(otherSet, items);
    }

    public static bool IsSupersetOf<TSet, T>(TSet set, IEnumerable<T> other) where TSet : IReadOnlySet<T>
    {
        if (other is HashSet<T> otherSet)
            return ContainsAll(set, otherSet);

        foreach (var item in other)
        {
            if (!set.Contains(item))
                return false;
        }

        return true;
    }

    public static bool Overlaps<TSet, T>(TSet set, IEnumerable<T> other) where TSet : IReadOnlySet<T>
    {
        if (set.Count == 0)
            return false;

        if (other is HashSet<T> otherSet)
        {
            foreach (var item in otherSet)
            {
                if (set.Contains(item))
                    return true;
            }

            return false;
        }

        foreach (var item in other)
        {
            if (set.Contains(item))
                return true;
        }

        return false;
    }

    public static bool SetEquals<TSet, T>(TSet set, IEnumerable<T> other, IEqualityComparer<T> comparer) where TSet : IReadOnlySet<T>
    {
        var otherSet = ToHashSet(other, comparer);
        return otherSet.Count == set.Count && ContainsAll(set, otherSet);
    }

    /// <summary>
    /// Determines whether the set contains every item of the hash set.
    /// </summary>
    private static bool ContainsAll<TSet, T>(TSet set, HashSet<T> items) where TSet : IReadOnlySet<T>
    {
        foreach (var item in items)
        {
            if (!set.Contains(item))
                return false;
        }

        return true;
    }

    /// <summary>
    /// Determines whether the hash set contains every item that the enumerator gives.
    /// </summary>
    private static bool ContainsAll<TEnumerator, T>(HashSet<T> set, TEnumerator items) where TEnumerator : IEnumerator<T>
    {
        while (items.MoveNext())
        {
            if (!set.Contains(items.Current))
                return false;
        }

        return true;
    }

    /// <summary>
    /// Gets the items of a collection as a hash set with the specified comparer, which is the collection itself if it is one already.
    /// </summary>
    public static HashSet<T> ToHashSet<T>(IEnumerable<T> other, IEqualityComparer<T> comparer)
    {
        return other is HashSet<T> otherSet && otherSet.Comparer.Equals(comparer) ? otherSet : new HashSet<T>(other, comparer);
    }
}
