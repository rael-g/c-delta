static class Extensions
{
    public static int Doubled(this int value) => value * 2;

    extension(int value)
    {
        public int Tripled() => value * 3;
    }
}

static class Program
{
    static int Main() => 4.Doubled() + 2.Tripled() == 14 ? 0 : 1;
}
