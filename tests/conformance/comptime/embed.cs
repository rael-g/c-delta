static class Program
{
    public static readonly int Total = Sum(Embed("data/embed.txt"));

    static int Sum(ReadOnlySpan<byte> data)
    {
        int total = 0;
        for (int i = 0; i < data.Length; i++)
            total += data[i];
        return total;
    }

    static int Main()
    {
        ReadOnlySpan<byte> data = Embed("data/embed.txt");
        return data.Length * 1000 + data[0] + (Total == Sum(data) ? 1 : 100) > 6000 ? 42 : 1;
    }
}
