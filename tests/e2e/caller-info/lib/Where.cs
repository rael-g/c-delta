using System.Runtime.CompilerServices;
using Std;

namespace Where;

public static class Reporter
{
    public static void Report([CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        Debug.Print(file);
        if (line == 7) Debug.Print(" line of the call\n"u8);
    }

    public static void Own() => Report();
}
