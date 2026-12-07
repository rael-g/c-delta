[Import("constants.h", IncludeDirs = ["headers"], Only = ["cn_"])]
static unsafe partial class N { }

static unsafe class Program
{
    static int Main()
    {
        return N.other_limit;
    }
}
