using Std;

static class Program
{
    static int LongestField(IAllocator allocator, string table)
    {
        int longest = 0;
        foreach (string line in table.EnumerateLines())
        {
            foreach (string field in line.Split(",", StringSplitOptions.TrimEntries))
            {
                string upper = field.ToUpper(allocator);
                if (upper.Bytes.Length > longest)
                {
                    longest = upper.Bytes.Length;
                }
            }
        }

        return longest;
    }

    static void Main()
    {
        using IArena memory = Heap.Arena(Heap.C());
        for (int pass = 1; pass <= 3; pass++)
        {
            string table = string.Format(memory, $"id, name\n{pass}, Beatrice{pass}\n");
            int longest = LongestField(memory, table);
            Console.WriteLine($"pass {pass}: longest {longest}");
            memory.Reset();
        }
    }
}
