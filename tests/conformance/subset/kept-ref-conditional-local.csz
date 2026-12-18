static class Program
{
    static int Main()
    {
        int a = 1;
        int b = 2;
        bool first = true;
        ref int r = ref first ? ref a : ref b;
        r = 5;
        if (a != 5 || b != 2) return 1;
        first = false;
        ref int s = ref first ? ref a : ref b;
        s = 6;
        if (a != 5 || b != 6) return 2;
        return 0;
    }
}
