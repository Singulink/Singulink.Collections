using System.Runtime.CompilerServices;

namespace Singulink.Collections.Utilities;

/// <summary>
/// Provides the bucket arithmetic for hash tables whose bucket count is a power of two.
/// </summary>
internal static class HashHelpers
{
    /// <summary>
    /// The largest number of entries that a table can hold, which is the maximum length of an array.
    /// </summary>
    public const int MaxCapacity = 0x7FFFFFC7;

    /// <summary>
    /// The number of entries that a table grows to when the first entry is added to it.
    /// </summary>
    public const int DefaultCapacity = 4;

    /// <summary>
    /// The shift that goes with <see cref="EmptyBuckets"/>: 64 minus the base-2 logarithm of its two buckets.
    /// </summary>
    public const int EmptyShift = 63;

    private const int MinBucketCount = 4;
    private const int MaxBucketCount = 1 << 30;

    /// <summary>
    /// The bucket array of a table with no capacity. It has two buckets so that it works with <see cref="EmptyShift"/>, both empty (-1), and it is
    /// shared by every empty table, so nothing is ever written to it.
    /// </summary>
    public static readonly int[] EmptyBuckets = [-1, -1];

    /// <summary>
    /// Gets the bucket of a hash code in a table with the specified shift.
    /// </summary>
    /// <remarks>
    /// The hash code is zero-extended to 64 bits, multiplied by 2^64 divided by the golden ratio, and the highest bits of the 64-bit product are taken
    /// (Fibonacci hashing). Every bit of the hash code affects the bucket, so hash codes that differ only in their high bits or that are all multiples of a
    /// power of two still spread out over the buckets, which a plain bit mask of a power-of-two bucket count would not do.
    /// </remarks>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int GetBucket(int hashCode, int shift) => (int)(((ulong)(uint)hashCode * 0x9E3779B97F4A7C15UL) >> shift);

    /// <summary>
    /// Creates a bucket array with the specified number of buckets, all empty.
    /// </summary>
    /// <remarks>
    /// An empty bucket holds -1, since zero is the index of an entry. On .NET the array is requested without zeroing, so that the fill can be the only write
    /// to it.
    /// </remarks>
    public static int[] AllocateBuckets(int bucketCount)
    {
#if NET
        int[] buckets = GC.AllocateUninitializedArray<int>(bucketCount);
#else
        int[] buckets = new int[bucketCount];
#endif
        buckets.AsSpan().Fill(-1);
        return buckets;
    }

    /// <summary>
    /// Gets the number of buckets for a table that holds the specified number of entries: the smallest power of two that is at least the capacity, so that a
    /// bucket holds one entry on average when the table is full.
    /// </summary>
    public static int GetBucketCount(int capacity)
    {
        int bucketCount = MinBucketCount;

        while (bucketCount < capacity && bucketCount < MaxBucketCount)
            bucketCount <<= 1;

        return bucketCount;
    }

    /// <summary>
    /// Gets the shift that <see cref="GetBucket(int, int)"/> needs for the specified bucket count, which must be a power of two: 64 minus the base-2
    /// logarithm of the bucket count.
    /// </summary>
    public static int GetShift(int bucketCount)
    {
        int shift = 64;

        while (bucketCount > 1)
        {
            bucketCount >>= 1;
            shift--;
        }

        return shift;
    }

    /// <summary>
    /// Gets the capacity that a full table with the specified capacity grows to.
    /// </summary>
    public static int GetGrownCapacity(int capacity)
    {
        if (capacity == 0)
            return DefaultCapacity;

        int newCapacity = unchecked(capacity * 2);

        // The capacity is at the maximum array length already when doubling it overflows or passes the maximum, so go up to the maximum, or by one past it so
        // that allocating the array fails.
        if ((uint)newCapacity > MaxCapacity)
            newCapacity = Math.Max(MaxCapacity, capacity + 1);

        return newCapacity;
    }
}
