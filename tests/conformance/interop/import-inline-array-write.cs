[Import("bridge.h", IncludeDirs = ["headers"], Only = ["bridge"])]
static unsafe partial class B { }

static unsafe class Program
{
    private const int First = 3;
    private const int Second = 4;

    static int Main()
    {
        B.bridge source = default;
        source.points[0].x = First;
        source.points[1].y = Second;
        B.bridge target = default;
        target.points = source.points;
        source.points[0].x = 0;
        return B.bridge_sum(&target) == First + Second ? 0 : 1;
    }
}
