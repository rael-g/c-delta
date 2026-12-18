static class Program
{
    static int Main()
    {
        int a = 1;
        int b = 2;
        bool first = true;
        (first ? ref a : ref b) = 5;
        if (a != 5 || b != 2) return 1;
        first = false;
        (first ? ref a : ref b) = 6;
        if (a != 5 || b != 6) return 2;
        (first ? ref a : ref b) += 4;
        if (a != 5 || b != 10) return 3;
        return 0;
    }
}
