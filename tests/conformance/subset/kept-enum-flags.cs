[Flags]
enum Access
{
    None = 0,
    Read = 1,
    Write = 2,
}

static class Program
{
    static int Main()
    {
        Access both = Access.Read | Access.Write;
        if ((both & Access.Write) == Access.None) return 1;
        return (int)both == 3 ? 0 : 2;
    }
}
