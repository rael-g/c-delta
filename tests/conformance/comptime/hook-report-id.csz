static class Program
{
    [CompilationHook]
    static void Check(Compilation compilation, DiagnosticOutput diagnostics)
    {
        diagnostics.Report("CD1000"u8, Severity.Warning, default, "taken"u8);
    }

    static int Main() => 0;
}
