using CDelta.Ir;

namespace CDelta.Core;

internal static class BuildOptionTypes
{
    public static bool Matches(Module module, TypeId type, string declared)
    {
        TypeNode node = module.Types[type.Index];
        if (node.Kind == TypeKind.Enum)
        {
            return module.Text(module.Enums[node.A].Name) == declared;
        }

        if (declared is "string" or "System.String")
        {
            return node.Kind == TypeKind.Slice && node.Flags.HasFlag(TypeFlags.Text);
        }

        return Primitive(declared) is { } kind && node.Kind == kind;
    }

    private static TypeKind? Primitive(string declared) => declared switch
    {
        "bool" or "System.Boolean" => TypeKind.Bool,
        "sbyte" or "System.SByte" => TypeKind.I8,
        "byte" or "System.Byte" => TypeKind.U8,
        "short" or "System.Int16" => TypeKind.I16,
        "ushort" or "System.UInt16" => TypeKind.U16,
        "int" or "System.Int32" => TypeKind.I32,
        "uint" or "System.UInt32" => TypeKind.U32,
        "long" or "System.Int64" => TypeKind.I64,
        "ulong" or "System.UInt64" => TypeKind.U64,
        "nint" or "System.IntPtr" => TypeKind.ISize,
        "nuint" or "System.UIntPtr" => TypeKind.USize,
        "System.Int128" => TypeKind.I128,
        "System.UInt128" => TypeKind.U128,
        "System.Half" => TypeKind.F16,
        "float" or "System.Single" => TypeKind.F32,
        "double" or "System.Double" => TypeKind.F64,
        _ => null,
    };
}
