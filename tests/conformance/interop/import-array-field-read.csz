[Import("bridge.h", IncludeDirs = ["headers"], Only = ["bridge"])]
static unsafe partial class B { }

static unsafe class Program
{
    private const int First = 3;
    private const int Second = 4;

    static int Main()
    {
        B.bridge value = default;
        value.points[0].x = First;
        value.points[1].y = Second;
        B.bridge copy = value;
        value.points[0].x = 0;
        return copy.points[0].x + copy.points[1].y == First + Second ? 0 : 1;
    }
}
