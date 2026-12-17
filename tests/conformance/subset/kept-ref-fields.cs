ref struct Cursor
{
    public ref int Slot;

    public Cursor(ref int slot)
    {
        Slot = ref slot;
    }
}

ref struct View
{
    public ref readonly int Slot;
}

static class Program
{
    static int Main()
    {
        int first = 1;
        int second = 2;
        var cursor = new Cursor(ref first);
        cursor.Slot = 10;
        if (first != 10) return 1;
        cursor.Slot += 5;
        if (first != 15 || second != 2) return 2;
        cursor = new Cursor(ref second);
        cursor.Slot += 5;
        if (second != 7 || first != 15) return 5;
        var view = new View { Slot = ref first };
        if (view.Slot != 15) return 3;
        first = 11;
        if (view.Slot != 11) return 4;
        return 0;
    }
}
