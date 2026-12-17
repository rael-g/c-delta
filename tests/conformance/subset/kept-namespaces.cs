namespace Outer.Inner
{
    static class Math2
    {
        public static int Twice(int x) => x * 2;
    }
}

static class Program
{
    static int Main() => Outer.Inner.Math2.Twice(21) == 42 ? 0 : 1;
}
