static unsafe class Program
{
    static int Main()
    {
        delegate*<int> callback = null;
        return callback();
    }
}
