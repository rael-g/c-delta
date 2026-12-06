using System.Diagnostics;
using Std;

namespace CDelta.Testing.Substitutes;

[StackTraceHidden]
static class Failure
{
    public static void Raise() => throw Panic("substitute check failed"u8);
}
