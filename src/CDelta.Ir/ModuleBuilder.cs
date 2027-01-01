namespace CDelta.Ir;

public sealed class ModuleBuilder(Module module)
{
    public Module Module { get; } = module;

    public SourceId AddSource(string fullPath, string displayPath)
    {
        Module.Sources.Add(new SourceFile(fullPath, displayPath));
        return new SourceId(Module.Sources.Count - 1);
    }

    public TypeId Primitive(TypeKind kind) => Module.Type(new TypeNode(kind, TypeFlags.None, 0, 0));

    public TypeId Pointer(TypeId element, TypeFlags flags) => Module.Type(new TypeNode(TypeKind.Ptr, flags, element.Index, 0));

    public TypeId SliceOf(TypeId element, bool isConst, bool isText = false) =>
        Module.Type(new TypeNode(TypeKind.Slice, (isConst ? TypeFlags.Const : TypeFlags.None) | (isText ? TypeFlags.Text : TypeFlags.None), element.Index, 0));

    public TypeId OptionalOf(TypeId payload) => Module.Type(new TypeNode(TypeKind.Optional, TypeFlags.None, payload.Index, 0));

    public TypeId ResultOf(TypeId value, TypeId error) => Module.Type(new TypeNode(TypeKind.Result, TypeFlags.None, value.Index, error.Index));

    public TypeId AnyError() => Module.Type(new TypeNode(TypeKind.AnyError, TypeFlags.None, 0, 0));

    public TypeId ErrorSetOf(IEnumerable<string> names)
    {
        string[] sorted = [.. names.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
        int[] encoded = new int[sorted.Length];
        for (int i = 0; i < encoded.Length; i++)
        {
            encoded[i] = Module.Intern(sorted[i]).Index;
        }

        return Module.Type(new TypeNode(TypeKind.ErrorSet, TypeFlags.None, Module.TypeList(encoded).Index, 0));
    }

    public TypeId ErrorSetOf(TypeId parameter) => Module.Type(new TypeNode(TypeKind.ErrorParam, TypeFlags.None, parameter.Index, 0));

    public ConstId ErrorConstant(TypeId type, string name) =>
        Module.Constant(new ConstNode(ConstKind.Error, type, Module.Intern(name).Index, BytesId.None, TypeListId.None));

    public TypeId ArrayOf(TypeId element, int length) => Module.Type(new TypeNode(TypeKind.Array, TypeFlags.None, element.Index, length));

    public SigId Signature(CallConv conv, IReadOnlyList<SigParam> parameters, TypeId result, bool variadic, ParamMode returnMode = ParamMode.Value)
    {
        int[] encoded = new int[parameters.Count];
        for (int i = 0; i < encoded.Length; i++)
        {
            encoded[i] = parameters[i].Encode();
        }

        return Module.Sig(new SigNode(conv, Module.TypeList(encoded), result, returnMode, variadic));
    }

    public TypeId FunctionPointer(SigId sig) => Module.Type(new TypeNode(TypeKind.Fn, TypeFlags.None, sig.Index, 0));

    public ConstId IntConstant(TypeId type, Int128 value) =>
        Module.Constant(new ConstNode(ConstKind.Int, type, value, BytesId.None, TypeListId.None));

    public ConstId FloatConstant(TypeId type, ulong bits) =>
        Module.Constant(new ConstNode(ConstKind.Float, type, bits, BytesId.None, TypeListId.None));

    public ConstId BoolConstant(TypeId type, bool value) =>
        Module.Constant(new ConstNode(ConstKind.Bool, type, value ? 1 : 0, BytesId.None, TypeListId.None));

    public ConstId BytesConstant(TypeId type, byte[] data) =>
        Module.Constant(new ConstNode(ConstKind.Bytes, type, 0, Module.InternBytes(data), TypeListId.None));

    public ConstId AggregateConstant(TypeId type, IReadOnlyList<ConstId> items)
    {
        int[] encoded = new int[items.Count];
        for (int i = 0; i < encoded.Length; i++)
        {
            encoded[i] = items[i].Index;
        }

        return Module.Constant(new ConstNode(ConstKind.Aggregate, type, 0, BytesId.None, Module.TypeList(encoded)));
    }

    public ConstId AddressConstant(TypeId type, GlobalId global, int offset) =>
        Module.Constant(new ConstNode(ConstKind.Address, type, global.Index, BytesId.None, TypeListId.None, offset));

    public ConstId FunctionConstant(TypeId type, FunctionId function) =>
        Module.Constant(new ConstNode(ConstKind.Function, type, function.Index, BytesId.None, TypeListId.None));

    public ConstId DynConstant(TypeId type, int impl, ConstId self) =>
        Module.Constant(new ConstNode(ConstKind.Dyn, type, impl, BytesId.None, Module.TypeList([self.Index])));

    public ConstId UndefConstant(TypeId type) => Module.Constant(new ConstNode(ConstKind.Undef, type, 0, BytesId.None, TypeListId.None));

    public GlobalId DeclareGlobal(
        string key,
        string name,
        SourceSpan span,
        Origin origin,
        TypeId type,
        bool mutable,
        bool threadLocal,
        ConstId initializer,
        LinkageKind linkage,
        string? exportName)
    {
        var decl = new GlobalDecl(
            Module.Intern(key),
            Module.Intern(name),
            span,
            origin,
            IdRange.Empty,
            type,
            mutable,
            threadLocal,
            initializer,
            linkage,
            exportName is null ? StringId.None : Module.Intern(exportName),
            StringId.None,
            0);
        var id = new GlobalId(Module.Globals.Count);
        Module.Globals.Add(decl);
        Module.GlobalsByKey.Add(key, id);
        return id;
    }

    public ConstId TypeConstant(TypeId type, TypeKind handle = TypeKind.ComptimeType) =>
        Module.Constant(new ConstNode(ConstKind.Type, Primitive(handle), type.Index, BytesId.None, TypeListId.None));

    public ConstId NullConstant(TypeId type) => Module.Constant(new ConstNode(ConstKind.Null, type, 0, BytesId.None, TypeListId.None));

    public EnumId DeclareEnum(
        string key,
        string name,
        SourceSpan span,
        Origin origin,
        TypeId underlying,
        bool exhaustive,
        IReadOnlyList<(string Name, Int128 Value)> members)
    {
        int start = Module.EnumMembers.Count;
        foreach ((string memberName, Int128 value) in members)
        {
            Module.EnumMembers.Add(new EnumMember(Module.Intern(memberName), value));
        }

        var id = new EnumId(Module.Enums.Count);
        Module.Enums.Add(new EnumDecl(
            Module.Intern(key),
            Module.Intern(name),
            span,
            origin,
            IdRange.Empty,
            underlying,
            exhaustive,
            new IdRange(start, members.Count),
            StringId.None));
        Module.EnumsByKey.Add(key, id);
        return id;
    }

    public OpaqueId DeclareOpaque(string key, string name, SourceSpan span, Origin origin)
    {
        var id = new OpaqueId(Module.Opaques.Count);
        Module.Opaques.Add(new OpaqueDecl(Module.Intern(key), Module.Intern(name), span, origin, IdRange.Empty));
        Module.OpaquesByKey.Add(key, id);
        return id;
    }

    public TypeId ParamType(string name) => Module.Type(new TypeNode(TypeKind.Param, TypeFlags.None, Module.Intern(name).Index, 0));

    public void SetTypeParams(FunctionId function, IReadOnlyList<string> names)
    {
        int start = Module.TypeParams.Count;
        foreach (string name in names)
        {
            Module.TypeParams.Add(Module.Intern(name));
        }

        Module.Functions[function.Index] = Module.Functions[function.Index] with { TypeParams = new IdRange(start, names.Count) };
    }

    public void SetTypeParams(GlobalId global, IReadOnlyList<string> names)
    {
        int start = Module.TypeParams.Count;
        foreach (string name in names)
        {
            Module.TypeParams.Add(Module.Intern(name));
        }

        Module.Globals[global.Index] = Module.Globals[global.Index] with { TypeParams = new IdRange(start, names.Count) };
    }

    public InterfaceId DeclareInterface(string key, string name, SourceSpan span, IReadOnlyList<string> typeParams)
    {
        int start = Module.TypeParams.Count;
        foreach (string typeParam in typeParams)
        {
            Module.TypeParams.Add(Module.Intern(typeParam));
        }

        var id = new InterfaceId(Module.Interfaces.Count);
        Module.Interfaces.Add(new InterfaceDecl(Module.Intern(key), Module.Intern(name), span, new IdRange(start, typeParams.Count), IdRange.Empty));
        Module.InterfacesByKey.Add(key, id);
        return id;
    }

    public void DefineInterfaceBases(InterfaceId id, IReadOnlyList<TypeId> bases)
    {
        int start = Module.InterfaceBases.Count;
        Module.InterfaceBases.AddRange(bases);
        Module.Interfaces[id.Index] = Module.Interfaces[id.Index] with { Bases = new IdRange(start, bases.Count) };
    }

    public void DefineInterfaceMethods(InterfaceId id, IReadOnlyList<InterfaceMethod> methods)
    {
        int start = Module.InterfaceMethods.Count;
        Module.InterfaceMethods.AddRange(methods);
        Module.Interfaces[id.Index] = Module.Interfaces[id.Index] with { Methods = new IdRange(start, methods.Count) };
    }

    public UnionId DeclareUnion(string key, string name, SourceSpan span, TypeId contract = default)
    {
        var id = new UnionId(Module.Unions.Count);
        Module.Unions.Add(new UnionDecl(Module.Intern(key), Module.Intern(name), span, contract.Equals(default(TypeId)) ? TypeId.None : contract, IdRange.Empty, TypeId.None, UnionDecl.NotComputed, UnionDecl.NotComputed));
        Module.UnionsByKey.Add(key, id);
        return id;
    }

    public void DefineUnionMembers(UnionId id, IReadOnlyList<TypeId> members)
    {
        int start = Module.UnionMembers.Count;
        Module.UnionMembers.AddRange(members);
        Module.Unions[id.Index] = Module.Unions[id.Index] with { Members = new IdRange(start, members.Count) };
    }

    public TypeId Unknown(string name) => Module.Type(new TypeNode(TypeKind.Unknown, TypeFlags.None, Module.Intern(name).Index, 0));

    public TypeId UnionType(UnionId id) => Module.Type(new TypeNode(TypeKind.Union, TypeFlags.None, id.Index, 0));

    public TypeId ClosureType(SigId sig) => Module.Type(new TypeNode(TypeKind.Closure, TypeFlags.None, sig.Index, 0));

    public TypeId FunctionTypeOf(FunctionId function, IReadOnlyList<TypeId>? typeArgs)
    {
        TypeId declared = FunctionTypeOf(function);
        if (typeArgs is not { Count: > 0 })
        {
            return declared;
        }

        SigNode generic = Module.Sigs[Module.Types[declared.Index].A];
        Dictionary<int, TypeId> bindings = IrSubstitution.Bind(Module, Module.Functions[function.Index], [.. typeArgs.Select(type => type.Index)]);
        var applied = new List<SigParam>();
        foreach (SigParam parameter in Module.TypeLists[generic.Params.Index].Select(SigParam.Decode))
        {
            applied.Add(new SigParam(IrSubstitution.Apply(Module, parameter.Type, bindings), parameter.Mode));
        }

        return FunctionPointer(Signature(generic.Conv, applied, IrSubstitution.Apply(Module, generic.Return, bindings), generic.Variadic, generic.ReturnMode));
    }

    public TypeId FunctionTypeOf(FunctionId function)
    {
        FunctionDecl declaration = Module.Functions[function.Index];
        var parameters = new List<SigParam>();
        for (int i = 0; i < declaration.Params.Count; i++)
        {
            ParamDecl parameter = Module.Params[declaration.Params.Start + i];
            parameters.Add(new SigParam(parameter.Type, parameter.Mode));
        }

        return FunctionPointer(Signature(declaration.Conv, parameters, declaration.Return, declaration.Variadic, declaration.ReturnMode));
    }

    public TypeId ClosureTypeOf(FunctionId function, IReadOnlyList<TypeId>? typeArgs = null)
    {
        if (typeArgs is { Count: > 0 })
        {
            TypeId declared = ClosureTypeOf(function);
            SigNode generic = Module.Sigs[Module.Types[declared.Index].A];
            Dictionary<int, TypeId> bindings = IrSubstitution.Bind(Module, Module.Functions[function.Index], [.. typeArgs.Select(type => type.Index)]);
            var applied = new List<SigParam>();
            foreach (SigParam parameter in Module.TypeLists[generic.Params.Index].Select(SigParam.Decode))
            {
                applied.Add(new SigParam(IrSubstitution.Apply(Module, parameter.Type, bindings), parameter.Mode));
            }

            return ClosureType(Signature(CallConv.Default, applied, IrSubstitution.Apply(Module, generic.Return, bindings), false, generic.ReturnMode));
        }

        FunctionDecl declaration = Module.Functions[function.Index];
        var parameters = new List<SigParam>();
        for (int i = IrTypes.ContextParameters; i < declaration.Params.Count; i++)
        {
            ParamDecl parameter = Module.Params[declaration.Params.Start + i];
            parameters.Add(new SigParam(parameter.Type, parameter.Mode));
        }

        return ClosureType(Signature(CallConv.Default, parameters, declaration.Return, false, declaration.ReturnMode));
    }

    public TypeId DynOf(TypeId interfaceType) => Module.Type(new TypeNode(TypeKind.Dyn, TypeFlags.None, interfaceType.Index, 0));

    public TypeId InterfaceType(InterfaceId id, IReadOnlyList<TypeId>? typeArgs = null) =>
        Module.Type(new TypeNode(
            TypeKind.Interface,
            TypeFlags.None,
            id.Index,
            typeArgs is { Count: > 0 } ? Module.TypeList([.. typeArgs.Select(type => type.Index)]).Index + 1 : 0));

    public void DeclareImpl(string key, TypeId type, TypeId interfaceType, IReadOnlyList<ImplMethod> methods)
    {
        int start = Module.ImplMethods.Count;
        Module.ImplMethods.AddRange(methods);
        Module.Impls.Add(new ImplDecl(Module.Intern(key), type, interfaceType, new IdRange(start, methods.Count)));
    }

    public int ConstrainedRef(string param, TypeId interfaceType, string method)
    {
        var item = new ConstrainedRef(Module.Intern(param), interfaceType, Module.Intern(method));
        int existing = Module.ConstrainedRefs.IndexOf(item);
        if (existing >= 0)
        {
            return existing;
        }

        Module.ConstrainedRefs.Add(item);
        return Module.ConstrainedRefs.Count - 1;
    }

    public TypeId OpaqueType(OpaqueId id) => Module.Type(new TypeNode(TypeKind.Opaque, TypeFlags.None, id.Index, 0));

    public int AddCImport(CImportDecl import)
    {
        Module.CImports.Add(import);
        return Module.CImports.Count - 1;
    }

    public TypeId EnumType(EnumId id) => Module.Type(new TypeNode(TypeKind.Enum, TypeFlags.None, id.Index, 0));

    public StructId DeclareStruct(
        string key,
        string name,
        SourceSpan span,
        Origin origin,
        IReadOnlyList<FieldDecl> fields,
        StructLayoutKind layout,
        int pack,
        int minSize,
        IReadOnlyList<string> attributes)
    {
        int fieldStart = Module.Fields.Count;
        Module.Fields.AddRange(fields);
        int attrStart = Module.Attributes.Count;
        foreach (string attribute in attributes)
        {
            Module.Attributes.Add(new AttributeNode(Module.Intern(attribute), TypeId.None, IdRange.Empty));
        }

        var decl = new StructDecl(
            Module.Intern(key),
            Module.Intern(name),
            span,
            origin,
            new IdRange(attrStart, attributes.Count),
            new IdRange(fieldStart, fields.Count),
            layout,
            pack,
            minSize,
            StructDecl.NotComputed,
            StructDecl.NotComputed,
            default,
            StringId.None);
        var id = new StructId(Module.Structs.Count);
        Module.Structs.Add(decl);
        Module.StructsByKey.Add(key, id);
        return id;
    }

    public StructId BeginStruct(
        string key,
        string name,
        SourceSpan span,
        Origin origin,
        StructLayoutKind layout,
        int pack,
        int minSize,
        IReadOnlyList<string> attributes) =>
        DeclareStruct(key, name, span, origin, [], layout, pack, minSize, attributes);

    public void DefineFields(StructId id, IReadOnlyList<FieldDecl> fields)
    {
        int start = Module.Fields.Count;
        Module.Fields.AddRange(fields);
        Module.Structs[id.Index] = Module.Structs[id.Index] with { Fields = new IdRange(start, fields.Count) };
    }

    public TypeId StructType(StructId id, IReadOnlyList<TypeId>? typeArgs = null) =>
        Module.Type(new TypeNode(
            TypeKind.Struct,
            TypeFlags.None,
            id.Index,
            typeArgs is { Count: > 0 } ? Module.TypeList([.. typeArgs.Select(type => type.Index)]).Index + 1 : 0));

    public void SetStructTypeParams(StructId id, IReadOnlyList<string> names)
    {
        int start = Module.TypeParams.Count;
        foreach (string name in names)
        {
            Module.TypeParams.Add(Module.Intern(name));
        }

        Module.Structs[id.Index] = Module.Structs[id.Index] with { TypeParams = new IdRange(start, names.Count) };
    }

    public FunctionId DeclareFunction(
        string key,
        string name,
        SourceSpan span,
        Origin origin,
        IReadOnlyList<ParamDecl> parameters,
        bool variadic,
        TypeId result,
        CallConv conv,
        LinkageKind linkage,
        string? exportName,
        IReadOnlyList<string> attributes,
        ParamMode returnMode = ParamMode.Value)
    {
        int paramStart = Module.Params.Count;
        Module.Params.AddRange(parameters);

        int attrStart = Module.Attributes.Count;
        foreach (string attribute in attributes)
        {
            Module.Attributes.Add(new AttributeNode(Module.Intern(attribute), TypeId.None, IdRange.Empty));
        }

        var decl = new FunctionDecl(
            Module.Intern(key),
            Module.Intern(name),
            span,
            origin,
            new IdRange(attrStart, attributes.Count),
            new IdRange(paramStart, parameters.Count),
            variadic,
            result,
            returnMode,
            conv,
            linkage,
            exportName is null ? StringId.None : Module.Intern(exportName),
            false,
            StringId.None,
            InlineKind.Default,
            SafetyOverride.Default);
        var id = new FunctionId(Module.Functions.Count);
        Module.Functions.Add(decl);
        Module.Bodies.Add(null);
        Module.FunctionsByKey.Add(key, id);
        return id;
    }

    public const string DocAttribute = "cdelta.Doc";

    public ConstId TextConstant(string text) =>
        BytesConstant(SliceOf(Primitive(TypeKind.U8), true), System.Text.Encoding.UTF8.GetBytes(text));

    public IdRange AppendAttribute(IdRange existing, string name, IReadOnlyList<(string? Name, ConstId Value)> arguments)
    {
        int start = Module.Attributes.Count;
        for (int i = 0; i < existing.Count; i++)
        {
            Module.Attributes.Add(Module.Attributes[existing.Start + i]);
        }

        Module.Attributes.Add(new AttributeNode(Module.Intern(name), TypeId.None, IdRange.Empty));
        var range = new IdRange(start, existing.Count + 1);
        SetAttributeArguments(range, existing.Count, arguments);
        return range;
    }

    public void AddDoc(FunctionId id, string text) =>
        Module.Functions[id.Index] = Module.Functions[id.Index] with { Attributes = AppendAttribute(Module.Functions[id.Index].Attributes, DocAttribute, [(null, TextConstant(text))]) };

    public void AddDoc(GlobalId id, string text) =>
        Module.Globals[id.Index] = Module.Globals[id.Index] with { Attributes = AppendAttribute(Module.Globals[id.Index].Attributes, DocAttribute, [(null, TextConstant(text))]) };

    public void AddDoc(StructId id, string text) =>
        Module.Structs[id.Index] = Module.Structs[id.Index] with { Attributes = AppendAttribute(Module.Structs[id.Index].Attributes, DocAttribute, [(null, TextConstant(text))]) };

    public void AddDoc(EnumId id, string text) =>
        Module.Enums[id.Index] = Module.Enums[id.Index] with { Attributes = AppendAttribute(Module.Enums[id.Index].Attributes, DocAttribute, [(null, TextConstant(text))]) };

    public void AddIntegerAttribute(FunctionId id, string name, string argument, int value) =>
        Module.Functions[id.Index] = Module.Functions[id.Index] with
        {
            Attributes = AppendAttribute(Module.Functions[id.Index].Attributes, name, [(argument, IntConstant(Primitive(TypeKind.I32), value))]),
        };

    public void AddTextAttribute(FunctionId id, string name, string argument, string value) =>
        Module.Functions[id.Index] = Module.Functions[id.Index] with
        {
            Attributes = AppendAttribute(Module.Functions[id.Index].Attributes, name, [(argument, TextConstant(value))]),
        };

    public void AddMarkerAttribute(FunctionId id, string name) =>
        Module.Functions[id.Index] = Module.Functions[id.Index] with
        {
            Attributes = AppendAttribute(Module.Functions[id.Index].Attributes, name, []),
        };

    public static string? DocOf(Module module, IdRange attributes)
    {
        for (int i = 0; i < attributes.Count; i++)
        {
            AttributeNode attribute = module.Attributes[attributes.Start + i];
            if (module.Text(attribute.Name) == DocAttribute && attribute.Args.Count == 1)
            {
                return System.Text.Encoding.UTF8.GetString(module.Bytes[module.Constants[module.AttributeArgs[attribute.Args.Start].Value.Index].Bytes.Index]);
            }
        }

        return null;
    }

    public void SetAttributeArguments(IdRange attributes, int index, IReadOnlyList<(string? Name, ConstId Value)> arguments)
    {
        int start = Module.AttributeArgs.Count;
        foreach ((string? name, ConstId value) in arguments)
        {
            Module.AttributeArgs.Add(new AttributeArg(name is null ? StringId.None : Module.Intern(name), value));
        }

        int slot = attributes.Start + index;
        Module.Attributes[slot] = Module.Attributes[slot] with { Args = new IdRange(start, arguments.Count) };
    }

    public IdRange AddAttributes(IReadOnlyList<(string Name, TypeId Type, IReadOnlyList<(string? Name, ConstId Value)> Arguments)> attributes)
    {
        int start = Module.Attributes.Count;
        foreach ((string name, TypeId type, _) in attributes)
        {
            Module.Attributes.Add(new AttributeNode(Module.Intern(name), type, IdRange.Empty));
        }

        var range = new IdRange(start, attributes.Count);
        for (int i = 0; i < attributes.Count; i++)
        {
            SetAttributeArguments(range, i, attributes[i].Arguments);
        }

        return range;
    }

    public IdRange ExtendAttributes(IdRange existing, IReadOnlyList<(string Name, TypeId Type, IReadOnlyList<(string? Name, ConstId Value)> Arguments)> added)
    {
        if (added.Count == 0)
        {
            return existing;
        }

        IdRange tail = AddAttributes(added);
        int start = Module.Attributes.Count;
        for (int i = 0; i < existing.Count; i++)
        {
            Module.Attributes.Add(Module.Attributes[existing.Start + i]);
        }

        for (int i = 0; i < tail.Count; i++)
        {
            Module.Attributes.Add(Module.Attributes[tail.Start + i]);
        }

        return new IdRange(start, existing.Count + tail.Count);
    }

    public void SetBody(FunctionId function, Body body) => Module.Bodies[function.Index] = body;
}
