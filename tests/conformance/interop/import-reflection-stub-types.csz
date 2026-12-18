using CDelta;

[Import("kinds.h", IncludeDirs = ["headers"], Only = ["kinds"])]
static unsafe partial class K { }

static unsafe class Program
{
    static int Main()
    {
        if (!Comptime(() => TypeInfo.Of<K.kinds>().Fields[0].Type == TypeInfo.Of<int>())) return 1;
        if (!Comptime(() => TypeInfo.Of<K.kinds>().Fields[1].Type == TypeInfo.Of<CLong>())) return 2;
        if (!Comptime(() => TypeInfo.Of<K.kinds>().Fields[2].Type == TypeInfo.Of<byte>())) return 3;
        return 0;
    }
}
