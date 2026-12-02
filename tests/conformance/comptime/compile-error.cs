static class Program
{
    static unsafe int Bits<T>() where T : unmanaged
    {
        if (sizeof(T) > 4)
            CompileError("Bits supports up to 32 bits");
        return sizeof(T) * 8;
    }

    static int Main() => Bits<long>();
}
