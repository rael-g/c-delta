using CDelta;

static class P
{
    [CompileErrorAtCaller]
    static void Require([Comptime] int size)
    {
        if (size > 4)
        {
            CompileError("at most four"u8);
        }
    }

    [CompileErrorAtCaller]
    static void Through([Comptime] int size) => Require(size);

    static int Main()
    {
        Through(2);
        Through(8);
        return 0;
    }
}
