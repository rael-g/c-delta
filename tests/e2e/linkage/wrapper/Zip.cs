namespace Wrapper;

[Import("zlib.h")]
static unsafe partial class Z { }

public static unsafe class Zip
{
    public static bool Present() => Z.zlibVersion() != null;
}
