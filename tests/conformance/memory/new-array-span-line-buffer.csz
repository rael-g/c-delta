using System;

static class Program
{
    static int Sum(ReadOnlySpan<byte> bytes)
    {
        int total = 0;
        foreach (byte b in bytes)
        {
            total += b;
        }

        return total;
    }

    static int Main()
    {
        Span<byte> buffer = new byte[32];
        if (buffer.Length != 32)
        {
            return 1;
        }

        for (int i = 0; i < buffer.Length; i++)
        {
            if (buffer[i] != 0)
            {
                return 2;
            }
        }

        buffer[3] = 7;
        buffer[31] = 5;
        return Sum(buffer) == 12 && Sum(new byte[8]) == 0 ? 0 : 3;
    }
}
