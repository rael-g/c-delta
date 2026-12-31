namespace CDelta.Ir;

public static class IrTyper
{
    public const string ErrorNameIntrinsic = "error.name";
    public const string ErrorReportIntrinsic = "error.report";
    public const string TracePrintIntrinsic = "trace.print";
    public const string StackBuildIdIntrinsic = "stack.buildid";
    public const string StackCaptureIntrinsic = "stack.capture";
    public const string DynIsNullIntrinsic = "dyn.isnull";
    public const string PtrAlignedIntrinsic = "ptr.aligned";
    public const string SpansOverlapIntrinsic = "spans.overlap";
    public const string TextEqlIntrinsic = "text.eql";
    public const string ValueEqlIntrinsic = "value.eql";
    public const string ValueHashIntrinsic = "value.hash";
    public const string Utf8NextIntrinsic = "utf8.next";
    public const string AtomicLoadIntrinsic = "atomic.load";
    public const string AtomicStoreIntrinsic = "atomic.store";
    public const string AtomicExchangeIntrinsic = "atomic.exchange";
    public const string AtomicCompareExchangeIntrinsic = "atomic.cas";
    public const string AtomicAddIntrinsic = "atomic.add";
    public const string AtomicSubtractIntrinsic = "atomic.sub";
    public const string AtomicAndIntrinsic = "atomic.and";
    public const string AtomicOrIntrinsic = "atomic.or";
    public const string AtomicFenceIntrinsic = "atomic.fence";
    public const string EmbedIntrinsic = "embed";
    public const string CompileErrorIntrinsic = "compile.error";
    public const string BuiltinPrefix = "builtin.";
    public const string BuiltinOsIntrinsic = BuiltinPrefix + "os";
    public const string BuiltinArchIntrinsic = BuiltinPrefix + "arch";
    public const string BuiltinAbiIntrinsic = BuiltinPrefix + "abi";
    public const string BuiltinModeIntrinsic = BuiltinPrefix + "mode";
    public const string BuiltinEndianIntrinsic = BuiltinPrefix + "endian";
    public const string BuiltinPointerSizeIntrinsic = BuiltinPrefix + "pointersize";
    public const string BuiltinLinkLibCIntrinsic = BuiltinPrefix + "linklibc";
    public const string BuiltinIsTestIntrinsic = BuiltinPrefix + "istest";
    public const string BuiltinSafetyChecksIntrinsic = BuiltinPrefix + "safetychecks";
    public const string BuiltinOptionIntrinsic = BuiltinPrefix + "option";
    public const string TypeInfoPrefix = "typeinfo.";
    public const string ImplementedMaskPrefix = "table.implemented:";
    public const string TypeInfoKindIntrinsic = TypeInfoPrefix + "kind";
    public const string TypeInfoNameIntrinsic = TypeInfoPrefix + "name";
    public const string TypeInfoNamespaceIntrinsic = TypeInfoPrefix + "namespace";
    public const string TypeInfoPartialIntrinsic = TypeInfoPrefix + "partial";
    public const string TypeInfoLocationIntrinsic = TypeInfoPrefix + "location";
    public const string CompilationReferencesIntrinsic = "compilation.references";
    public const string HookAddIntrinsic = "hook.add";
    public const string HookReportIntrinsic = "hook.report";
    public const string InputAtIntrinsic = "input.at";
    public const string SourceLocationKey = CorelibKeys + "CDelta.SourceLocation";
    public const string ReferenceInfoKey = CorelibKeys + "CDelta.ReferenceInfo";
    public const string InputInfoKey = CorelibKeys + "CDelta.InputInfo";
    public const string CompilationKey = CorelibKeys + "CDelta.Compilation";
    public const string SourceOutputKey = CorelibKeys + "CDelta.SourceOutput";
    public const string DiagnosticOutputKey = CorelibKeys + "CDelta.DiagnosticOutput";
    public const string SeverityKey = CorelibKeys + "CDelta.Severity";
    public const string TypeInfoSizeIntrinsic = TypeInfoPrefix + "size";
    public const string TypeInfoAlignmentIntrinsic = TypeInfoPrefix + "alignment";
    public const string TypeInfoSignedIntrinsic = TypeInfoPrefix + "signed";
    public const string TypeInfoElementIntrinsic = TypeInfoPrefix + "element";
    public const string TypeInfoFieldsIntrinsic = TypeInfoPrefix + "fields";
    public const string TypeInfoMembersIntrinsic = TypeInfoPrefix + "members";
    public const string TypeInfoPropertiesIntrinsic = TypeInfoPrefix + "properties";
    public const string TypeInfoAttributesIntrinsic = TypeInfoPrefix + "attributes";
    public const string TypeInfoMethodsIntrinsic = TypeInfoPrefix + "methods";
    public const string TypeInfoGenericMethodsIntrinsic = TypeInfoPrefix + "genericmethods";
    public const string TypeInfoConstructorsIntrinsic = TypeInfoPrefix + "constructors";
    public const string TypeInfoInterfacesIntrinsic = TypeInfoPrefix + "interfaces";
    public const string TypeInfoInvokeIntrinsic = TypeInfoPrefix + "invoke";
    public const string TypeInfoFlagsIntrinsic = TypeInfoPrefix + "flags";
    public const string TypeInfoLengthIntrinsic = TypeInfoPrefix + "length";
    public const string TypeInfoDeclaringIntrinsic = TypeInfoPrefix + "declaring";
    public const string TypeInfoImplementsIntrinsic = TypeInfoPrefix + "implements";
    public const string TypeInfoImplementationIntrinsic = TypeInfoPrefix + "implementation";
    public const string AttributeIsIntrinsic = "attribute.is";
    public const string MethodInfoPrefix = "methodinfo.";
    public const string MethodInfoAsIntrinsic = MethodInfoPrefix + "as";
    public const string TypeInfoTypeArgumentsIntrinsic = TypeInfoPrefix + "typeargs";
    private const string CorelibKeys = Module.CorelibPackage + Module.PackageSeparator;
    public const string FieldInfoKey = CorelibKeys + "CDelta.FieldInfo";
    public const string EnumMemberInfoKey = CorelibKeys + "CDelta.EnumMemberInfo";
    public const string AttributeInfoKey = CorelibKeys + "CDelta.AttributeInfo";
    public const string MethodInfoKey = CorelibKeys + "CDelta.MethodInfo";
    public const string PropertyInfoKey = CorelibKeys + "CDelta.PropertyInfo";
    public const string AllocatorKey = CorelibKeys + "CDelta.IAllocator";
    public const string BuiltinComptimeAllocatorIntrinsic = BuiltinPrefix + "comptimeallocator";
    public const string TypeKindEnumKey = CorelibKeys + "CDelta.TypeKind";

    private static TypeId SliceOfStruct(Module module, string key)
    {
        if (!module.StructsByKey.TryGetValue(key, out StructId found))
        {
            return TypeId.None;
        }

        var builder = new ModuleBuilder(module);
        return builder.SliceOf(builder.StructType(found), true);
    }

    private static TypeId EnumNamed(Module module, string key) =>
        module.EnumsByKey.TryGetValue(key, out EnumId found) ? new ModuleBuilder(module).EnumType(found) : TypeId.None;

    public static TypeId Pointee(Module module, TypeId pointer)
    {
        if (pointer.IsNone || module.Types[pointer.Index].Kind != TypeKind.Ptr)
        {
            return TypeId.None;
        }

        return new TypeId(module.Types[pointer.Index].A);
    }

    public static int[] PlaceTypeArgs(Module module, Place place) => place.Args > 0 ? module.TypeLists[place.Args - 1] : [];

    public static TypeId GlobalType(Module module, Place place)
    {
        GlobalDecl global = module.Globals[place.Id];
        return IrSubstitution.Apply(module, global.Type, IrSubstitution.Bind(module, global.TypeParams, PlaceTypeArgs(module, place)));
    }

    public static TypeId OfPlace(Module module, Body body, PlaceId place)
    {
        Place p = body.Places[place.Index];
        TypeId current;
        switch (p.Base)
        {
            case PlaceBase.Local:
                current = body.Locals[p.Id].Type;
                break;
            case PlaceBase.Global:
                current = GlobalType(module, p);
                break;
            default:
                current = Pointee(module, body.Locals[p.Id].Type);
                break;
        }

        for (int i = 0; i < p.Projections.Count && !current.IsNone; i++)
        {
            Projection projection = body.Projections[p.Projections.Start + i];
            current = Project(module, current, projection);
        }

        return current;
    }

    public static TypeId Project(Module module, TypeId type, Projection projection)
    {
        TypeNode node = module.Types[type.Index];
        switch (projection.Kind)
        {
            case ProjectionKind.Field:
                if (node.Kind != TypeKind.Struct)
                {
                    return TypeId.None;
                }

                StructDecl declaration = module.Structs[node.A];
                return projection.Value >= 0 && projection.Value < declaration.Fields.Count
                    ? IrSubstitution.FieldType(module, node, projection.Value)
                    : TypeId.None;
            case ProjectionKind.Index:
                return node.Kind is TypeKind.Array or TypeKind.Slice ? new TypeId(node.A) : TypeId.None;
            case ProjectionKind.Payload:
                if (node.Kind == TypeKind.Union)
                {
                    UnionDecl union = module.Unions[node.A];
                    return projection.Value >= 0 && projection.Value < union.Members.Count ? module.UnionMembers[union.Members.Start + projection.Value] : TypeId.None;
                }

                return node.Kind is TypeKind.Optional or TypeKind.Result && projection.Value == 0 ? new TypeId(node.A) : TypeId.None;
            default:
                return TypeId.None;
        }
    }

    public static TypeId OfConstant(Module module, ConstId constant) => module.Constants[constant.Index].Type;

    public static TypeId OfOperand(Module module, Body body, OperandId operand)
    {
        Operand o = body.Operands[operand.Index];
        return o.Kind switch
        {
            OperandKind.Copy => OfPlace(module, body, new PlaceId(o.A)),
            OperandKind.Const => OfConstant(module, new ConstId(o.A)),
            OperandKind.Undef => new TypeId(o.A),
            OperandKind.FnRef => new ModuleBuilder(module).FunctionTypeOf(new FunctionId(o.A), o.B > 0 ? [.. module.TypeLists[o.B - 1].Select(index => new TypeId(index))] : null),
            _ => TypeId.None,
        };
    }

    public static TypeId OfRvalue(Module module, Body body, RvalueId rvalue)
    {
        Rvalue r = body.Rvalues[rvalue.Index];
        TypeId boolean = module.Type(new TypeNode(TypeKind.Bool, TypeFlags.None, 0, 0));
        TypeId i32 = module.Type(new TypeNode(TypeKind.I32, TypeFlags.None, 0, 0));
        switch (r.Kind)
        {
            case RvalueKind.Use:
                return OfOperand(module, body, r.A);
            case RvalueKind.Binop:
                var op = (BinOp)r.Op;
                if (op >= BinOp.Eq)
                {
                    return boolean;
                }

                TypeId left = OfOperand(module, body, r.A);
                if (!left.IsNone && module.Types[left.Index].Kind == TypeKind.Ptr && op == BinOp.Sub)
                {
                    TypeId right = OfOperand(module, body, r.B);
                    if (!right.IsNone && module.Types[right.Index].Kind == TypeKind.Ptr)
                    {
                        return module.Type(new TypeNode(TypeKind.ISize, TypeFlags.None, 0, 0));
                    }
                }

                return left;
            case RvalueKind.Unop:
                return OfOperand(module, body, r.A);
            case RvalueKind.Cast:
            case RvalueKind.Aggregate:
            case RvalueKind.DynMake:
            case RvalueKind.ClosureMake:
            case RvalueKind.UnionMake:
                return r.Type;
            case RvalueKind.Tag:
                return module.Type(new TypeNode(TypeKind.U32, TypeFlags.None, 0, 0));
            case RvalueKind.Addr:
                TypeId target = OfPlace(module, body, r.Place);
                return target.IsNone
                    ? TypeId.None
                    : module.Type(new TypeNode(TypeKind.Ptr, r.Aux == 0 ? TypeFlags.Const : TypeFlags.None, target.Index, 0));
            case RvalueKind.Len:
            case RvalueKind.SizeOf:
            case RvalueKind.AlignOf:
            case RvalueKind.OffsetOf:
                return i32;
            case RvalueKind.HasPayload:
                return boolean;
            case RvalueKind.Slice:
                TypeId sliced = OfPlace(module, body, r.Place);
                if (sliced.IsNone)
                {
                    return TypeId.None;
                }

                TypeNode slicedNode = module.Types[sliced.Index];
                return slicedNode.Kind is TypeKind.Array or TypeKind.Slice
                    ? module.Type(new TypeNode(TypeKind.Slice, slicedNode.Kind == TypeKind.Slice ? slicedNode.Flags & (TypeFlags.Const | TypeFlags.Text) : TypeFlags.None, slicedNode.A, 0))
                    : TypeId.None;
            case RvalueKind.Alloca:
                TypeFlags many = TypeFlags.Nullable | TypeFlags.Many;
                return module.Type(new TypeNode(TypeKind.Ptr, many, r.Type.Index, 0));
            case RvalueKind.OptionalSome:
                TypeId payload = OfOperand(module, body, r.A);
                return payload.IsNone ? TypeId.None : module.Type(new TypeNode(TypeKind.Optional, TypeFlags.None, payload.Index, 0));
            case RvalueKind.OptionalNone:
                return module.Type(new TypeNode(TypeKind.Optional, TypeFlags.None, r.Type.Index, 0));
            case RvalueKind.ResultOk:
            case RvalueKind.ResultErr:
                return r.Type;
            case RvalueKind.Err:
                TypeId failing = OfPlace(module, body, r.Place);
                return failing.IsNone || module.Types[failing.Index].Kind != TypeKind.Result ? TypeId.None : new TypeId(module.Types[failing.Index].B);
            case RvalueKind.Errcode:
                return module.Type(new TypeNode(TypeKind.U16, TypeFlags.None, 0, 0));
            case RvalueKind.Intrinsic:
                if (module.Strings[r.Aux].StartsWith(ImplementedMaskPrefix, StringComparison.Ordinal))
                {
                    return module.Type(new TypeNode(TypeKind.U64, TypeFlags.None, 0, 0));
                }

                if (module.Strings[r.Aux] == AttributeIsIntrinsic)
                {
                    return module.Type(new TypeNode(TypeKind.Bool, TypeFlags.None, 0, 0));
                }

                if (module.Strings[r.Aux] is ErrorReportIntrinsic or TracePrintIntrinsic or CompileErrorIntrinsic or HookAddIntrinsic or HookReportIntrinsic or AtomicStoreIntrinsic or AtomicFenceIntrinsic)
                {
                    return module.Type(new TypeNode(TypeKind.Void, TypeFlags.None, 0, 0));
                }

                switch (module.Strings[r.Aux])
                {
                    case AtomicLoadIntrinsic:
                    case AtomicExchangeIntrinsic:
                    case AtomicCompareExchangeIntrinsic:
                    case AtomicAddIntrinsic:
                    case AtomicSubtractIntrinsic:
                    case AtomicAndIntrinsic:
                    case AtomicOrIntrinsic:
                        TypeId atomicTarget = OfOperand(module, body, body.Args[r.Args.Start]);
                        return new TypeId(module.Types[atomicTarget.Index].A);
                    case StackBuildIdIntrinsic:
                        return module.Type(new TypeNode(TypeKind.U128, TypeFlags.None, 0, 0));
                    case ErrorNameIntrinsic:
                        return module.Type(new TypeNode(TypeKind.Slice, TypeFlags.Const, module.Type(new TypeNode(TypeKind.U8, TypeFlags.None, 0, 0)).Index, 0));
                    case EmbedIntrinsic:
                        return module.Type(new TypeNode(TypeKind.Slice, TypeFlags.Const, module.Type(new TypeNode(TypeKind.U8, TypeFlags.None, 0, 0)).Index, 0));
                    case TextEqlIntrinsic:
                    case DynIsNullIntrinsic:
                    case PtrAlignedIntrinsic:
                    case SpansOverlapIntrinsic:
                    case ValueEqlIntrinsic:
                        return module.Type(new TypeNode(TypeKind.Bool, TypeFlags.None, 0, 0));
                    case Utf8NextIntrinsic:
                    case StackCaptureIntrinsic:
                    case ValueHashIntrinsic:
                        return module.Type(new TypeNode(TypeKind.I32, TypeFlags.None, 0, 0));
                    case BuiltinOsIntrinsic:
                        return EnumNamed(module, CorelibKeys + "CDelta.Os");
                    case BuiltinArchIntrinsic:
                        return EnumNamed(module, CorelibKeys + "CDelta.Arch");
                    case BuiltinAbiIntrinsic:
                        return EnumNamed(module, CorelibKeys + "CDelta.Abi");
                    case BuiltinModeIntrinsic:
                        return EnumNamed(module, CorelibKeys + "CDelta.BuildMode");
                    case BuiltinEndianIntrinsic:
                        return EnumNamed(module, CorelibKeys + "CDelta.Endian");
                    case BuiltinComptimeAllocatorIntrinsic:
                        return module.InterfacesByKey.TryGetValue(AllocatorKey, out InterfaceId allocator)
                            ? new ModuleBuilder(module).DynOf(new ModuleBuilder(module).InterfaceType(allocator, []))
                            : TypeId.None;
                    case BuiltinPointerSizeIntrinsic:
                        return i32;
                    case BuiltinLinkLibCIntrinsic or BuiltinIsTestIntrinsic or BuiltinSafetyChecksIntrinsic:
                        return boolean;
                    case BuiltinOptionIntrinsic:
                        Operand requested = body.Operands[body.Args[r.Args.Start].Index];
                        return requested.Kind == OperandKind.Const ? new TypeId((int)module.Constants[requested.A].Value) : TypeId.None;
                    case TypeInfoFieldsIntrinsic:
                        return SliceOfStruct(module, FieldInfoKey);
                    case TypeInfoPropertiesIntrinsic:
                        return SliceOfStruct(module, PropertyInfoKey);
                    case TypeInfoMembersIntrinsic:
                        return SliceOfStruct(module, EnumMemberInfoKey);
                    case TypeInfoAttributesIntrinsic:
                        return SliceOfStruct(module, AttributeInfoKey);
                    case TypeInfoMethodsIntrinsic or TypeInfoGenericMethodsIntrinsic or TypeInfoConstructorsIntrinsic or TypeInfoImplementationIntrinsic:
                        return SliceOfStruct(module, MethodInfoKey);
                    case TypeInfoInvokeIntrinsic:
                        return module.StructsByKey.TryGetValue(MethodInfoKey, out StructId methodInfo) ? new ModuleBuilder(module).StructType(methodInfo) : TypeId.None;
                    case MethodInfoAsIntrinsic:
                        Operand delegated = body.Operands[body.Args[r.Args.Start + 1].Index];
                        return delegated.Kind == OperandKind.Const ? new TypeId((int)module.Constants[delegated.A].Value) : TypeId.None;
                    case TypeInfoKindIntrinsic:
                        return module.EnumsByKey.TryGetValue(TypeKindEnumKey, out EnumId kinds) ? new ModuleBuilder(module).EnumType(kinds) : TypeId.None;
                    case TypeInfoLocationIntrinsic or InputAtIntrinsic:
                        return module.StructsByKey.TryGetValue(SourceLocationKey, out StructId location) ? new ModuleBuilder(module).StructType(location) : TypeId.None;
                    case TypeInfoPartialIntrinsic:
                        return boolean;
                    case CompilationReferencesIntrinsic:
                        return SliceOfStruct(module, ReferenceInfoKey);
                    case TypeInfoNameIntrinsic or TypeInfoNamespaceIntrinsic:
                        return module.Type(new TypeNode(TypeKind.Slice, TypeFlags.Const, module.Type(new TypeNode(TypeKind.U8, TypeFlags.None, 0, 0)).Index, 0));
                    case TypeInfoSizeIntrinsic or TypeInfoAlignmentIntrinsic or TypeInfoLengthIntrinsic:
                        return i32;
                    case TypeInfoSignedIntrinsic or TypeInfoImplementsIntrinsic or TypeInfoFlagsIntrinsic:
                        return boolean;
                    case TypeInfoTypeArgumentsIntrinsic or TypeInfoInterfacesIntrinsic:
                        var types = new ModuleBuilder(module);
                        return types.SliceOf(module.Type(new TypeNode(TypeKind.ComptimeTypeInfo, TypeFlags.None, 0, 0)), true);
                    case TypeInfoDeclaringIntrinsic:
                        var optionals = new ModuleBuilder(module);
                        return optionals.OptionalOf(module.Type(new TypeNode(TypeKind.ComptimeTypeInfo, TypeFlags.None, 0, 0)));
                    case TypeInfoElementIntrinsic:
                        return module.Type(new TypeNode(TypeKind.ComptimeTypeInfo, TypeFlags.None, 0, 0));
                    default:
                        return TypeId.None;
                }
            case RvalueKind.Comptime:
                return module.Functions[r.CalleeId].Return;
            case RvalueKind.Call:
                if (r.Callee == CalleeKind.Direct)
                {
                    return module.Functions[r.CalleeId].Return;
                }

                if (r.Callee == CalleeKind.Dyn)
                {
                    TypeId dynType = OfOperand(module, body, new OperandId(r.CalleeId));
                    return dynType.IsNone || module.Types[dynType.Index].Kind != TypeKind.Dyn
                        ? TypeId.None
                        : IrTypes.InterfaceMethodSignature(module, new TypeId(module.Types[dynType.Index].A), r.Aux)?.Return ?? TypeId.None;
                }

                if (r.Callee == CalleeKind.New)
                {
                    return r.Type;
                }

                if (r.Callee == CalleeKind.Closure)
                {
                    TypeId closureType = OfOperand(module, body, new OperandId(r.CalleeId));
                    return closureType.IsNone || module.Types[closureType.Index].Kind != TypeKind.Closure ? TypeId.None : module.Sigs[module.Types[closureType.Index].A].Return;
                }

                if (r.Callee == CalleeKind.Union)
                {
                    TypeId pointer = OfOperand(module, body, new OperandId(r.CalleeId));
                    TypeId pointee = pointer.IsNone || module.Types[pointer.Index].Kind != TypeKind.Ptr ? TypeId.None : new TypeId(module.Types[pointer.Index].A);
                    return pointee.IsNone || module.Types[pointee.Index].Kind != TypeKind.Union
                        ? TypeId.None
                        : IrTypes.InterfaceMethodSignature(module, module.Unions[module.Types[pointee.Index].A].Interface, r.Aux)?.Return ?? TypeId.None;
                }

                TypeId calleeType = OfOperand(module, body, new OperandId(r.CalleeId));
                TypeNode node = module.Types[calleeType.Index];
                return node.Kind == TypeKind.Fn ? module.Sigs[node.A].Return : TypeId.None;
            default:
                return TypeId.None;
        }
    }
}
