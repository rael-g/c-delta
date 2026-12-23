using System.Globalization;
using System.Text;
using CDelta.Ir;

namespace CDelta.Projection.CSharp;

public static class TargetSpellings
{
    public static Dictionary<string, string> Of(Module module, IReadOnlyList<ProjectionConstant> constants)
    {
        var spellings = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach ((string key, FunctionId id) in module.FunctionsByKey)
        {
            FunctionDecl function = module.Functions[id.Index];
            var text = new StringBuilder(Spell(module, function.Return));
            for (int i = 0; i < function.Params.Count; i++)
            {
                text.Append(',').Append(Spell(module, module.Params[function.Params.Start + i].Type));
            }

            spellings[key] = text.ToString();
        }

        foreach ((string key, StructId id) in module.StructsByKey)
        {
            StructDecl declaration = module.Structs[id.Index];
            var text = new StringBuilder(declaration.Layout.ToString());
            for (int i = 0; i < declaration.Fields.Count; i++)
            {
                FieldDecl field = module.Fields[declaration.Fields.Start + i];
                text.Append(',').Append(module.Text(field.Name)).Append(':').Append(Spell(module, field.Type)).Append(':').Append(field.BitWidth.ToString(CultureInfo.InvariantCulture));
            }

            spellings[key] = text.ToString();
        }

        foreach ((string key, EnumId id) in module.EnumsByKey)
        {
            EnumDecl declaration = module.Enums[id.Index];
            var text = new StringBuilder(Spell(module, declaration.Underlying));
            for (int i = 0; i < declaration.Members.Count; i++)
            {
                EnumMember member = module.EnumMembers[declaration.Members.Start + i];
                text.Append(',').Append(module.Text(member.Name)).Append('=').Append(member.Value.ToString(CultureInfo.InvariantCulture));
            }

            spellings[key] = text.ToString();
        }

        foreach (ProjectionConstant constant in constants)
        {
            spellings[constant.Name] = constant.CType + "=" + constant.Value.ToString(CultureInfo.InvariantCulture);
        }

        return spellings;
    }

    private static string Spell(Module module, TypeId type)
    {
        TypeNode node = module.Types[type.Index];
        switch (node.Kind)
        {
            case TypeKind.Ptr:
                return Spell(module, new TypeId(node.A)) + "*";
            case TypeKind.Array:
                return Spell(module, new TypeId(node.A)) + "[" + node.B.ToString(CultureInfo.InvariantCulture) + "]";
            case TypeKind.Fn:
                SigNode sig = module.Sigs[node.A];
                return "fn(" + string.Join(",", module.TypeLists[sig.Params.Index].Select(item => Spell(module, SigParam.Decode(item).Type))) + ")" + Spell(module, sig.Return);
            case TypeKind.Struct:
                return module.Text(module.Structs[node.A].Key);
            case TypeKind.Enum:
                return module.Text(module.Enums[node.A].Key);
            case TypeKind.Opaque:
                return module.Text(module.Opaques[node.A].Key);
            case TypeKind.CInt or TypeKind.I32:
                return "int";
            case TypeKind.CUInt or TypeKind.U32:
                return "uint";
            case TypeKind.CLongLong or TypeKind.I64:
                return "long";
            case TypeKind.CULongLong or TypeKind.U64:
                return "ulong";
            case TypeKind.CChar or TypeKind.U8 or TypeKind.CUChar:
                return "byte";
            case TypeKind.CSChar or TypeKind.I8:
                return "sbyte";
            case TypeKind.CShort or TypeKind.I16:
                return "short";
            case TypeKind.CUShort or TypeKind.U16:
                return "ushort";
            default:
                return node.Kind.ToString();
        }
    }
}
