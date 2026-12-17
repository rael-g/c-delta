static unsafe class Program
{
    static int Sum(ReadOnlySpan<int> values)
    {
        if (values is [var head, .. var tail])
        {
            return head + Sum(tail);
        }

        return 0;
    }

    static int Main()
    {
        int* storage = stackalloc int[4];
        Span<int> list = new Span<int>(storage, 4);
        list[0] = 1;
        list[1] = 2;
        list[2] = 3;
        list[3] = 4;
        if (list is not [.. var all, _] || all.Length != 3) return 1;
        if (list is not [_, .. var middle, _] || middle.Length != 2 || middle[0] != 2 || middle[1] != 3) return 2;
        if (list is not [.. var front, 4] || front.Length != 3 || front[2] != 3) return 3;
        if (list is [_, .. var rest, _, _, _, _]) return 4;
        if (Sum(list) != 10) return 5;
        Span<int> none = list.Slice(0, 0);
        if (none is [_, ..]) return 6;
        return 0;
    }
}
