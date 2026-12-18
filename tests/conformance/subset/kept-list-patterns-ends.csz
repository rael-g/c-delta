static unsafe class Program
{
    static int Main()
    {
        int* storage = stackalloc int[4];
        Span<int> list = new Span<int>(storage, 4);
        list[0] = 1;
        list[1] = 2;
        list[2] = 5;
        list[3] = 3;
        if (list is not [1, .., 3]) return 1;
        if (list is [1, .., 4]) return 2;
        if (list is not [_, var second, ..] || second != 2) return 3;
        if (list is not [.., var beforeLast, _] || beforeLast != 5) return 4;
        if (list is not [.., var last] || last != 3) return 5;
        if (list is [_, _, _]) return 6;
        if (list is not [_, _, _, _]) return 7;
        if (list is not [_, _, ..]) return 8;
        if (list is [_, _, _, _, _, ..]) return 9;
        ReadOnlySpan<int> view = list;
        if (view is not [1, 2, .., 3]) return 10;
        return 0;
    }
}
