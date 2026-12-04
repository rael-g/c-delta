using CDelta;

struct Rules
{
    public static bool Even(int x) => x % 2 == 0;
}

static class P
{
    delegate bool Predicate(int x);

    static bool Holds(int x)
    {
        Predicate even = TypeInfo.Of<Rules>().Methods[0].As<Predicate>();
        return even(x);
    }

    static int Main() => Comptime(() => Holds(4)) ? 0 : 1;
}
