partial struct Calc
{
    public partial int Compute(int x);
}

partial struct Calc
{
    public partial int Compute(int x) => x + 1;
}

static class Program
{
    static int Main() => new Calc().Compute(1) == 2 ? 0 : 1;
}
