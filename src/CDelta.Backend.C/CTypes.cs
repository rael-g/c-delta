using CDelta.Ir;

namespace CDelta.Backend.C;

internal static class CTypes
{
    public static string Spell(Module module, CNames names, TypeId type)
    {
        TypeNode node = module.Types[type.Index];
        switch (node.Kind)
        {
            case TypeKind.Ptr:
                string element = Spell(module, names, new TypeId(node.A));
                string qualifiers = (node.Flags.HasFlag(TypeFlags.Const) ? "const " : string.Empty)
                    + (node.Flags.HasFlag(TypeFlags.Volatile) ? "volatile " : string.Empty);
                return module.Types[node.A].Kind == TypeKind.Ptr && qualifiers.Length > 0
                    ? element + " " + qualifiers.TrimEnd() + "*"
                    : qualifiers + element + "*";
            case TypeKind.Slice:
                return SliceName(module, names, node);
            case TypeKind.Array:
                return ArrayName(module, names, node);
            case TypeKind.Optional:
                return OptionalName(module, names, node);
            case TypeKind.Result:
                return module.Types[node.A].Kind == TypeKind.Void ? "uint16_t" : ResultName(module, names, node);
            case TypeKind.ErrorSet:
            case TypeKind.AnyError:
                return "uint16_t";
            case TypeKind.Dyn:
                return IrTypes.IsThinDyn(module, node) ? "void*" : "cd_dyn";
            case TypeKind.Closure:
                return "cd_closure";
            case TypeKind.Fn:
                return "cd_T_fn_" + type.Index;
            case TypeKind.Union:
                return names.Union(new UnionId(node.A));
            case TypeKind.Struct:
                return names.Struct(new StructId(node.A));
            case TypeKind.Enum:
                return names.Enum(new EnumId(node.A));
            case TypeKind.Opaque:
                OpaqueDecl opaque = module.Opaques[node.A];
                return module.Text(opaque.Origin.CName);
            default:
                return Primitive(node.Kind);
        }
    }

    public static string FunctionPointerDefinition(Module module, CNames names, TypeId type)
    {
        SigNode sig = module.Sigs[module.Types[type.Index].A];
        string parameters = string.Join(", ", module.TypeLists[sig.Params.Index].Select(item => Spell(module, names, SigParam.Decode(item).Type)));
        return "typedef " + Spell(module, names, sig.Return) + " (*" + Spell(module, names, type) + ")(" + (parameters.Length == 0 ? "void" : parameters) + ");\n";
    }

    public static string ArrayName(Module module, CNames names, TypeNode node) =>
        "cd_T_array_" + node.B + "_" + CNames.MangleSpelling(Spell(module, names, new TypeId(node.A)));

    public static string ArrayDefinition(Module module, CNames names, TypeNode node, bool declared) =>
        Aggregate(Spell(module, names, new TypeId(node.A)) + " e[" + node.B + "];", ArrayName(module, names, node), declared);

    public static bool IsNamedAggregate(Module module, TypeId type)
    {
        TypeNode node = module.Types[type.Index];
        return node.Kind is TypeKind.Array or TypeKind.Optional
            || node.Kind == TypeKind.Result && module.Types[node.A].Kind != TypeKind.Void;
    }

    public static void DeclareSignatureAggregates(Module module, CNames names, TypeId type, HashSet<string> declared, System.Text.StringBuilder text)
    {
        TypeNode node = module.Types[type.Index];
        if (node.Kind == TypeKind.Ptr)
        {
            DeclareSignatureAggregates(module, names, new TypeId(node.A), declared, text);
        }
        else if (node.Kind == TypeKind.Fn)
        {
            SigNode sig = module.Sigs[node.A];
            DeclareSignatureAggregates(module, names, sig.Return, declared, text);
            foreach (int item in module.TypeLists[sig.Params.Index])
            {
                DeclareSignatureAggregates(module, names, SigParam.Decode(item).Type, declared, text);
            }
        }
        else if (IsNamedAggregate(module, type))
        {
            string name = Spell(module, names, type);
            if (declared.Add(name))
            {
                text.Append(ForwardDeclaration(name));
            }
        }
    }

    public static string ForwardDeclaration(string name) => "typedef struct " + name + " " + name + ";\n";

    private static string Aggregate(string members, string name, bool declared) => declared
        ? "struct " + name + " { " + members + " };\n"
        : "typedef struct { " + members + " } " + name + ";\n";

    public static string UnionDefinition(Module module, CNames names, TypeNode node)
    {
        UnionDecl declaration = module.Unions[node.A];
        var members = new System.Text.StringBuilder();
        for (int i = 0; i < declaration.Members.Count; i++)
        {
            members.Append(Spell(module, names, module.UnionMembers[declaration.Members.Start + i])).Append(" m").Append(i).Append("; ");
        }

        return "struct " + names.Union(new UnionId(node.A)) + " { " + Primitive(module.Types[declaration.Tag.Index].Kind) + " tag; union { " + members + "} payload; };\n";
    }

    public static string UnionForwardDeclaration(CNames names, TypeNode node)
    {
        string name = names.Union(new UnionId(node.A));
        return "typedef struct " + name + " " + name + ";\n";
    }

    public static string OptionalName(Module module, CNames names, TypeNode node) =>
        "cd_T_optional_" + CNames.MangleSpelling(Spell(module, names, new TypeId(node.A)));

    public static string OptionalDefinition(Module module, CNames names, TypeNode node, bool declared) =>
        Aggregate(Spell(module, names, new TypeId(node.A)) + " value; bool has;", OptionalName(module, names, node), declared);

    public static string ResultName(Module module, CNames names, TypeNode node) =>
        "cd_T_result_" + CNames.MangleSpelling(Spell(module, names, new TypeId(node.A)));

    public static string ResultDefinition(Module module, CNames names, TypeNode node, bool declared) =>
        Aggregate(Spell(module, names, new TypeId(node.A)) + " value; uint16_t err;", ResultName(module, names, node), declared);

    public static string SliceName(Module module, CNames names, TypeNode node)
    {
        string element = Spell(module, names, new TypeId(node.A));
        string mangled = CNames.MangleSpelling(element);
        return "cd_T_slice_" + (node.Flags.HasFlag(TypeFlags.Const) ? "const_" : string.Empty) + mangled;
    }

    public static string SliceDefinition(Module module, CNames names, TypeNode node)
    {
        string element = Spell(module, names, new TypeId(node.A));
        string pointer = (node.Flags.HasFlag(TypeFlags.Const) ? "const " : string.Empty) + element + "*";
        return "typedef struct { " + pointer + " ptr; int32_t len; } " + SliceName(module, names, node) + ";\n";
    }

    public static string Primitive(TypeKind kind) => kind switch
    {
        TypeKind.Void or TypeKind.NoReturn => "void",
        TypeKind.Bool => "bool",
        TypeKind.I8 => "int8_t",
        TypeKind.I16 => "int16_t",
        TypeKind.I32 => "int32_t",
        TypeKind.I64 => "int64_t",
        TypeKind.I128 => "cd_i128",
        TypeKind.U8 => "uint8_t",
        TypeKind.U16 => "uint16_t",
        TypeKind.U32 => "uint32_t",
        TypeKind.U64 => "uint64_t",
        TypeKind.U128 => "cd_u128",
        TypeKind.ISize => "intptr_t",
        TypeKind.USize => "uintptr_t",
        TypeKind.F16 => "cd_f16",
        TypeKind.F32 => "float",
        TypeKind.F64 => "double",
        TypeKind.CChar => "char",
        TypeKind.CSChar => "signed char",
        TypeKind.CUChar => "unsigned char",
        TypeKind.CShort => "short",
        TypeKind.CUShort => "unsigned short",
        TypeKind.CInt => "int",
        TypeKind.CUInt => "unsigned int",
        TypeKind.CLong => "long",
        TypeKind.CULong => "unsigned long",
        TypeKind.CLongLong => "long long",
        TypeKind.CULongLong => "unsigned long long",
        _ => throw new NotSupportedException("the type " + kind + " has no C spelling at this stage"),
    };

    public static string Unsigned(TypeKind kind) => kind switch
    {
        TypeKind.I8 or TypeKind.U8 => "uint8_t",
        TypeKind.I16 or TypeKind.U16 => "uint16_t",
        TypeKind.I32 or TypeKind.U32 => "uint32_t",
        TypeKind.I64 or TypeKind.U64 => "uint64_t",
        TypeKind.I128 or TypeKind.U128 => "cd_u128",
        TypeKind.ISize or TypeKind.USize => "uintptr_t",
        TypeKind.CChar or TypeKind.CSChar or TypeKind.CUChar => "unsigned char",
        TypeKind.CShort or TypeKind.CUShort => "unsigned short",
        TypeKind.CInt or TypeKind.CUInt => "unsigned int",
        TypeKind.CLong or TypeKind.CULong => "unsigned long",
        TypeKind.CLongLong or TypeKind.CULongLong => "unsigned long long",
        _ => throw new NotSupportedException("the type " + kind + " has no unsigned counterpart"),
    };
}
