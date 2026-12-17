static class Program
{
    static ref int Pick(ref int a, ref int b, bool first)
    {
        if (first) return ref a;
        return ref b;
    }

    static int Main()
    {
        int x = 1;
        int y = 2;
        ref int chosen = ref Pick(ref x, ref y, false);
        chosen = 9;
        return y == 9 && x == 1 ? 0 : 1;
    }
}
