static class Program
{
    static int Classify(int n) => n switch
    {
        < 0 => 1,
        0 => 2,
        > 0 and < 10 => 3,
        _ => 4,
    };

    static int Main()
    {
        if (Classify(-1) != 1 || Classify(0) != 2 || Classify(5) != 3 || Classify(50) != 4) return 1;
        (int, int) pair = (1, 2);
        if (pair is not (1, 2)) return 2;
        if (pair is not { Item1: 1, Item2: 2 }) return 3;
        int value = 7;
        if (value is var copy && copy != 7) return 5;
        if (value is int typed && typed != 7) return 6;
        if (value is not (1 or 7)) return 7;
        return 0;
    }
}
