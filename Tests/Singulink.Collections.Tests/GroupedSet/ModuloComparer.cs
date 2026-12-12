namespace Singulink.Collections.Tests.GroupedSet;

/// <summary>
/// Treats integers as equal when they have the same remainder, and gives the few hash codes that go with that, so that tables that use it are full of
/// collisions.
/// </summary>
internal sealed class ModuloComparer(int modulus) : IEqualityComparer<int>
{
    public bool Equals(int x, int y) => Mod(x) == Mod(y);

    public int GetHashCode(int obj) => Mod(obj) % 7;

    private int Mod(int value) => ((value % modulus) + modulus) % modulus;
}
