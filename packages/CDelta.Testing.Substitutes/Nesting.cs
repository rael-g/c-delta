using Std;

namespace CDelta.Testing.Substitutes;

static class Nesting
{
    public static void Open(ref StringBuilder text, TypeInfo type)
    {
        if (type.DeclaringType is not { } declaring) return;
        Open(ref text, declaring);
        text.Append(IsStruct(declaring) ? "partial struct " : "static partial class ");
        text.Append($"{Text.FromUtf8(declaring.Name).Value}\n{{\n");
    }

    public static void Close(ref StringBuilder text, TypeInfo type)
    {
        if (type.DeclaringType is not { } declaring) return;
        text.Append("}\n");
        Close(ref text, declaring);
    }

    public static string FileName(TypeInfo type)
    {
        var name = new StringBuilder(Builtin.ComptimeAllocator);
        AppendQualified(ref name, type);
        return name.AsString();
    }

    private static void AppendQualified(ref StringBuilder name, TypeInfo type)
    {
        if (type.DeclaringType is { } declaring)
        {
            AppendQualified(ref name, declaring);
            name.Append(".");
        }
        else if (type.Namespace.Length > 0)
        {
            name.Append($"{Text.FromUtf8(type.Namespace).Value}.");
        }

        name.Append(Text.FromUtf8(type.Name).Value);
    }

    private static bool IsStruct(TypeInfo type)
    {
        if (type.Fields.Length > 0) return true;
        foreach (var method in type.Methods)
        {
            if (!method.IsStatic) return true;
        }

        return false;
    }
}
