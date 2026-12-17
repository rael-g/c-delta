ref struct Window
{
    public Span<int> Items;

    public int Sum()
    {
        int total = 0;
        foreach (int item in Items) total += item;
        return total;
    }
}

static unsafe class Program
{
    static int Main()
    {
        int* storage = stackalloc int[3];
        Span<int> data = new Span<int>(storage, 3);
        data[0] = 1;
        data[1] = 2;
        data[2] = 3;
        var window = new Window { Items = data };
        return window.Sum() == 6 ? 0 : 1;
    }
}
