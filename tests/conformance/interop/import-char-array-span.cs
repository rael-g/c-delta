[Import("named.h", IncludeDirs = ["headers"], Only = ["named"])]
static unsafe partial class N { }

static unsafe class Program
{
    static int Main()
    {
        N.named value = default;
        Span<byte> text = value.name;
        text[0] = (byte)'o';
        text[1] = (byte)'k';
        text[2] = 0;
        value.id = 3;
        return value.name[0] + text[1] + value.id;
    }
}
