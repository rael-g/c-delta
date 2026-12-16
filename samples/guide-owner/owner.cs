using Std;

struct Roster : IDisposable
{
    public List<string> Names;
    public Dictionary<string, int> Scores;

    public Roster(IAllocator allocator)
    {
        Names = new List<string>(allocator);
        Scores = new Dictionary<string, int>(allocator);
    }

    public void Add(string name, int score)
    {
        Names.Add(name);
        Scores.TryAdd(name, score);
    }

    public void Dispose()
    {
        Names.Dispose();
        Scores.Dispose();
    }
}

static class Program
{
    static int Best(IAllocator allocator)
    {
        using Roster roster = new(allocator);
        roster.Add("ana", 12);
        roster.Add("bo", 30);
        roster.Add("cy", 5);
        int best = 0;
        foreach (string name in roster.Names)
        {
            int score = roster.Scores[name];
            if (score > best)
            {
                best = score;
            }
        }

        return best;
    }

    static Result Main()
    {
        Console.WriteLine($"best {Best(Heap.C())}").Try();
        return default;
    }
}
