namespace Other;

static class Helper
{
    public static int Twice(int x) => x * 2;
}

static class Program
{
    static int Main() => Other.Helper.Twice(21) == 42 ? 0 : 1;
}
