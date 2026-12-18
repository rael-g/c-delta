using CDelta;

[Import("flexible.h", IncludeDirs = ["headers"], Only = ["packet", "packet_copy"])]
static unsafe partial class F { }

static class Program
{
    static int Main()
    {
        F.packet_copy();
        return 0;
    }
}
