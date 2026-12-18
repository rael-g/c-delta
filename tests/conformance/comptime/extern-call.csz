using System.Runtime.InteropServices;

static class Program
{
    public static readonly int Value = Read();

    [DllImport("c")]
    static extern int abs(int value);

    static int Read() => abs(-1);

    static int Main() => Value;
}
