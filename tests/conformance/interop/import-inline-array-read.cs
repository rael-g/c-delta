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
        var copy = value.points;
        value.points[0].x = 0;
        return copy[0].x + copy[1].y == First + Second ? 0 : 1;
    }
}
