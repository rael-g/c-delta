using System.Globalization;
using CDelta.Backend.C;
using CDelta.Diagnostics;
using CDelta.Ir;

namespace CDelta.Driver;

internal static class ImportImplementations
{
    public static Dictionary<string, ImplementedDeclaration> Check(
        Module module,
        IReadOnlyDictionary<string, Module> imported,
        IReadOnlyDictionary<(string Package, string Name), string> projected,
        DiagnosticBag diagnostics)
    {
        var implemented = new Dictionary<string, ImplementedDeclaration>(StringComparer.Ordinal);
        foreach (FunctionDecl function in module.Functions.Where(function => function.Linkage == LinkageKind.Export && !function.ExportName.IsNone))
        {
            int package = module.PackageOf(module.Text(function.Key));
            string name = module.Text(function.ExportName);
            string owner = package == 0 ? module.Name : module.Packages[package];
            if (!imported.TryGetValue(owner, out Module? declaring)
                || !declaring.FunctionsByKey.TryGetValue(name, out FunctionId id)
                || declaring.Functions[id.Index].Origin.Kind != OriginKind.CHeader)
            {
                continue;
            }

            FunctionDecl declared = declaring.Functions[id.Index];
            if (Signature(module, function, true) == Signature(declaring, declared, true))
            {
                implemented[name] = CBackend.Declaration(declaring, id);
                continue;
            }

            string path = function.Span.IsNone ? Location.Tool : module.Sources[function.Span.File.Index].FullPath;
            string difference = name + " is declared " + Signature(declaring, declared, false) + ", exported " + Signature(module, function, false)
                + (projected.TryGetValue((owner, name), out string? note) ? "; " + note : string.Empty);
            diagnostics.Add(DiagnosticCode.CD6023, new Location(path, function.Span.Line, function.Span.Column), new Note(null, difference));
        }

        return implemented;
    }

    private static string Signature(Module module, FunctionDecl function, bool binding) =>
        Signature(
            module,
            Enumerable.Range(function.Params.Start, function.Params.Count).Select(i => module.Params[i].Type),
            function.Return,
            function.Variadic,
            function.Conv,
            binding);

    private static string Signature(Module module, IEnumerable<TypeId> parameters, TypeId result, bool variadic, CallConv convention, bool binding)
    {
        List<string> written = [.. parameters.Select(type => Shape(module, type, binding))];
        if (variadic)
        {
            written.Add("...");
        }

        string named = convention is CallConv.Default or CallConv.Cdecl ? string.Empty : convention.ToString() + " ";
        return named + "(" + string.Join(", ", written) + ") -> " + Shape(module, result, binding);
    }

    private static string Shape(Module module, TypeId type, bool binding)
    {
        TypeNode node = module.Types[type.Index];
        switch (node.Kind)
        {
            case TypeKind.Ptr:
                string qualifiers = binding ? string.Empty
                    : (node.Flags.HasFlag(TypeFlags.Const) ? "const " : string.Empty) + (node.Flags.HasFlag(TypeFlags.Volatile) ? "volatile " : string.Empty);
                return "*" + qualifiers + Shape(module, new TypeId(node.A), binding);
            case TypeKind.Fn:
                SigNode sig = module.Sigs[node.A];
                return "fn" + Signature(module, module.TypeLists[sig.Params.Index].Select(item => SigParam.Decode(item).Type), sig.Return, sig.Variadic, sig.Conv, binding);
            case TypeKind.Array:
                return Shape(module, new TypeId(node.A), binding) + "[" + node.B.ToString(CultureInfo.InvariantCulture) + "]";
            case TypeKind.Struct:
                StructDecl structure = module.Structs[node.A];
                return Named(module, structure.Origin, structure.Name);
            case TypeKind.Enum:
                EnumDecl enumeration = module.Enums[node.A];
                return Named(module, enumeration.Origin, enumeration.Name);
            case TypeKind.Opaque:
                OpaqueDecl opaque = module.Opaques[node.A];
                return Named(module, opaque.Origin, opaque.Name);
            default:
                return node.Kind < TypeKind.Ptr ? IrTypes.Name(binding ? Bound(node.Kind) : node.Kind) : IrPrinter.TypeText(module, type);
        }
    }

    private static string Named(Module module, Origin origin, StringId name) =>
        module.Text(origin.Kind == OriginKind.CHeader && module.Text(origin.CName).Length > 0 ? origin.CName : name);

    private static TypeKind Bound(TypeKind kind) => kind switch
    {
        TypeKind.CSChar => TypeKind.I8,
        TypeKind.CChar or TypeKind.CUChar => TypeKind.U8,
        TypeKind.CShort => TypeKind.I16,
        TypeKind.CUShort => TypeKind.U16,
        TypeKind.CInt => TypeKind.I32,
        TypeKind.CUInt => TypeKind.U32,
        TypeKind.CLongLong => TypeKind.I64,
        TypeKind.CULongLong => TypeKind.U64,
        _ => kind,
    };
}
