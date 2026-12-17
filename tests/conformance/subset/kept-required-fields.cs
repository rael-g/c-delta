struct Config
{
    public required int Size;
    public int Extra;
}

static class Program
{
    static int Main()
    {
        var c = new Config { Size = 3 };
        return c.Size == 3 ? 0 : 1;
    }
}
