using CDelta.Ir;

namespace CDelta.Projection;

public enum ShimKind
{
    Function,
    Array,
    Address,
}

public sealed record ShimDeclaration(string Name, ShimKind Kind, TypeId Type = default);

public static class ShimAnalysis
{
    public const string NamePrefix = "cdelta_shim_";

    private const string UnsupportedAttribute = "cdelta.Unsupported";

    public static List<ShimDeclaration> Find(Module module, IReadOnlyList<(string Name, TypeId Type)> addresses, IReadOnlyList<string> only)
    {
        var found = new List<ShimDeclaration>();
        foreach (string key in module.FunctionsByKey.Keys)
        {
            FunctionDecl function = module.Functions[module.FunctionsByKey[key].Index];
            var attributes = new AnnotationSet(module, function.Attributes);
            if (Keeps(key, only) && attributes.Has(IrTypes.CStaticAttribute) && !function.Variadic && !attributes.Has(UnsupportedAttribute))
            {
                found.Add(new ShimDeclaration(key, ShimKind.Function));
            }
        }

        foreach (string key in module.GlobalsByKey.Keys)
        {
            GlobalDecl global = module.Globals[module.GlobalsByKey[key].Index];
            if (Keeps(key, only) && !global.Mutable && new AnnotationSet(module, global.Attributes).Has(IrTypes.CStaticAttribute) && module.Types[global.Type.Index].Kind == TypeKind.Array)
            {
                found.Add(new ShimDeclaration(key, ShimKind.Array, global.Type));
            }
        }

        foreach ((string name, TypeId type) in addresses)
        {
            if (Keeps(name, only))
            {
                found.Add(new ShimDeclaration(name, ShimKind.Address, type));
            }
        }

        found.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
        return found;
    }

    private static bool Keeps(string name, IReadOnlyList<string> only) => only.Count == 0 || only.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal));
}
