using CDelta.Ir;

namespace CDelta.Core;

internal sealed class ModuleRemapper(Module source, Module destination)
{
    private readonly Dictionary<int, StructId> _structs = [];
    private readonly Dictionary<int, EnumId> _enums = [];
    private readonly Dictionary<string, StructId> _structInstances = [];
    private readonly Dictionary<int, bool> _dependsOnParams = [];

    public Dictionary<StructId, (StructId Source, IReadOnlyList<TypeId> Arguments)> Instances { get; } = [];

    public Dictionary<InterfaceId, (InterfaceId Source, IReadOnlyList<TypeId> Arguments)> InterfaceInstances { get; } = [];

    public Dictionary<int, TypeId>? Bindings { get; set; }

    public Func<int, int>? ImplOf { get; set; }

    public Func<int, int>? FunctionOf { get; set; }

    public Func<int, int>? GlobalOf { get; set; }

    public StringId String(StringId id) => id.IsNone ? id : destination.Intern(source.Text(id));

    private StringId? Scope(StringId? space) => space is { } named ? String(named) : null;

    public TypeId Type(TypeId id)
    {
        if (id.IsNone)
        {
            return id;
        }

        TypeNode node = source.Types[id.Index];
        switch (node.Kind)
        {
            case TypeKind.Ptr:
            case TypeKind.Slice:
            case TypeKind.Optional:
            case TypeKind.Array:
                return destination.Type(node with { A = Type(new TypeId(node.A)).Index });
            case TypeKind.Result:
                return destination.Type(node with { A = Type(new TypeId(node.A)).Index, B = Type(new TypeId(node.B)).Index });
            case TypeKind.ErrorSet:
                int[] names = source.TypeLists[node.A].Select(index => destination.Intern(source.Strings[index]).Index).ToArray();
                return destination.Type(node with { A = destination.TypeList(names).Index });
            case TypeKind.ErrorParam:
                TypeId argument = Type(new TypeId(node.A));
                TypeNode argumentNode = destination.Types[argument.Index];
                return argumentNode.Kind == TypeKind.Enum
                    ? new ModuleBuilder(destination).ErrorSetOf(MemberNames(destination.Enums[argumentNode.A]))
                    : new ModuleBuilder(destination).ErrorSetOf(argument);
            case TypeKind.Fn:
            case TypeKind.Closure:
                return destination.Type(node with { A = Sig(new SigId(node.A)).Index });
            case TypeKind.Struct:
                int[] sourceArgs = IrTypes.StructTypeArgs(source, node);
                if (sourceArgs.Length == 0)
                {
                    return Bindings is not null && DependsOnParams(new StructId(node.A))
                        ? new ModuleBuilder(destination).StructType(BoundStruct(new StructId(node.A)))
                        : destination.Type(node with { A = Struct(new StructId(node.A)).Index });
                }

                var mappedArgs = sourceArgs.Select(arg => Type(new TypeId(arg))).ToList();
                return new ModuleBuilder(destination).StructType(StructInstance(new StructId(node.A), mappedArgs));
            case TypeKind.Enum:
                return destination.Type(node with { A = Enum(new EnumId(node.A)).Index });
            case TypeKind.Opaque:
                return destination.Type(node with { A = Opaque(new OpaqueId(node.A)).Index });
            case TypeKind.Union:
                return destination.Type(node with { A = Union(new UnionId(node.A)).Index });
            case TypeKind.Interface:
                return new ModuleBuilder(destination).InterfaceType(InterfaceInstance(id, IrTypes.StructTypeArgs(source, node).Select(argument => Type(new TypeId(argument))).ToList()));
            case TypeKind.Dyn:
                return new ModuleBuilder(destination).DynOf(Type(new TypeId(node.A)));
            case TypeKind.Param:
                if (Bindings is not null && Bindings.TryGetValue(node.A, out TypeId bound))
                {
                    return bound;
                }

                throw new InvalidOperationException("the type parameter " + source.Strings[node.A] + " is not bound");
            case TypeKind.Unknown:
                return destination.Type(node with { A = String(new StringId(node.A)).Index });
            default:
                return destination.Type(node);
        }
    }

    private IEnumerable<string> MemberNames(EnumDecl declaration) =>
        Enumerable.Range(declaration.Members.Start, declaration.Members.Count).Select(index => destination.Strings[destination.EnumMembers[index].Name.Index]);

    public EnumId Enum(EnumId id)
    {
        if (_enums.TryGetValue(id.Index, out EnumId existing))
        {
            return existing;
        }

        EnumDecl declaration = source.Enums[id.Index];
        var members = new List<(string Name, Int128 Value)>();
        for (int i = 0; i < declaration.Members.Count; i++)
        {
            EnumMember member = source.EnumMembers[declaration.Members.Start + i];
            members.Add((source.Text(member.Name), member.Value));
        }

        var builder = new ModuleBuilder(destination);
        EnumId created = builder.DeclareEnum(
            source.Text(declaration.Key),
            source.Text(declaration.Name),
            declaration.Span,
            Origin(declaration.Origin),
            Type(declaration.Underlying),
            declaration.Exhaustive,
            members);
        _enums.Add(id.Index, created);
        IdRange copies = destination.Enums[created.Index].Members;
        for (int i = 0; i < copies.Count; i++)
        {
            IdRange memberAttributes = CopyAttributes(source.EnumMembers[declaration.Members.Start + i].Attributes);
            destination.EnumMembers[copies.Start + i] = destination.EnumMembers[copies.Start + i] with { Attributes = memberAttributes };
        }

        destination.Enums[created.Index] = destination.Enums[created.Index] with { Namespace = Scope(declaration.Namespace), Partial = declaration.Partial, ExportName = String(declaration.ExportName), Attributes = CopyAttributes(declaration.Attributes) };
        destination.Enums[created.Index] = destination.Enums[created.Index] with { Declaring = Declaring(declaration.Declaring) };
        return created;
    }

    public UnionId Union(UnionId id)
    {
        UnionDecl declaration = source.Unions[id.Index];
        string key = source.Text(declaration.Key);
        if (destination.UnionsByKey.TryGetValue(key, out UnionId existing))
        {
            return existing;
        }

        var builder = new ModuleBuilder(destination);
        UnionId created = builder.DeclareUnion(key, source.Text(declaration.Name), declaration.Span, Type(declaration.Interface));
        var members = new List<TypeId>();
        for (int i = 0; i < declaration.Members.Count; i++)
        {
            members.Add(Type(source.UnionMembers[declaration.Members.Start + i]));
        }

        builder.DefineUnionMembers(created, members);
        destination.Unions[created.Index] = destination.Unions[created.Index] with { Namespace = Scope(declaration.Namespace) };
        destination.Unions[created.Index] = destination.Unions[created.Index] with { Declaring = Declaring(declaration.Declaring) };
        return created;
    }

    public OpaqueId Opaque(OpaqueId id)
    {
        OpaqueDecl declaration = source.Opaques[id.Index];
        string key = source.Text(declaration.Key);
        if (destination.OpaquesByKey.TryGetValue(key, out OpaqueId existing))
        {
            return existing;
        }

        OpaqueId created = new ModuleBuilder(destination).DeclareOpaque(key, source.Text(declaration.Name), declaration.Span, Origin(declaration.Origin));
        destination.Opaques[created.Index] = destination.Opaques[created.Index] with { Namespace = Scope(declaration.Namespace) };
        destination.Opaques[created.Index] = destination.Opaques[created.Index] with { Declaring = Declaring(declaration.Declaring) };
        return created;
    }

    private bool DependsOnParams(StructId id)
    {
        if (_dependsOnParams.TryGetValue(id.Index, out bool known))
        {
            return known;
        }

        _dependsOnParams[id.Index] = false;
        StructDecl declaration = source.Structs[id.Index];
        bool depends = declaration.TypeParams.Count == 0;
        if (depends)
        {
            depends = false;
            for (int i = 0; i < declaration.Fields.Count && !depends; i++)
            {
                depends = MentionsParam(source.Fields[declaration.Fields.Start + i].Type);
            }
        }

        _dependsOnParams[id.Index] = depends;
        return depends;
    }

    private bool MentionsParam(TypeId type)
    {
        TypeNode node = source.Types[type.Index];
        return node.Kind switch
        {
            TypeKind.Param or TypeKind.ErrorParam => true,
            TypeKind.Ptr or TypeKind.Slice or TypeKind.Optional or TypeKind.Array or TypeKind.Dyn => MentionsParam(new TypeId(node.A)),
            TypeKind.Result => MentionsParam(new TypeId(node.A)) || MentionsParam(new TypeId(node.B)),
            TypeKind.Struct when IrTypes.StructTypeArgs(source, node).Length > 0 => IrTypes.StructTypeArgs(source, node).Any(argument => MentionsParam(new TypeId(argument))),
            TypeKind.Struct => DependsOnParams(new StructId(node.A)),
            _ => false,
        };
    }

    private StructId BoundStruct(StructId id)
    {
        StructDecl declaration = source.Structs[id.Index];
        var fields = new List<FieldDecl>();
        for (int i = 0; i < declaration.Fields.Count; i++)
        {
            FieldDecl field = source.Fields[declaration.Fields.Start + i];
            fields.Add(field with { Name = String(field.Name), Type = Type(field.Type), Attributes = CopyAttributes(field.Attributes) });
        }

        string name = source.Text(declaration.Key) + "<" + string.Join(", ", fields.Select(field => IrPrinter.TypeText(destination, field.Type))) + ">";
        if (destination.StructsByKey.TryGetValue(name, out StructId existing))
        {
            return existing;
        }

        var created = new StructId(destination.Structs.Count);
        destination.Structs.Add(declaration);
        destination.StructsByKey.Add(name, created);
        int fieldStart = destination.Fields.Count;
        destination.Fields.AddRange(fields);
        destination.Structs[created.Index] = declaration with
        {
            Key = destination.Intern(name),
            Name = destination.Intern(name),
            Origin = Origin(declaration.Origin),
            Fields = new IdRange(fieldStart, fields.Count),
            Attributes = CopyAttributes(declaration.Attributes),
            Namespace = Scope(declaration.Namespace),
            ExportName = StringId.None,
            Declaring = Declaring(declaration.Declaring),
        };
        return created;
    }

    private StructId StructInstance(StructId id, IReadOnlyList<TypeId> typeArguments)
    {
        string instanceKey = id.Index + "|" + string.Join(",", typeArguments.Select(argument => argument.Index));
        if (_structInstances.TryGetValue(instanceKey, out StructId existing))
        {
            return existing;
        }

        StructDecl declaration = source.Structs[id.Index];
        string name = source.Text(declaration.Key) + "<"
            + string.Join(", ", typeArguments.Select(argument => IrPrinter.TypeText(destination, argument))) + ">";
        var created = new StructId(destination.Structs.Count);
        destination.Structs.Add(declaration);
        destination.StructsByKey.Add(name, created);
        _structInstances.Add(instanceKey, created);
        Instances.Add(created, (id, typeArguments));

        var bindings = new Dictionary<int, TypeId>();
        for (int i = 0; i < declaration.TypeParams.Count; i++)
        {
            bindings[source.TypeParams[declaration.TypeParams.Start + i].Index] = typeArguments[i];
        }

        Dictionary<int, TypeId>? saved = Bindings;
        Bindings = bindings;
        var fields = new List<FieldDecl>();
        for (int i = 0; i < declaration.Fields.Count; i++)
        {
            FieldDecl field = source.Fields[declaration.Fields.Start + i];
            fields.Add(field with { Name = String(field.Name), Type = Type(field.Type), Attributes = CopyAttributes(field.Attributes) });
        }

        TypeId? declaring = Declaring(declaration.Declaring);
        Bindings = saved;
        int fieldStart = destination.Fields.Count;
        destination.Fields.AddRange(fields);
        IdRange attributes = CopyAttributes(declaration.Attributes);

        destination.Structs[created.Index] = declaration with
        {
            Key = destination.Intern(name),
            Name = destination.Intern(name),
            Origin = Origin(declaration.Origin),
            Fields = new IdRange(fieldStart, fields.Count),
            Attributes = attributes,
            Namespace = Scope(declaration.Namespace),
            TypeParams = IdRange.Empty,
            ExportName = StringId.None,
            Declaring = declaring,
        };
        return created;
    }

    private TypeId? Declaring(TypeId? declaring) => declaring is { IsNone: false } outer ? Type(outer) : null;

    public StructId? Origin(StructId mapped)
    {
        if (Instances.TryGetValue(mapped, out (StructId Source, IReadOnlyList<TypeId> Arguments) instance))
        {
            return instance.Source;
        }

        foreach ((int original, StructId created) in _structs)
        {
            if (created == mapped)
            {
                return new StructId(original);
            }
        }

        return null;
    }

    public IdRange CopyAttributes(IdRange attributes)
    {
        var copied = new List<(string Name, TypeId Type, IReadOnlyList<(string? Name, ConstId Value)> Arguments)>();
        for (int i = 0; i < attributes.Count; i++)
        {
            AttributeNode attribute = source.Attributes[attributes.Start + i];
            var arguments = new List<(string? Name, ConstId Value)>();
            for (int j = 0; j < attribute.Args.Count; j++)
            {
                AttributeArg argument = source.AttributeArgs[attribute.Args.Start + j];
                arguments.Add((argument.Name.IsNone ? null : source.Text(argument.Name), Constant(argument.Value)));
            }

            copied.Add((source.Text(attribute.Name), Type(attribute.Type), arguments));
        }

        return new ModuleBuilder(destination).AddAttributes(copied);
    }

    public StructId Struct(StructId id)
    {
        if (_structs.TryGetValue(id.Index, out StructId existing))
        {
            return existing;
        }

        StructDecl declaration = source.Structs[id.Index];
        var created = new StructId(destination.Structs.Count);
        destination.Structs.Add(declaration with { Key = String(declaration.Key), Name = String(declaration.Name) });
        destination.StructsByKey.Add(source.Text(declaration.Key), created);
        _structs.Add(id.Index, created);

        var fields = new List<FieldDecl>();
        for (int i = 0; i < declaration.Fields.Count; i++)
        {
            FieldDecl field = source.Fields[declaration.Fields.Start + i];
            fields.Add(field with { Name = String(field.Name), Type = Type(field.Type), Attributes = CopyAttributes(field.Attributes) });
        }

        int fieldStart = destination.Fields.Count;
        destination.Fields.AddRange(fields);
        IdRange attributes = CopyAttributes(declaration.Attributes);

        destination.Structs[created.Index] = declaration with
        {
            Key = String(declaration.Key),
            Name = String(declaration.Name),
            Origin = Origin(declaration.Origin),
            Fields = new IdRange(fieldStart, fields.Count),
            Attributes = attributes,
            Namespace = Scope(declaration.Namespace),
            ExportName = String(declaration.ExportName),
            TypeParams = CopyTypeParams(declaration.TypeParams),
        };
        destination.Structs[created.Index] = destination.Structs[created.Index] with { Declaring = Declaring(declaration.Declaring) };
        return created;
    }

    private IdRange CopyTypeParams(IdRange parameters)
    {
        int start = destination.TypeParams.Count;
        for (int i = 0; i < parameters.Count; i++)
        {
            destination.TypeParams.Add(String(source.TypeParams[parameters.Start + i]));
        }

        return new IdRange(start, parameters.Count);
    }

    private InterfaceId InterfaceInstance(TypeId sourceType, IReadOnlyList<TypeId> typeArguments)
    {
        InterfaceDecl declaration = source.Interfaces[source.Types[sourceType.Index].A];
        string name = source.Text(declaration.Key) + (typeArguments.Count == 0
            ? string.Empty
            : "<" + string.Join(", ", typeArguments.Select(argument => IrPrinter.TypeText(destination, argument))) + ">");
        if (destination.InterfacesByKey.TryGetValue(name, out InterfaceId existing))
        {
            return existing;
        }

        var builder = new ModuleBuilder(destination);
        InterfaceId created = builder.DeclareInterface(name, name, declaration.Span, []);
        InterfaceInstances.Add(created, (new InterfaceId(source.Types[sourceType.Index].A), typeArguments));
        var declared = new Dictionary<int, TypeId>();
        for (int i = 0; i < declaration.TypeParams.Count; i++)
        {
            declared[source.TypeParams[declaration.TypeParams.Start + i].Index] = typeArguments[i];
        }

        Dictionary<int, TypeId>? before = Bindings;
        Bindings = declared;
        builder.DefineInterfaceBases(created, [.. Enumerable.Range(declaration.Bases.Start, declaration.Bases.Count).Select(index => Type(source.InterfaceBases[index]))]);
        var methods = new List<InterfaceMethod>();
        for (int i = 0; i < declaration.Methods.Count; i++)
        {
            InterfaceMethod method = source.InterfaceMethods[declaration.Methods.Start + i];
            methods.Add(new InterfaceMethod(String(method.Name), method.IsStatic, Sig(method.Sig), FunctionId.None));
        }

        Bindings = before;
        builder.DefineInterfaceMethods(created, methods);
        destination.Interfaces[created.Index] = destination.Interfaces[created.Index] with { Namespace = Scope(declaration.Namespace), Partial = declaration.Partial, Thin = declaration.Thin };
        destination.Interfaces[created.Index] = destination.Interfaces[created.Index] with { Declaring = Declaring(declaration.Declaring) };
        return created;
    }

    public SigId Sig(SigId id)
    {
        SigNode node = source.Sigs[id.Index];
        int[] items = source.TypeLists[node.Params.Index];
        int[] mapped = new int[items.Length];
        for (int i = 0; i < items.Length; i++)
        {
            var parameter = SigParam.Decode(items[i]);
            mapped[i] = new SigParam(Type(parameter.Type), parameter.Mode).Encode();
        }

        return destination.Sig(new SigNode(node.Conv, destination.TypeList(mapped), Type(node.Return), node.ReturnMode, node.Variadic));
    }

    public ConstId Constant(ConstId id)
    {
        ConstNode node = source.Constants[id.Index];
        if (node.Kind == ConstKind.Int && source.Types[node.Type.Index].Kind == TypeKind.Param)
        {
            return Zeros.Of(destination, Type(node.Type));
        }

        BytesId bytes = node.Bytes.IsNone ? node.Bytes : destination.InternBytes(source.Bytes[node.Bytes.Index]);
        TypeListId items = node.Items;
        if (!items.IsNone)
        {
            int[] original = source.TypeLists[items.Index];
            int[] mapped = new int[original.Length];
            for (int i = 0; i < original.Length; i++)
            {
                mapped[i] = Constant(new ConstId(original[i])).Index;
            }

            items = destination.TypeList(mapped);
        }

        Int128 value = node.Kind switch
        {
            ConstKind.Error => destination.Intern(source.Strings[(int)node.Value]).Index,
            ConstKind.Type => Type(new TypeId((int)node.Value)).Index,
            ConstKind.Dyn => ImplOf!((int)node.Value),
            ConstKind.Function => FunctionOf!((int)node.Value),
            ConstKind.Address => GlobalOf!((int)node.Value),
            _ => node.Value,
        };
        return destination.Constant(node with { Type = Type(node.Type), Value = value, Bytes = bytes, Items = items });
    }

    public Origin Origin(Origin origin) =>
        origin with { Language = String(origin.Language), Library = String(origin.Library), CName = String(origin.CName) };
}
