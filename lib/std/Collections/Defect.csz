using System.Diagnostics;

namespace Std;

internal static class Defect
{
    [StackTraceHidden]
    public static void Illegal(ReadOnlySpan<byte> message)
    {
#if MODE_DEBUG || MODE_RELEASE_SAFE
        throw Panic(message);
#else
        throw Unreachable();
#endif
    }
}
