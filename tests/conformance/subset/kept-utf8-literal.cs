static class Program
{
    static int Main()
    {
        ReadOnlySpan<byte> bytes = "héllo"u8;
        return bytes.Length == 6 ? 0 : 1;
    }
}
