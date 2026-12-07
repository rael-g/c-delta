using Std;

namespace CDelta.Testing.Substitutes;

static class SubstituteHook
{
    private const int HookQuota = 1000000000;
    private const int DefaultHistory = 32;
    private const int DefaultRules = 16;
    private const int DefaultCapacity = 16;

    [CompilationHook]
    [ComptimeQuota(HookQuota)]
    static void Generate(Compilation compilation, SourceOutput sources, DiagnosticOutput diagnostics)
    {
        if (!Builtin.IsTest) return;
        foreach (var type in compilation.Types)
        {
            foreach (var attribute in type.Attributes)
            {
                if (!attribute.Is(typeof(SubstituteAttribute<>))) continue;
                var target = attribute.Type.TypeArguments[0];
                if (!IsSupported(target))
                {
                    diagnostics.Report("SUB0001"u8, Severity.Error, type.Location, "a substitute is of an interface or of a struct with a function pointer field"u8);
                    continue;
                }

                int history = Argument(attribute, "History"u8, DefaultHistory);
                int rules = Argument(attribute, "Rules"u8, DefaultRules);
                if (target.Kind == TypeKind.Interface)
                {
                    InterfaceWriter.Write(type, target, history, rules, ref sources, diagnostics);
                }
                else
                {
                    TableWriter.Write(type, target, history, rules, Argument(attribute, "Capacity"u8, DefaultCapacity), ref sources, diagnostics);
                }
            }
        }
    }

    private static int Argument(AttributeInfo attribute, ReadOnlySpan<byte> name, int fallback)
    {
        foreach (var argument in attribute.NamedArguments)
        {
            if (Mem.Eql(argument.Name, name)) return argument.Value<int>();
        }

        return fallback;
    }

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
