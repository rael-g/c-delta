using Std;

struct Roster(IAllocator allocator) : IDisposable
{
    public List<string> Names = new(allocator);
    public Dictionary<string, int> Scores = new(allocator);

    public void Dispose()
    {
        Names.Dispose();
        Scores.Dispose();
    }
}

static class Program
{
    static int Main()
    {
        using var roster = new Roster(Heap.C());
        roster.Names.Add("a");
        roster.Names.Add("b");
        roster.Scores.TryAdd("a", 40);
        roster.Scores.TryAdd("b", 2);
        return roster.Names.Count() + roster.Scores["a"];
    }
}
