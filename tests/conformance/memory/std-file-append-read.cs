using Std;

static class Program
{
    static int Main()
    {
        _ = File.Open("cdelta-std-file-append.tmp", FileMode.Append, FileAccess.ReadWrite);
        return 0;
    }
}
