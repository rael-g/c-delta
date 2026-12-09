static unsafe class Program
{
    static int Main()
    {
        byte* bytes = stackalloc byte[16];
        int* misaligned = (int*)(bytes + 1);
        return misaligned == null ? 1 : 0;
    }
}
