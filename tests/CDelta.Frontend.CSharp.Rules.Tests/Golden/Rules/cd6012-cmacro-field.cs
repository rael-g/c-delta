static unsafe class C
{
    [CMacro("(&counter)")] public static readonly int* Counter;

    [CMacro("LIMIT")] public static readonly int Limit;
}

static unsafe class Program
{
    static void Take(ref readonly int value) { }

    static int Main()
    {
        int* address = C.Counter;
        int* wrong = &C.Limit;
        Take(in C.Limit);
        return *address + *wrong;
    }
}
