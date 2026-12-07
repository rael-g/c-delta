[Import("constants.h", IncludeDirs = ["headers"], Only = ["cn_"])]
static unsafe partial class N { }

static unsafe class Program
{
    static int Main()
    {
        double scaled = N.cn_retries * N.cn_scale;
        return N.cn_retries == 3 && scaled == 1.5 && N.cn_first.id == 7 ? 0 : 1;
    }
}
