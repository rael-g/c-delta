using CDelta;

namespace App;

enum Level
{
    Low,
    High,
}

static class Program
{
    static int Main()
    {
        return (int)Builtin.Option<Level>("Level") + Builtin.Option<string>("Name").Bytes.Length * 10
            + (int)Builtin.Option<long>("Wide") * 100 + Builtin.Option<byte>("Free") - 500;
    }
}
