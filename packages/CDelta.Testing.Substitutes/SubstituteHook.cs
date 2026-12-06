using Std;

namespace CDelta.Testing.Substitutes;

static class SubstituteHook
{
    [CompilationHook]
    static void Generate(Compilation compilation, SourceOutput sources, DiagnosticOutput diagnostics)
    {
        if (!Builtin.IsTest) return;
        foreach (var type in compilation.Types)
        {
            foreach (var attribute in type.Attributes)
            {
                if (!IsSubstitute(attribute)) continue;
                var target = attribute.Type.TypeArguments[0];
                if (!IsSupported(target))
                {
                    diagnostics.Report("SUB0001"u8, Severity.Error, type.Location, "a substitute is of an interface or of a struct with a function pointer field"u8);
                }
            }
        }
    }

    private static bool IsSubstitute(AttributeInfo attribute)
        => Mem.Eql(attribute.Type.Name, "SubstituteAttribute"u8);

    private static bool IsSupported(TypeInfo target)
    {
        if (target.Kind == TypeKind.Interface) return true;
        if (target.Kind != TypeKind.Struct) return false;
        foreach (var field in target.Fields)
        {
            if (field.Type.Kind == TypeKind.FunctionPointer) return true;
        }

        return false;
    }
}
