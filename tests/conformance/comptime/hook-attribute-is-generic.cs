using System;

class OnAttribute<T> : Attribute
{
}

class OtherAttribute : Attribute
{
}

[On<int>]
struct Marked
{
    public int Value;
}

[Other]
struct Unmarked
{
    public int Value;
}

static class Program
{
    [CompilationHook]
    static void Check(Compilation compilation, SourceOutput sources, DiagnosticOutput diagnostics)
    {
        foreach (var type in compilation.Types)
        {
            foreach (var attribute in type.Attributes)
            {
                if (attribute.Is(typeof(OnAttribute<>)) && type.Name.Length != 6)
                    diagnostics.Report("X0001"u8, Severity.Error, type.Location, "wrong type"u8);
                if (!attribute.Is(typeof(OnAttribute<>)) && type.Name.Length == 6)
                    diagnostics.Report("X0002"u8, Severity.Error, type.Location, "missed"u8);
            }
        }
    }

    static int Main() => 42;
}
