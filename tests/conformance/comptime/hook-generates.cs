partial struct Pair
{
    public int Left;
}

static class Program
{
    [CompilationHook]
    static void Generate(Compilation compilation, SourceOutput sources, DiagnosticOutput diagnostics)
    {
        foreach (var type in compilation.Types)
        {
            if (type.Partial)
                sources.Add(type.Name, "partial struct Pair { public int Right; public const int Count = 2; }"u8);
        }
    }

    static int Main()
    {
        var pair = new Pair { Left = 1, Right = 2 };
        return pair.Left + pair.Right * 10 + Pair.Count * 100;
    }
}
