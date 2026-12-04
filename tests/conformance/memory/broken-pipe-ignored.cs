static class Program
{
    private const int BrokenPipeSignal = 13;

    [DllImport("c")]
    private static extern int raise(int signal);

    static int Main()
    {
        _ = raise(BrokenPipeSignal);
        return 7;
    }
}
