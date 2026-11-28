static unsafe class Program
{
    [Interrupt(InterruptKind.Irq)]
    static void Handler()
    {
    }

    static int Main()
    {
        delegate*<void> table = &Handler;
        table();
        return 0;
    }
}
