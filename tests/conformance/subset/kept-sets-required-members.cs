using System.Diagnostics.CodeAnalysis;

struct Config
{
    public required int Size;
    public int Extra;

    [SetsRequiredMembers]
    public Config(int size)
    {
        Size = size;
        Extra = 0;
    }
}

static class Program
{
    static int Main()
    {
        var c = new Config(4);
        return c.Size == 4 && c.Extra == 0 ? 0 : 1;
    }
}
