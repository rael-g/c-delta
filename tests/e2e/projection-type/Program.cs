[Import("vec.h", IncludeDirs = ["."], Only = ["ke_"], Project = "Ke")]
static unsafe partial class Raw { }

namespace Mine
{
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
        return sum.X == 4 && sum.Y == 6 ? 0 : 1;
    }
}
