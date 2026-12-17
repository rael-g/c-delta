struct Config
{
    public required int Size;
    public int Extra;
}

static class Program
{
    static int Main()
    {
        var c = new Config { Extra = 3 };
        return c.Extra;
    }
}
