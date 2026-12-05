using System.Runtime.CompilerServices;

static class Program
{
    static int Main() => (int)Unsafe.BitCast<float, ulong>(1.0f);
}
