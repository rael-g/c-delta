struct Pair
{
    public int Left;
    public int Right;
}

static class Program
{
    static ref int Pick(ref Pair pair, bool left) => ref left ? ref pair.Left : ref pair.Right;

    static int Main()
    {
        Pair pair = new Pair { Left = 1, Right = 2 };
        Pick(ref pair, false) = 9;
        if (pair.Left != 1 || pair.Right != 9) return 1;
        ref int chosen = ref Pick(ref pair, true);
        chosen = 4;
        if (pair.Left != 4 || pair.Right != 9) return 2;
        return 0;
    }
}
