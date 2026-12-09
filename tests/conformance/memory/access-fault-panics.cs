static unsafe class Program
{
    static int Main()
    {
        int* wild = (int*)0x10;
        return *wild;
    }
}
