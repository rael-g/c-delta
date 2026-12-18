struct Table
{
    public int[] Cells = [1, 2, 3];

    public Table()
    {
    }

    public readonly int Total()
    {
        ReadOnlySpan<int> view = Cells;
        int total = 0;
        foreach (int cell in view)
        {
            total += cell;
        }

        return total;
    }
}

static class Program
{
    public static readonly Table Shared = new();

    static int Last(in Table table)
    {
        ReadOnlySpan<int> view = table.Cells;
        return view[view.Length - 1] + table.Cells[0];
    }

    static int Main()
    {
        Table table = new();
        ReadOnlySpan<int> shared = Shared.Cells;
        return table.Total() + Last(in table) + shared[1] == 6 + 4 + 2 ? 42 : 1;
    }
}
