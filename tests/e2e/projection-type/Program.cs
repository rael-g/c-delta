using System.Runtime.InteropServices;

[Import("vec.h", IncludeDirs = ["."], Only = ["ke_"], Project = "Ke")]
static unsafe partial class Raw { }

namespace Mine
{
    [StructLayout(LayoutKind.Explicit)]
    public struct Word
    {
        [FieldOffset(0)] public uint Bits;
        [FieldOffset(0)] public float Value;
    }

    public struct Vec2
    {
        public float X;
        public float Y;
    }
}

static class Program
{
    static int Main()
    {
        Mine.Vec2 a = new Mine.Vec2 { X = 1, Y = 2 };
        Mine.Vec2 b = new Mine.Vec2 { X = 3, Y = 4 };
        Mine.Vec2 sum = Ke.Api.Add(a, b);
        Mine.Word word = default;
        word.Value = 1.5f;
        Mine.Word copy = Ke.Api.Bits(word);
        return sum.X == 4 && sum.Y == 6 && copy.Value == 1.5f ? 0 : 1;
    }
}
