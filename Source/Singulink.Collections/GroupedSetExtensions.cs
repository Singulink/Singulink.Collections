using Singulink.Collections.Internal;

namespace Singulink.Collections;

/// <summary>
/// Provides extension methods for grouped sets.
/// </summary>
public static class GroupedSetExtensions
{
    /// <summary>
    /// Returns a live <see cref="ILookup{TKey, TElement}"/> view of the grouped set. The view reflects changes made to the underlying set, which cannot be
    /// changed through it.
    /// </summary>
    /// <param name="set">The grouped set to view as a lookup.</param>
    public static ILookup<TKey, TItem> AsLookup<TKey, TItem>(this GroupedSet<TKey, TItem> set)
        where TKey : notnull
        where TItem : notnull
    {
        return new GroupedSetLookupAdapter<TKey, TItem>(set);
    }

    /// <inheritdoc cref="AsLookup{TKey, TItem}(GroupedSet{TKey, TItem})"/>
    public static ILookup<TKey, TItem> AsLookup<TKey, TItem>(this ReadOnlyGroupedSet<TKey, TItem> set)
        where TKey : notnull
        where TItem : notnull
    {
        return new GroupedSetLookupAdapter<TKey, TItem>(set.Set);
    }

    /// <summary>
    /// Creates a snapshot <see cref="ILookup{TKey, TElement}"/> by copying the current contents of the grouped set. Subsequent changes to the set are not
    /// reflected in the returned lookup.
    /// </summary>
    /// <param name="set">The grouped set to snapshot.</param>
    /// <param name="keyComparer">The key comparer to use for the returned lookup, or <see langword="null"/> to use the default comparer. This does not
    /// default to the comparer used by the source set.</param>
    /// <exception cref="ArgumentException"><paramref name="keyComparer"/> considers two keys of the set equal.</exception>
    public static ILookup<TKey, TItem> ToLookup<TKey, TItem>(this GroupedSet<TKey, TItem> set, IEqualityComparer<TKey>? keyComparer = null)
        where TKey : notnull
        where TItem : notnull
    {
        return set.CreateLookup(keyComparer);
    }

    /// <inheritdoc cref="ToLookup{TKey, TItem}(GroupedSet{TKey, TItem}, IEqualityComparer{TKey})"/>
    public static ILookup<TKey, TItem> ToLookup<TKey, TItem>(this ReadOnlyGroupedSet<TKey, TItem> set, IEqualityComparer<TKey>? keyComparer = null)
        where TKey : notnull
        where TItem : notnull
    {
        return set.Set.CreateLookup(keyComparer);
    }
}
