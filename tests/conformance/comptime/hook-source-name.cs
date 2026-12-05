static class Program
{
    [CompilationHook]
    static void Generate(Compilation compilation, SourceOutput sources, DiagnosticOutput diagnostics)
    {
        sources.Add("../outside"u8, ""u8);
    }

    static int Main() => 0;
}
