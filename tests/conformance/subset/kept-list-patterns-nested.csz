struct Pair
{
    public int Left;
    public int Right;
}

static unsafe class Program
{
    static int Main()
    {
        Pair* storage = stackalloc Pair[3];
        Span<Pair> pairs = new Span<Pair>(storage, 3);
        pairs[0] = new Pair { Left = 1, Right = 10 };
        pairs[1] = new Pair { Left = 2, Right = 20 };
        pairs[2] = new Pair { Left = 3, Right = 30 };
        if (pairs is not [{ Left: 1 }, { Right: > 15 }, { Left: 3, Right: var r }] || r != 30) return 1;
        if (pairs is [{ Left: 2 }, ..]) return 2;
        if (pairs is not [_, .. [{ Left: 2 }, { Right: 30 }]]) return 3;
        if (pairs is [_, .. [_]]) return 4;
        if (pairs is not ([_, _, _] and [var first, ..]) || first.Left != 1) return 5;
        return 0;
    }
}
