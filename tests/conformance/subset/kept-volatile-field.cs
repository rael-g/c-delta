struct Flag
{
    public volatile int Value;
}

static class Program
{
    static int Main()
    {
        var f = new Flag();
        f.Value = 4;
        return f.Value == 4 ? 0 : 1;
    }
}
