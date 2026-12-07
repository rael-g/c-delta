using Std;

namespace CDelta.Testing.Substitutes;

static class TypeNames
{
    private const int HalfSize = 2;
    private const int SingleSize = 4;
    private const int DoubleSize = 8;
    private const int ByteSize = 1;
    private const int ShortSize = 2;
    private const int IntSize = 4;

    public static bool Write(ref StringBuilder text, TypeInfo type)
    {
        switch (type.Kind)
        {
            case TypeKind.Void:
                text.Append("void");
                return true;
            case TypeKind.Bool:
                text.Append("bool");
                return true;
            case TypeKind.Int:
                text.Append(IntegerName(type));
                return true;
            case TypeKind.Float:
                text.Append(type.Size == HalfSize ? "global::System.Half" : type.Size == SingleSize ? "float" : "double");
                return true;
            case TypeKind.Pointer:
                if (!Write(ref text, type.Element())) return false;
                text.Append("*");
                return true;
            case TypeKind.Optional:
                if (!Write(ref text, type.Element())) return false;
                text.Append("?");
                return true;
            case TypeKind.Span:
                text.Append(Mem.Eql(type.Name, "Span"u8) ? "global::System.Span<" : "global::System.ReadOnlySpan<");
                if (!Write(ref text, type.Element())) return false;
                text.Append(">");
                return true;
            case TypeKind.FunctionPointer:
                return WriteFunctionPointer(ref text, type);
            case TypeKind.Struct:
            case TypeKind.Enum:
            case TypeKind.Interface:
            case TypeKind.Union:
                return WriteNamed(ref text, type);
            default:
                return false;
        }
    }

    private static string IntegerName(TypeInfo type)
    {
        if (type.Size == ByteSize) return type.Signed ? "sbyte" : "byte";
        if (type.Size == ShortSize) return type.Signed ? "short" : "ushort";
        if (type.Size == IntSize) return type.Signed ? "int" : "uint";
        return type.Signed ? "long" : "ulong";
    }

    private static bool WriteNamed(ref StringBuilder text, TypeInfo type)
    {
        text.Append("global::");
        if (type.DeclaringType is { } declaring)
        {
            if (!WriteQualifier(ref text, declaring)) return false;
        }
        else if (type.Namespace.Length > 0)
        {
            text.Append($"{Text.FromUtf8(type.Namespace).Value}.");
        }

        text.Append(Text.FromUtf8(type.Name).Value);
        if (type.TypeArguments.Length > 0)
        {
            text.Append("<");
            for (int i = 0; i < type.TypeArguments.Length; i++)
            {
                if (i > 0) text.Append(", ");
                if (!Write(ref text, type.TypeArguments[i])) return false;
            }

            text.Append(">");
        }

        return true;
    }

    private static bool WriteQualifier(ref StringBuilder text, TypeInfo type)
    {
        if (type.DeclaringType is { } declaring)
        {
            if (!WriteQualifier(ref text, declaring)) return false;
        }
        else if (type.Namespace.Length > 0)
        {
            text.Append($"{Text.FromUtf8(type.Namespace).Value}.");
        }

        text.Append($"{Text.FromUtf8(type.Name).Value}.");
        return true;
    }

    private static bool WriteFunctionPointer(ref StringBuilder text, TypeInfo type)
    {
        var signature = type.Invoke();
        text.Append("delegate*<");
        foreach (var parameter in signature.Parameters)
        {
            if (parameter.Passing == Passing.Ref) text.Append("ref ");
            else if (parameter.Passing == Passing.In) text.Append("in ");
            else if (parameter.Passing == Passing.Out) text.Append("out ");
            if (!Write(ref text, parameter.Type)) return false;
            text.Append(", ");
        }

        if (!Write(ref text, signature.ReturnType)) return false;
        text.Append(">");
        return true;
    }
}
