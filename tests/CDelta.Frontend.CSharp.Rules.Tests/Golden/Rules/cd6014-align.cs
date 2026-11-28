using System.Runtime.InteropServices;

[Align(16)]
struct Wide { public int Value; }

[Align(12)]
struct Odd { public int Value; }

[StructLayout(LayoutKind.Explicit)]
struct Placed
{
    [FieldOffset(0)] public int A;
    [FieldOffset(4)] [Align(8)] public int B;
    [FieldOffset(8)] [Align(8)] public int C;
}

struct Plain
{
    [Align(3)] public int Bad;
    [Align(32)] public int Good;
}
