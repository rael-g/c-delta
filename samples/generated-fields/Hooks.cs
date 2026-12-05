using Std;

static class Hooks
{
    [CompilationHook]
    static void Generate(Compilation compilation, SourceOutput sources, DiagnosticOutput diagnostics)
    {
        foreach (var type in compilation.Types)
        {
            if (!IsFromInput(type)) continue;

            var source = new StringBuilder(Builtin.ComptimeAllocator);
            source.Append($"partial struct {Text.FromUtf8(type.Name).Value}\n{{\n");
            int count = 0;
            foreach (var input in compilation.Inputs)
            {
                foreach (var field in Text.FromUtf8(input.Contents).Value.Split("\n", StringSplitOptions.RemoveEmptyEntries))
                {
                    source.Append($"    public int {field};\n");
                    count++;
                }
            }

            source.Append($"    public const int FieldCount = {count};\n}}\n");
            sources.Add(type.Name, source.AsString());
            source.Dispose();
        }
    }

    [CompilationHook]
    static void Check(Compilation compilation, DiagnosticOutput diagnostics)
    {
        foreach (var type in compilation.Types)
        {
            if (!IsFromInput(type)) continue;

            foreach (var field in type.Fields)
            {
                if (Mem.Eql(field.Name, "Depth"u8))
                {
                    diagnostics.Report("GF0001"u8, Severity.Warning, field.Location, "a depth needs a unit"u8);
                }
            }
        }
    }

    private static bool IsFromInput(TypeInfo type)
    {
        foreach (var attribute in type.Attributes)
        {
            if (Mem.Eql(attribute.Type.Name, "FromInputAttribute"u8)) return true;
        }

        return false;
    }
}
