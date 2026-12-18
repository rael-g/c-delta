using System;

static class Program
{
    static int Main()
    {
        Span<int> first = default;
        Span<int> second = default;
        for (int i = 0; i < 2; i++)
        {
            Span<int> block = new int[2];
            block[0] = i + 1;
            block[1] = i + 2;
            if (i == 0) first = block;
            else second = block;
        }

        return first[0] * 10 + second[0] + (first[1] == 2 ? 100 : 0);
    }
}
