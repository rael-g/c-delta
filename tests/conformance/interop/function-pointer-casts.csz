static unsafe class Program
{
    static int Twice(int value) => value * 2;

    static int Main()
    {
        delegate*<int, int> function = &Twice;
        nint address = (nint)function;
        delegate*<int, int> fromInteger = (delegate*<int, int>)address;
        void* pointer = (void*)function;
        delegate*<int, int> fromPointer = (delegate*<int, int>)pointer;
        delegate*<void> erased = (delegate*<void>)function;
        delegate*<int, int> restored = (delegate*<int, int>)erased;
        return fromInteger(1) + fromPointer(2) + restored(3);
    }
}
