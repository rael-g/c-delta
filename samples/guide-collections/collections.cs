using Std;

static class Program
{
    static Result<int> CountWords(IAllocator allocator, string text)
    {
        using Dictionary<string, int> counts = new(allocator);
        foreach (string word in text.Split(" ", StringSplitOptions.RemoveEmptyEntries))
        {
            counts.GetValueRefOrAddDefault(word, out _)++;
        }

        int most = 0;
        foreach (var entry in counts)
        {
            if (entry.Value > most)
            {
                most = entry.Value;
            }
        }

        return most;
    }

    static Result Main()
    {
        IAllocator allocator = Heap.C();
        using List<int> squares = new(allocator);
        for (int i = 1; i <= 5; i++)
        {
            squares.Add(i * i);
        }

        foreach (int square in squares)
        {
            Console.WriteLine($"{square}").Try();
        }

        int most = CountWords(allocator, "to be or not to be and to go").Try();
        Console.WriteLine($"most {most}").Try();
        return default;
    }
}
