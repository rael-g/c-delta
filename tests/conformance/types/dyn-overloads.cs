interface IPen
{
    int Draw(int length);

    int Draw(int length, int width);

    int Draw(long length);
}

struct Pen : IPen
{
    public int Draw(int length) => length;

    public int Draw(int length, int width) => length * width;

    public int Draw(long length) => (int)length + 100;
}

static class P
{
    static int Main()
    {
        var pen = new Pen();
        var view = Interface<IPen>.Of(ref pen);
        if (view.Draw(3) != 3) return 1;
        if (view.Draw(3, 4) != 12) return 2;
        if (view.Draw(3L) != 103) return 3;
        return 0;
    }
}
