struct Table
{
    public int[] Cells = [1, 2, 3];

    public Table()
    {
    }

    public readonly int Poke()
    {
        Cells[1] = 9;
        return Cells[1];
    }
}

static class Program
{
    static int Main()
    {
        Table table = new();
        return table.Poke();
    }
}
