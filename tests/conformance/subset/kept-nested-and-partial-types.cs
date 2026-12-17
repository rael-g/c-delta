partial struct Pair
{
    public int A;

    public struct Inner
    {
        public int V;
    }

    public enum Kind
    {
        One = 1,
    }
}

partial struct Pair
{
    public int B;

    public int Sum() => A + B;
}

static class Program
{
    static int Main()
    {
        var p = new Pair { A = 1, B = 2 };
        var inner = new Pair.Inner { V = 4 };
        return p.Sum() + inner.V + (int)Pair.Kind.One == 8 ? 0 : 1;
    }
}
