using CDelta.Ir;
using CDelta.Projection;

namespace CDelta.Projection.Zig;

public enum ZigMacroKind
{
    Integer,
    Float,
    Text,
    Address,
}

public sealed record ZigMacro(string Name, ZigMacroKind Kind, string CType, Int128 Integer, double Float, string Text, TypeId Type);

public sealed record ZigImport(
    Module Module,
    IReadOnlyList<ZigMacro> Macros,
    IReadOnlyDictionary<string, string> Unsupported,
    IReadOnlyList<ShimDeclaration> Shim,
    IReadOnlyList<string> Only)
{
    public bool Keeps(string name) => Only.Count == 0 || Only.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal));
}
