struct Cells
{
    public int[] Values = [1, 2, 3];

    public Cells()
    {
    }
}

static class Program
{
    static int Main()
    {
        Cells first = new();
        Cells second = first;
        second.Values[0] = 9;
        first.Values[2] = 7;
        return first.Values[0] == 1 && first.Values[2] == 7 && second.Values[0] == 9 && second.Values[2] == 3 ? 42 : 1;
    }
}
