using CDelta;

static class Program
{
    public static int Calls;

    static Result<Void, Fault> Step(bool fails)
    {
        Calls++;
        if (fails) return Fault.Broken;
        return default;
    }

    static Result<Void, Fault> Twice(bool fails)
    {
        Result<Void, Fault> first = Step(false);
        _ = first.Try();
        _ = Step(fails).Try();
        return default;
    }

    static int Main()
    {
        if (Twice(false).IsError) return 1;
        if (!Twice(true).IsError) return 2;
        return Calls == 4 ? 0 : 3;
    }
}

enum Fault
{
    Broken,
}
