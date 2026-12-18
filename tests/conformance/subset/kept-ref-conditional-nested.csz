static class Program
{
    static ref readonly int Read(in int a, in int b, bool first) => ref first ? ref a : ref b;

    static int Main()
    {
        int a = 1;
        int b = 2;
        int c = 3;
        bool outer = false;
        bool inner = false;
        ref int r = ref outer ? ref a : ref (inner ? ref b : ref c);
        r = 30;
        if (a != 1 || b != 2 || c != 30) return 1;
        inner = true;
        ref int s = ref outer ? ref a : ref (inner ? ref b : ref c);
        s = 20;
        if (a != 1 || b != 20 || c != 30) return 2;
        ref readonly int t = ref Read(in a, in b, false);
        if (t != 20) return 3;
        return 0;
    }
}
