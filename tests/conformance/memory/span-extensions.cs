using Std;

static class Program
{
    static int Main()
    {
        ReadOnlySpan<byte> text = "abcabc"u8;
        int total = text.IndexOf((byte)'c') == 2 ? 1 : 0;
        total += text.LastIndexOf((byte)'a') == 3 ? 2 : 0;
        total += text.IndexOf("ca"u8) == 2 ? 4 : 0;
        total += text.LastIndexOf("ab"u8) == 3 ? 8 : 0;
        total += text.StartsWith("abc"u8) && !text.StartsWith("bc"u8) ? 16 : 0;
        total += text.EndsWith("bc"u8) && !text.EndsWith("abcabcd"u8) ? 32 : 0;
        total += text.IndexOf("x"u8) == -1 && text.IndexOf(""u8) == 0 && text.LastIndexOf(""u8) == 6 ? 64 : 0;
        Span<int> numbers = [3, 5, 7];
        total += numbers.IndexOf(7) == 2 && Mem.Eql<int>(numbers, numbers) ? 128 : 0;
        return total;
    }
}
