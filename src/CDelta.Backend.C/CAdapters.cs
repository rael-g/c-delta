using System.Text;
using CDelta.Ir;

namespace CDelta.Backend.C;

internal static class CAdapters
{
    private const string Prefix = "cd_adapt_";

    public static string? Reach(Module module, CNames names, CEmitState state, FunctionId function, TypeId target)
    {
        FunctionDecl declaration = module.Functions[function.Index];
        SigNode signature = module.Sigs[module.Types[target.Index].A];
        int[] encoded = module.TypeLists[signature.Params.Index];
        if (declaration.Variadic || signature.Variadic || declaration.Linkage == LinkageKind.CMacro || names.TakesContext(function) || encoded.Length != declaration.Params.Count)
        {
            return null;
        }

        var targetTypes = new TypeId[encoded.Length];
        var ownTypes = new TypeId[encoded.Length];
        string[] targetSpelling = new string[encoded.Length];
        string[] ownSpelling = new string[encoded.Length];
        bool differs = false;
        for (int i = 0; i < encoded.Length; i++)
        {
            targetTypes[i] = SigParam.Decode(encoded[i]).Type;
            ownTypes[i] = module.Params[declaration.Params.Start + i].Type;
            targetSpelling[i] = CTypes.Spell(module, names, targetTypes[i]);
            ownSpelling[i] = CTypes.Spell(module, names, ownTypes[i]);
            if (targetSpelling[i] != ownSpelling[i])
            {
                if (!Converts(module, targetTypes[i], ownTypes[i]))
                {
                    return null;
                }

                differs = true;
            }
        }

        string targetReturn = CTypes.Spell(module, names, signature.Return);
        string ownReturn = CTypes.Spell(module, names, declaration.Return);
        if (targetReturn != ownReturn)
        {
            if (!Converts(module, declaration.Return, signature.Return))
            {
                return null;
            }

            differs = true;
        }

        if (!differs)
        {
            return null;
        }

        string spelled = targetReturn + "(" + string.Join(",", targetSpelling) + ")";
        string name = Prefix + names.Function(function) + "_" + CHash.Hash8(spelled);
        if (!state.Adapters.ContainsKey(name))
        {
            state.Adapters.Add(name, Definition(name, names.Function(function), targetReturn, ownReturn, targetSpelling, ownSpelling, module.Types[signature.Return.Index].Kind == TypeKind.Void));
        }

        return name;
    }

    private static string Definition(string name, string callee, string targetReturn, string ownReturn, string[] targetSpelling, string[] ownSpelling, bool returnsVoid)
    {
        var parameters = new StringBuilder();
        var arguments = new StringBuilder();
        for (int i = 0; i < targetSpelling.Length; i++)
        {
            string separator = i > 0 ? ", " : string.Empty;
            parameters.Append(separator).Append(targetSpelling[i]).Append(" a").Append(i);
            arguments.Append(separator).Append(targetSpelling[i] == ownSpelling[i] ? string.Empty : "(" + ownSpelling[i] + ")").Append('a').Append(i);
        }

        string call = callee + "(" + arguments + ")";
        string body = returnsVoid ? call + ";" : "return " + (targetReturn == ownReturn ? string.Empty : "(" + targetReturn + ")") + call + ";";
        return "static " + targetReturn + " " + name + "(" + (targetSpelling.Length == 0 ? "void" : parameters.ToString()) + ")\n{\n    " + body + "\n}\n";
    }

    private static bool Converts(Module module, TypeId from, TypeId to)
    {
        TypeKind source = module.Types[from.Index].Kind;
        TypeKind target = module.Types[to.Index].Kind;
        return (source == TypeKind.Ptr && target == TypeKind.Ptr)
            || (Scalar(source) && Scalar(target) && IrTypes.IsFloat(source) == IrTypes.IsFloat(target));
    }

    private static bool Scalar(TypeKind kind) => IrTypes.IsInteger(kind) || IrTypes.IsFloat(kind) || kind is TypeKind.Bool or TypeKind.Enum;
}
