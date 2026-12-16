using System;

static class Program
{
    static int Fill(int n)
    {
        Span<int> items = new int[n];
        for (int i = 0; i < items.Length; i++)
        {
            if (items[i] != 0)
            {
                return -1;
            }

            items[i] = i + 1;
        }

        int total = 0;
        foreach (int item in items)
        {
            total += item;
        }

        return total;
    }

    static int Main() => Fill(4) + Fill(0) + Fill(3) * 10;
}
