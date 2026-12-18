partial struct Holder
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
                if (field.Type.Kind == TypeKind.Unknown)
                    sources.Add(field.Type.Name, "struct Made { public int Number; }"u8);
            }
        }
    }

    static int Main()
    {
        var holder = new Holder { Value = new Made { Number = 7 } };
        return holder.Value.Number;
    }
}
