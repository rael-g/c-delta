using System.Runtime.CompilerServices;

static class Program
{
    static void Check(bool held, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        if (!held) throw Panic("check failed"u8, file, line);
    }

    static void Main()
    {
        Check(false);
    }
}
