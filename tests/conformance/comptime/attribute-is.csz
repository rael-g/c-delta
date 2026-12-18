using System;

namespace Other
{
    class MarkAttribute : Attribute
    {
    }
}

static class Program
{
    class MarkAttribute : Attribute
    {
    }

    class OnAttribute<T> : Attribute
    {
    }

    [Mark]
    public struct Local
    {
    }

    [Other.Mark]
    public struct Foreign
    {
    }

    [On<int>]
    public struct Constructed
    {
    }

    static int Count<T>()
    {
        int found = 0;
        foreach (var attribute in TypeInfo.Of<T>().Attributes)
        {
            if (attribute.Is(typeof(MarkAttribute)))
                found += 1;
            if (attribute.Is(typeof(Other.MarkAttribute)))
                found += 10;
            if (attribute.Is(typeof(OnAttribute<>)))
                found += 100;
            if (attribute.Is(typeof(OnAttribute<int>)))
                found += 1000;
            if (attribute.Is(typeof(OnAttribute<long>)))
                found += 10000;
        }

        return found;
    }

    static int Main()
    {
        if (Comptime(() => Count<Local>()) != 1)
            return 1;
        if (Comptime(() => Count<Foreign>()) != 10)
            return 2;
        return Comptime(() => Count<Constructed>()) == 1100 ? 0 : 3;
    }
}
