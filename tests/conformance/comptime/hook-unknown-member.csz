struct Holder
{
    public Made Value;
}

static class Program
{
    [CompilationHook]
    static void Generate(Compilation compilation, SourceOutput sources, DiagnosticOutput diagnostics)
    {
        foreach (var type in compilation.Types)
        {
            foreach (var field in type.Fields)
            {
                if (field.Type.Size > 0)
                    sources.Add("made"u8, "struct Made { }"u8);
            }
        }
    }

    static int Main() => 0;
}
