struct Counted
{
    public int Number;
}

struct User
{
    public Counted First;
    public Counted Second;
}

partial struct Totals
{
}

static class Program
{
    [CompilationHook]
    static unsafe void Generate(Compilation compilation, SourceOutput sources, DiagnosticOutput diagnostics)
    {
        int uses = 0;
        foreach (var type in compilation.Types)
        {
            if (Std.Mem.Eql(type.Name, "Counted"u8))
            {
                foreach (var use in compilation.References(type))
                {
                    if (Std.Mem.Eql(use.Within.Name, "User"u8))
                        uses++;
                }
            }
        }

        if (uses == 2)
            sources.Add("totals"u8, "partial struct Totals { public const int Uses = 2; }"u8);
    }

    static int Main() => Totals.Uses;
}
