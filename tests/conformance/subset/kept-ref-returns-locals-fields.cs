ref struct Holder
{
    public ref int Target;
}

static class Program
{
    static ref int Pick(ref int a, ref int b, bool first) => ref first ? ref a : ref b;

    static int Main()
    {
        int x = 1;
        int y = 2;
        ref int chosen = ref Pick(ref x, ref y, false);
        chosen = 9;
        if (y != 9) return 1;
        var h = new Holder { Target = ref x };
        h.Target = 7;
        return x == 7 ? 0 : 2;
    }
}
