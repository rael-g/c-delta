static class Program
{
    [CompilationHook]
    static void First(Compilation compilation, SourceOutput sources, DiagnosticOutput diagnostics)
    {
        sources.Add("made"u8, "static class Made { public static int One() => 1; }"u8);
    }

    [CompilationHook]
    static void Second(Compilation compilation, SourceOutput sources, DiagnosticOutput diagnostics)
    {
        if (Made.One() == 1)
            sources.Add("other"u8, ""u8);
    }

    static int Main() => 0;
}
