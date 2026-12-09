using CDelta;
using Std;

static class Program
{
    static int Main()
    {
        var c = new CAllocator();
        var debug = new DebugAllocator(Interface<IAllocator>.Of(ref c));
        IAllocator allocator = Interface<IAllocator>.Of(ref debug);
        var ages = new Dictionary<string, int>(allocator);
        if (ages.Add("ann", 1).IsError || ages.Add("bob", 2).IsError) return 1;
        if (!ages.Add("ann", 3).IsError) return 2;
        for (int i = 0; i < 40; i++)
        {
            var numbers = new Dictionary<int, int>(allocator);
            numbers.GetValueRefOrAddDefault(i, out _) = i;
            if (numbers[i] != i) return 3;
            numbers.Dispose();
        }

        if (ages.TryAdd("cid", 4) != true || ages.Count() != 3) return 4;
        ages.GetValueRefOrAddDefault("bob", out bool known) += 10;
        if (!known || ages["bob"] != 12 || ages.GetValueOrDefault("zed") != 0) return 5;
        if (!ages.Remove("ann", out int removed) || removed != 1 || ages.ContainsKey("ann")) return 6;
        int order = 0;
        foreach (var pair in ages) order = order * 100 + pair.Value;
        if (order != 412) return 7;

        var squares = new Dictionary<int, int>(allocator);
        for (int i = 0; i < 100; i++) if (squares.Add(i, i * i).IsError) return 11;
        for (int i = 0; i < 100; i += 2) squares.Remove(i);
        for (int i = 1; i < 100; i += 2)
        {
            if (!squares.TryGetValue(i, out int square) || square != i * i) return 8;
        }

        var set = new HashSet<int>(allocator);
        if (!set.Add(5) || set.Add(5) || !set.Add(6) || !set.Contains(5) || !set.Remove(5)) return 9;
        int left = 0;
        foreach (int item in set) left += item;
        set.Dispose();
        squares.Dispose();
        ages.Dispose();
        if (debug.LiveCount() != 0) return 10;
        debug.Dispose();
        return left;
    }
}
