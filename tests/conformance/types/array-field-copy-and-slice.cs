struct Frame
{
    public byte[] Data = new byte[8];

    public Frame()
    {
    }
}

static class Program
{
    static int Main()
    {
        Frame source = new();
        Span<byte> written = source.Data;
        for (int i = 0; i < written.Length; i++)
        {
            written[i] = (byte)(i + 1);
        }

        Span<byte> middle = written[2..5];
        middle[0] = 100;
        Frame target = new();
        Span<byte> head = target.Data;
        Std.Mem.Copy(source.Data, head);
        Std.Mem.Copy(written.Slice(0, 2), head.Slice(6));
        int total = 0;
        foreach (byte item in target.Data)
        {
            total += item;
        }

        return total == 1 + 2 + 100 + 4 + 5 + 1 + 2 + 8 - 2 && middle.Length == 3 && head[6] == 1 ? 42 : 1;
    }
}
