namespace CDelta.Ir;

public static class IrTypes
{
    public const string MacroTypeArgumentsAttribute = "cdelta.TypeArgs";

    public const string InterruptAttribute = "cdelta.Interrupt";

    public const string InterruptKindArgument = "kind";

    public const string AllocationPanicAttribute = "cdelta.AllocationPanic";

    public const string InlineArrayAttribute = "cdelta.InlineArray";

    public const string FlagsAttribute = "cdelta.Flags";

    public const string FlexibleAttribute = "cdelta.CFlexible";

    public const string CompileErrorAtCallerAttribute = "cdelta.CompileErrorAtCaller";

    public const string StackTraceHiddenAttribute = "cdelta.StackTraceHidden";

    public const string TestPanicsAttribute = "cdelta.TestPanics";

    public const string TestPanicsArgument = "text";

    public const string ComptimeQuotaAttribute = "cdelta.ComptimeQuota";

    public const string ComptimeQuotaArgument = "branches";

    public static bool PanicsOnAllocation(Module module, FunctionDecl function) => IsMarked(module, function, AllocationPanicAttribute);

    public static bool ReportsCompileErrorsAtCaller(Module module, FunctionDecl function) => IsMarked(module, function, CompileErrorAtCallerAttribute);

    public static bool IsHiddenFromStackTraces(Module module, FunctionDecl function) => IsMarked(module, function, StackTraceHiddenAttribute);

    private static bool IsMarked(Module module, FunctionDecl function, string attribute)
    {
        for (int i = 0; i < function.Attributes.Count; i++)
        {
            if (module.Text(module.Attributes[function.Attributes.Start + i].Name) == attribute)
            {
                return true;
            }
        }

        return false;
    }

    public static bool IsInlineArray(Module module, StructDecl declaration)
    {
        for (int i = 0; i < declaration.Attributes.Count; i++)
        {
            if (module.Text(module.Attributes[declaration.Attributes.Start + i].Name) == InlineArrayAttribute)
            {
                return true;
            }
        }

        return false;
    }

    public static int? InterruptKindOf(Module module, FunctionDecl function) =>
        IntegerArgument(module, function, InterruptAttribute, InterruptKindArgument);

    public static int? ComptimeQuotaOf(Module module, FunctionDecl function) =>
        IntegerArgument(module, function, ComptimeQuotaAttribute, ComptimeQuotaArgument);

    public static string? TestPanicsOf(Module module, FunctionDecl function)
    {
        for (int i = 0; i < function.Attributes.Count; i++)
        {
            AttributeNode attribute = module.Attributes[function.Attributes.Start + i];
            if (module.Text(attribute.Name) == TestPanicsAttribute && attribute.Args.Count == 1)
            {
                return System.Text.Encoding.UTF8.GetString(module.Bytes[module.Constants[module.AttributeArgs[attribute.Args.Start].Value.Index].Bytes.Index]);
            }
        }

        return null;
    }

    private static int? IntegerArgument(Module module, FunctionDecl function, string name, string argumentName)
    {
        for (int i = 0; i < function.Attributes.Count; i++)
        {
            AttributeNode attribute = module.Attributes[function.Attributes.Start + i];
            if (module.Text(attribute.Name) != name)
            {
                continue;
            }

            for (int j = 0; j < attribute.Args.Count; j++)
            {
                AttributeArg argument = module.AttributeArgs[attribute.Args.Start + j];
                if (!argument.Name.IsNone && module.Text(argument.Name) == argumentName)
                {
                    return (int)module.Constants[argument.Value.Index].Value;
                }
            }
        }

        return null;
    }

    public static bool IsComptimeOnly(TypeKind kind) => kind is TypeKind.ComptimeType or TypeKind.ComptimeTypeInfo;

    public static IEnumerable<int> AddressedGlobals(Module module, ConstId constant)
    {
        ConstNode node = module.Constants[constant.Index];
        if (node.Kind == ConstKind.Address)
        {
            yield return (int)node.Value;
        }
        else if (node.Kind is ConstKind.Aggregate or ConstKind.Dyn)
        {
            foreach (int item in module.TypeLists[node.Items.Index])
            {
                foreach (int global in AddressedGlobals(module, new ConstId(item)))
                {
                    yield return global;
                }
            }
        }
    }

    public static bool ContainsComptimeOnly(Module module, TypeId type) => ContainsComptimeOnly(module, type, []);

    private static bool ContainsComptimeOnly(Module module, TypeId type, HashSet<int> seen)
    {
        if (!seen.Add(type.Index))
        {
            return false;
        }

        TypeNode node = module.Types[type.Index];
        if (IsComptimeOnly(node.Kind))
        {
            return true;
        }

        if (node.Kind is TypeKind.Slice or TypeKind.Array or TypeKind.Optional or TypeKind.Ptr)
        {
            return ContainsComptimeOnly(module, new TypeId(node.A), seen);
        }

        if (node.Kind != TypeKind.Struct)
        {
            return false;
        }

        StructDecl declaration = module.Structs[node.A];
        if (module.Text(declaration.Key) is IrTyper.SourceOutputKey or IrTyper.DiagnosticOutputKey)
        {
            return true;
        }

        for (int i = 0; i < declaration.Fields.Count; i++)
        {
            if (ContainsComptimeOnly(module, IrSubstitution.FieldType(module, node, i), seen))
            {
                return true;
            }
        }

        return false;
    }

    public static HashSet<int> AttributeStructs(Module module)
    {
        var structs = new HashSet<int>();
        foreach (AttributeNode attribute in module.Attributes)
        {
            if (!attribute.Type.IsNone)
            {
                structs.Add(module.Types[attribute.Type.Index].A);
            }
        }

        return structs;
    }

    public static TypeKind ScalarKind(Module module, TypeId type)
    {
        TypeNode node = module.Types[type.Index];
        return node.Kind == TypeKind.Enum ? ScalarKind(module, module.Enums[node.A].Underlying) : node.Kind;
    }

    public static bool IsInteger(TypeKind kind) => kind is >= TypeKind.I8 and <= TypeKind.USize
        or >= TypeKind.CChar and <= TypeKind.CULongLong;

    public static bool IsFloat(TypeKind kind) => kind is TypeKind.F16 or TypeKind.F32 or TypeKind.F64;

    public static bool IsSigned(TypeKind kind, Target? target) => kind switch
    {
        TypeKind.I8 or TypeKind.I16 or TypeKind.I32 or TypeKind.I64 or TypeKind.I128 or TypeKind.ISize => true,
        TypeKind.CSChar or TypeKind.CShort or TypeKind.CInt or TypeKind.CLong or TypeKind.CLongLong => true,
        TypeKind.CChar => target?.CharIsSigned ?? true,
        _ => false,
    };

    public static int BitWidth(TypeKind kind, Target target) => kind switch
    {
        TypeKind.I8 or TypeKind.U8 or TypeKind.CChar or TypeKind.CSChar or TypeKind.CUChar => 8,
        TypeKind.I16 or TypeKind.U16 or TypeKind.CShort or TypeKind.CUShort => 16,
        TypeKind.I32 or TypeKind.U32 or TypeKind.CInt or TypeKind.CUInt => 32,
        TypeKind.I64 or TypeKind.U64 or TypeKind.CLongLong or TypeKind.CULongLong => 64,
        TypeKind.I128 or TypeKind.U128 => 128,
        TypeKind.ISize or TypeKind.USize => target.PointerSize * 8,
        TypeKind.CLong or TypeKind.CULong => target.CLongSize * 8,
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    public static int[] StructTypeArgs(Module module, TypeNode node) =>
        node.B > 0 ? module.TypeLists[node.B - 1] : [];

    public static List<(TypeId Owner, InterfaceMethod Method)> FlatMethods(Module module, TypeId interfaceType)
    {
        var result = new List<(TypeId Owner, InterfaceMethod Method)>();
        var seen = new HashSet<int>();
        Visit(module, interfaceType, seen, result);
        return result;
    }

    public static List<TypeId> ExtendedInterfaces(Module module, TypeId interfaceType)
    {
        var result = new List<TypeId>();
        var seen = new HashSet<int> { interfaceType.Index };
        void Walk(TypeId type)
        {
            TypeNode node = module.Types[type.Index];
            InterfaceDecl declaration = module.Interfaces[node.A];
            Dictionary<int, TypeId> bindings = IrSubstitution.Bind(module, declaration.TypeParams, StructTypeArgs(module, node));
            for (int i = 0; i < declaration.Bases.Count; i++)
            {
                TypeId extended = IrSubstitution.Apply(module, module.InterfaceBases[declaration.Bases.Start + i], bindings);
                if (seen.Add(extended.Index))
                {
                    result.Add(extended);
                    Walk(extended);
                }
            }
        }

        Walk(interfaceType);
        return result;
    }

    private static void Visit(Module module, TypeId type, HashSet<int> seen, List<(TypeId Owner, InterfaceMethod Method)> result)
    {
        if (!seen.Add(type.Index))
        {
            return;
        }

        TypeNode node = module.Types[type.Index];
        InterfaceDecl declaration = module.Interfaces[node.A];
        Dictionary<int, TypeId> bindings = IrSubstitution.Bind(module, declaration.TypeParams, StructTypeArgs(module, node));
        for (int i = 0; i < declaration.Bases.Count; i++)
        {
            Visit(module, IrSubstitution.Apply(module, module.InterfaceBases[declaration.Bases.Start + i], bindings), seen, result);
        }

        for (int i = 0; i < declaration.Methods.Count; i++)
        {
            result.Add((type, module.InterfaceMethods[declaration.Methods.Start + i]));
        }
    }

    public static (List<TypeId> Parameters, TypeId Return, InterfaceMethod Method)? InterfaceMethodSignature(Module module, TypeId interfaceType, int method)
    {
        List<(TypeId Owner, InterfaceMethod Method)> flat = FlatMethods(module, interfaceType);
        if (method < 0 || method >= flat.Count)
        {
            return null;
        }

        (TypeId owner, InterfaceMethod item) = flat[method];
        TypeNode node = module.Types[owner.Index];
        InterfaceDecl declaration = module.Interfaces[node.A];
        SigNode sig = module.Sigs[item.Sig.Index];
        Dictionary<int, TypeId> bindings = IrSubstitution.Bind(module, declaration.TypeParams, StructTypeArgs(module, node));
        var parameters = new List<TypeId>();
        foreach (int encoded in module.TypeLists[sig.Params.Index])
        {
            parameters.Add(IrSubstitution.Apply(module, SigParam.Decode(encoded).Type, bindings));
        }

        return (parameters, IrSubstitution.Apply(module, sig.Return, bindings), item);
    }

    public static bool IsThinDyn(Module module, TypeNode node) =>
        node.Kind == TypeKind.Dyn && module.Interfaces[module.Types[node.A].A].Thin;

    public static int[] CallTypeArgs(Module module, Rvalue call) =>
        call.Aux > 0 ? module.TypeLists[call.Aux - 1] : [];

    public const string LibcWriteStdoutKey = "synthetic:libc.write_stdout";

    public static string Name(TypeKind kind) => kind switch
    {
        TypeKind.Void => "void",
        TypeKind.NoReturn => "noreturn",
        TypeKind.Bool => "bool",
        TypeKind.ComptimeType => "comptime.type",
        TypeKind.ComptimeTypeInfo => "comptime.typeinfo",
        TypeKind.I8 => "i8",
        TypeKind.I16 => "i16",
        TypeKind.I32 => "i32",
        TypeKind.I64 => "i64",
        TypeKind.I128 => "i128",
        TypeKind.U8 => "u8",
        TypeKind.U16 => "u16",
        TypeKind.U32 => "u32",
        TypeKind.U64 => "u64",
        TypeKind.U128 => "u128",
        TypeKind.ISize => "isize",
        TypeKind.USize => "usize",
        TypeKind.F16 => "f16",
        TypeKind.F32 => "f32",
        TypeKind.F64 => "f64",
        TypeKind.CChar => "c.char",
        TypeKind.CSChar => "c.schar",
        TypeKind.CUChar => "c.uchar",
        TypeKind.CShort => "c.short",
        TypeKind.CUShort => "c.ushort",
        TypeKind.CInt => "c.int",
        TypeKind.CUInt => "c.uint",
        TypeKind.CLong => "c.long",
        TypeKind.CULong => "c.ulong",
        TypeKind.CLongLong => "c.longlong",
        TypeKind.CULongLong => "c.ulonglong",
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };
}
