[Import("zlib.h", Only = ["compressBound", "Z_OK"], Project = "Zlib")]
static unsafe partial class Raw { }

static class Program
{
    static int Main()
    {
        return Zlib.Api.Ok;
    }
}
