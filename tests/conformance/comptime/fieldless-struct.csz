using CDelta;

static class Program
{
    public struct Empty
    {
        public readonly int Answer() => 40;
    }

    public struct Pair
    {
        public Empty First;

        public byte Second;
    }

    public static readonly Empty Constant = Comptime(() => new Empty());

    static int Measure() => TypeInfo.Of<Empty>().Size * 10 + TypeInfo.Of<Empty>().Alignment;

    public static readonly int Measured = Measure();

    static unsafe int Main()
    {
        var pair = new Pair();
        pair.Second = 2;
        bool sizes = Measured == 11 && sizeof(Empty) == 1 && sizeof(Pair) == 2;
        return sizes ? Constant.Answer() + pair.Second : 1;
    }
}
