namespace Sample;

static unsafe class Program
{
    static int Recurse(int depth)
    {
        byte* page = stackalloc byte[256];
        page[0] = 1;
        return Recurse(depth + 1) + page[0];
    }

    static int Main()
    {
        return Recurse(0);
    }
}
