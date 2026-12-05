using System.Runtime.CompilerServices;

static unsafe class Program
{
    static int Main()
    {
        int value = 40;
        int* address = (int*)Unsafe.AsPointer(ref value);
        *address += 2;
        return value == 42 ? 0 : 1;
    }
}
