struct Cell
{
    public int Value;
}

static unsafe class Program
{
    static int Main()
    {
        int* items = stackalloc int[4];
        for (int i = 0; i < 4; i++) items[i] = i;
        int* third = items + 2;
        if (*third != 2) return 1;
        if (third - items != 2) return 2;
        if (!(items < third)) return 3;
        Cell cell = new Cell { Value = 9 };
        Cell* pc = &cell;
        return pc->Value == 9 ? 0 : 4;
    }
}
