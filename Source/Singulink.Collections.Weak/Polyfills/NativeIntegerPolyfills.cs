#if !NET
using Microsoft.CodeAnalysis;

namespace Singulink.Collections;

// On .NET Standard, nint does not expose the static members of IntPtr, so supply the ones this code uses.
[Embedded]
internal static class NativeIntegerPolyfills
{
    extension(nint)
    {
        public static nint Zero => 0;

        public static int Size => IntPtr.Size;
    }
}
#endif
