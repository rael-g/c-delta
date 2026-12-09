using CDelta;
using Std;

static class Program
{
    static int Main()
    {
        var c = new CAllocator();
        var debug = new DebugAllocator(Interface<IAllocator>.Of(ref c));
        IAllocator allocator = Interface<IAllocator>.Of(ref debug);
        var list = new List<int>(allocator);
        if (!list.AddWithinCapacity(1).IsError) return 1;
        for (int i = 0; i < 10; i++) list.Add(i);
        if (list.Count() != 10 || list.Capacity() != 16) return 2;
        list.Insert(0, 100);
        list.RemoveRange(1, 2);
        if (!list.Remove(100) || list.Contains(100) || list.IndexOf(5) != 3) return 3;
        list[0] += 40;
        list.AddRange(list.AsSpan());
        list.TrimExcess();
        if (list.Capacity() != 16) return 4;
        int total = 0;
        foreach (int value in list) total += value;
        list.Clear();
        list.TrimExcess();
        if (list.Capacity() != 0) return 5;
        if (list.EnsureCapacity(3).Value != 4) return 6;
        list.Dispose();
        if (debug.LiveCount() != 0) return 7;
        debug.Dispose();
        return total;
    }
}
