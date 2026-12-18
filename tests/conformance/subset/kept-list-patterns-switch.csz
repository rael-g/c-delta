static unsafe class Program
{
    static int Classify(ReadOnlySpan<int> values) => values switch
    {
        [] => 10,
        [0] => 11,
        [var only] => 12 + only,
        [1, 2] => 20,
        [1, .., 9] => 30,
        [_, var second, ..] when second > 100 => 40,
        [.., var last] => 50 + last,
    };

    static int Main()
    {
        int* storage = stackalloc int[4];
        Span<int> list = new Span<int>(storage, 4);
        list[0] = 1;
        list[1] = 2;
        list[2] = 3;
        list[3] = 9;
        if (Classify(list.Slice(0, 0)) != 10) return 1;
        if (Classify(list.Slice(0, 1)) != 12 + 1) return 2;
        list[0] = 0;
        if (Classify(list.Slice(0, 1)) != 11) return 3;
        list[0] = 1;
        if (Classify(list.Slice(0, 2)) != 20) return 4;
        if (Classify(list) != 30) return 5;
        list[3] = 8;
        list[1] = 500;
        if (Classify(list) != 40) return 6;
        list[1] = 2;
        if (Classify(list) != 58) return 7;
        return 0;
    }
}
