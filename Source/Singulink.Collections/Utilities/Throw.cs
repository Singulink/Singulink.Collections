using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;

namespace Singulink.Collections.Utilities;

[StackTraceHidden]
internal static class Throw
{
    [DoesNotReturn]
    public static void Arg(string message) => throw new ArgumentException(message);

    [DoesNotReturn]
    public static void ArgOutOfRange(string paramName) => throw new ArgumentOutOfRangeException(paramName);

    public static void IfEnumerationCollectionChanged(int enumeratorVersion, int collectionVersion)
    {
        if (collectionVersion != enumeratorVersion)
            EnumerationCollectionChanged();
    }

    [DoesNotReturn]
    public static void EnumerationCollectionChanged() => throw new InvalidOperationException("Collection was modified; enumeration operation may not execute.");

    [DoesNotReturn]
    public static void ConcurrentOperationsNotSupported() => throw new InvalidOperationException(
        "Operations that change a collection must not run at the same time as other operations on it. The collection's state is no longer correct.");

    [DoesNotReturn]
    public static void ChangedDuringOperation() => throw new InvalidOperationException(
        "The collection was changed while an operation on it was in progress, by a comparer or by another thread. Operations that change a collection " +
        "must not run at the same time as other operations on it.");

    [DoesNotReturn]
    public static void ItemAlreadyInOtherGroup() => throw new ArgumentException(
        "The item is already in the set, in a different group. Use AddOrMove to move an item to another group.");

    [DoesNotReturn]
    public static void DefaultGroup() => throw new InvalidOperationException("The group is the default value, which belongs to no grouped set.");

    [DoesNotReturn]
    public static void NullItem(string paramName) => throw new ArgumentException("The items include a null item.", paramName);

    [DoesNotReturn]
    public static void IncompatibleComparer() => throw new InvalidOperationException("The collection's comparer does not support the requested operation.");
}