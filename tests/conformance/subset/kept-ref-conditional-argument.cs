static class Program
{
    static void Set(ref int target, int value) => target = value;

    static int Main()
    {
        int a = 1;
        int b = 2;
        bool first = false;
        Set(ref first ? ref a : ref b, 7);
        if (a != 1 || b != 7) return 1;
        first = true;
        Set(ref first ? ref a : ref b, 8);
        if (a != 8 || b != 7) return 2;
        return 0;
    }
}
