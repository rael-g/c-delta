file struct Hidden
{
    public int Value;
}

static class Program
{
    static int Main()
    {
        var h = new Hidden();
        h.Value = 3;
        return h.Value == 3 ? 0 : 1;
    }
}
