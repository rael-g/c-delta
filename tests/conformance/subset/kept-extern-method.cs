static unsafe class Program
{
    [System.Runtime.InteropServices.DllImport("c")]
    static extern int abs(int value);

    static int Main() => abs(-3) == 3 ? 0 : 1;
}
