static class Program
{
    static unsafe int Main()
    {
        System.ReadOnlySpan<byte> text = "ab"u8;
        fixed (byte* start = text)
        {
            return start[0] + start[1] - 'a' - 'b';
        }
    }
}
