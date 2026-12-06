namespace CDelta.Ir;

/// <summary>
/// Copies declarations of one module into another by C name, remapping every id and keeping the
/// declaration as the source module holds it. Each declaration is copied once.
/// </summary>
public sealed class DeclarationCopier
{
    private readonly Module _source;
    private readonly Module _destination;
    private readonly string _package;
    private readonly Action<FunctionId> _functionAdded;
    private readonly Dictionary<int, StructId> _structs = [];
    private readonly Dictionary<int, EnumId> _enums = [];
    private readonly Dictionary<int, OpaqueId> _opaques = [];
    private readonly Dictionary<int, FunctionId> _functions = [];
    private readonly Dictionary<int, GlobalId> _globals = [];
    private readonly Dictionary<string, StructId> _structNames = [];
    private readonly Dictionary<string, EnumId> _enumNames = [];
    private readonly Dictionary<string, OpaqueId> _opaqueNames = [];

    public DeclarationCopier(Module source, Module destination, string package, Action<FunctionId> functionAdded)
    {
        _source = source;
        _destination = destination;
        _package = package;
        _functionAdded = functionAdded;
        foreach ((string key, StructId id) in source.StructsByKey)
        {
            _structNames.TryAdd(CNameOf(source.Structs[id.Index].Origin, key), id);
        }

        foreach ((string key, EnumId id) in source.EnumsByKey)
        {
            _enumNames.TryAdd(CNameOf(source.Enums[id.Index].Origin, key), id);
        }

        foreach ((string key, OpaqueId id) in source.OpaquesByKey)
        {
            _opaqueNames.TryAdd(CNameOf(source.Opaques[id.Index].Origin, key), id);
        }
    }

    /// <summary>The index of the import the copied declarations are attributed to.</summary>
    public int ImportId { get; set; }

    public StructId? StructNamed(string cName) => _structNames.TryGetValue(cName, out StructId id) ? Struct(id) : null;

    public EnumId? EnumNamed(string cName) => _enumNames.TryGetValue(cName, out EnumId id) ? Enum(id) : null;

    public OpaqueId? OpaqueNamed(string cName) => _opaqueNames.TryGetValue(cName, out OpaqueId id) ? Opaque(id) : null;

    public FunctionId? FunctionNamed(string cName) => _source.FunctionsByKey.TryGetValue(cName, out FunctionId id) ? Function(id) : null;

    public GlobalId? GlobalNamed(string cName) => _source.GlobalsByKey.TryGetValue(cName, out GlobalId id) ? Global(id) : null;

    private string CNameOf(Origin origin, string key) => origin.CName.IsNone || _source.Text(origin.CName).Length == 0 ? key : _source.Text(origin.CName);

    private string Key(StringId key) => _package.Length == 0 ? _source.Text(key) : Module.Qualify(_package, _source.Text(key));

    private StringId String(StringId id) => id.IsNone ? id : _destination.Intern(_source.Text(id));

    private Origin Origin(Origin origin, string key)
    {
        string cName = CNameOf(origin, key);
        return origin with
        {
            Language = String(origin.Language),
            Library = String(origin.Library),
            CName = _destination.Intern(cName),
            ImportId = origin.Kind == OriginKind.CHeader ? ImportId : origin.ImportId,
        };
    }

    public TypeId Type(TypeId id)
    {
        if (id.IsNone)
        {
            return id;
        }

        TypeNode node = _source.Types[id.Index];
        return node.Kind switch
        {
            TypeKind.Ptr or TypeKind.Array or TypeKind.Slice or TypeKind.Optional => _destination.Type(node with { A = Type(new TypeId(node.A)).Index }),
            TypeKind.Fn or TypeKind.Closure => _destination.Type(node with { A = Sig(new SigId(node.A)).Index }),
            TypeKind.Struct => _destination.Type(node with { A = Struct(new StructId(node.A)).Index }),
            TypeKind.Enum => _destination.Type(node with { A = Enum(new EnumId(node.A)).Index }),
            TypeKind.Opaque => _destination.Type(node with { A = Opaque(new OpaqueId(node.A)).Index }),
            _ => _destination.Type(node),
        };
    }

    public SigId Sig(SigId id)
    {
        SigNode node = _source.Sigs[id.Index];
        int[] items = _source.TypeLists[node.Params.Index];
        int[] mapped = new int[items.Length];
        for (int i = 0; i < items.Length; i++)
        {
            var parameter = SigParam.Decode(items[i]);
            mapped[i] = new SigParam(Type(parameter.Type), parameter.Mode).Encode();
        }

        return _destination.Sig(new SigNode(node.Conv, _destination.TypeList(mapped), Type(node.Return), node.ReturnMode, node.Variadic));
    }

    public ConstId Constant(ConstId id)
    {
        if (id.IsNone)
        {
            return id;
        }

        ConstNode node = _source.Constants[id.Index];
        BytesId bytes = node.Bytes.IsNone ? node.Bytes : _destination.InternBytes(_source.Bytes[node.Bytes.Index]);
        TypeListId items = node.Items;
        if (!items.IsNone)
        {
            int[] original = _source.TypeLists[items.Index];
            int[] mapped = new int[original.Length];
            for (int i = 0; i < original.Length; i++)
            {
                mapped[i] = Constant(new ConstId(original[i])).Index;
            }

            items = _destination.TypeList(mapped);
        }

        Int128 value = node.Kind switch
        {
            ConstKind.Error => _destination.Intern(_source.Strings[(int)node.Value]).Index,
            ConstKind.Type => Type(new TypeId((int)node.Value)).Index,
            ConstKind.Function => Function(new FunctionId((int)node.Value)).Index,
            ConstKind.Address => Global(new GlobalId((int)node.Value)).Index,
            _ => node.Value,
        };
        return _destination.Constant(node with { Type = Type(node.Type), Value = value, Bytes = bytes, Items = items });
    }

    public IdRange Attributes(IdRange attributes)
    {
        var copied = new List<AttributeNode>();
        var arguments = new List<List<AttributeArg>>();
        for (int i = 0; i < attributes.Count; i++)
        {
            AttributeNode attribute = _source.Attributes[attributes.Start + i];
            var list = new List<AttributeArg>();
            for (int j = 0; j < attribute.Args.Count; j++)
            {
                AttributeArg argument = _source.AttributeArgs[attribute.Args.Start + j];
                list.Add(new AttributeArg(String(argument.Name), Constant(argument.Value)));
            }

            copied.Add(attribute with { Name = String(attribute.Name), Type = Type(attribute.Type) });
            arguments.Add(list);
        }

        int start = _destination.Attributes.Count;
        for (int i = 0; i < copied.Count; i++)
        {
            int argumentStart = _destination.AttributeArgs.Count;
            _destination.AttributeArgs.AddRange(arguments[i]);
            _destination.Attributes.Add(copied[i] with { Args = new IdRange(argumentStart, arguments[i].Count) });
        }

        return new IdRange(start, copied.Count);
    }

    public StructId Struct(StructId id)
    {
        if (_structs.TryGetValue(id.Index, out StructId existing))
        {
            return existing;
        }

        StructDecl declaration = _source.Structs[id.Index];
        string key = Key(declaration.Key);
        if (_destination.StructsByKey.TryGetValue(key, out StructId present))
        {
            _structs.Add(id.Index, present);
            return present;
        }

        var created = new StructId(_destination.Structs.Count);
        _destination.Structs.Add(declaration);
        _destination.StructsByKey.Add(key, created);
        _structs.Add(id.Index, created);
        var fields = new List<FieldDecl>();
        for (int i = 0; i < declaration.Fields.Count; i++)
        {
            FieldDecl field = _source.Fields[declaration.Fields.Start + i];
            fields.Add(field with { Name = String(field.Name), Type = Type(field.Type), Attributes = Attributes(field.Attributes), Span = null });
        }

        int fieldStart = _destination.Fields.Count;
        _destination.Fields.AddRange(fields);
        _destination.Structs[created.Index] = declaration with
        {
            Key = _destination.Intern(key),
            Name = _destination.Intern(key),
            Span = SourceSpan.None,
            Origin = Origin(declaration.Origin, _source.Text(declaration.Key)),
            Fields = new IdRange(fieldStart, fields.Count),
            Attributes = Attributes(declaration.Attributes),
            Namespace = null,
            ExportName = StringId.None,
            Declaring = null,
        };
        return created;
    }

    public EnumId Enum(EnumId id)
    {
        if (_enums.TryGetValue(id.Index, out EnumId existing))
        {
            return existing;
        }

        EnumDecl declaration = _source.Enums[id.Index];
        string key = Key(declaration.Key);
        if (_destination.EnumsByKey.TryGetValue(key, out EnumId present))
        {
            _enums.Add(id.Index, present);
            return present;
        }

        var members = new List<(string Name, Int128 Value)>();
        for (int i = 0; i < declaration.Members.Count; i++)
        {
            EnumMember member = _source.EnumMembers[declaration.Members.Start + i];
            members.Add((_source.Text(member.Name), member.Value));
        }

        var builder = new ModuleBuilder(_destination);
        EnumId created = builder.DeclareEnum(
            key,
            key,
            SourceSpan.None,
            Origin(declaration.Origin, _source.Text(declaration.Key)),
            Type(declaration.Underlying),
            declaration.Exhaustive,
            members);
        _enums.Add(id.Index, created);
        IdRange copies = _destination.Enums[created.Index].Members;
        for (int i = 0; i < copies.Count; i++)
        {
            IdRange memberAttributes = Attributes(_source.EnumMembers[declaration.Members.Start + i].Attributes);
            _destination.EnumMembers[copies.Start + i] = _destination.EnumMembers[copies.Start + i] with { Attributes = memberAttributes };
        }

        _destination.Enums[created.Index] = _destination.Enums[created.Index] with { Attributes = Attributes(declaration.Attributes) };
        return created;
    }

    public OpaqueId Opaque(OpaqueId id)
    {
        if (_opaques.TryGetValue(id.Index, out OpaqueId existing))
        {
            return existing;
        }

        OpaqueDecl declaration = _source.Opaques[id.Index];
        string key = Key(declaration.Key);
        if (_destination.OpaquesByKey.TryGetValue(key, out OpaqueId present))
        {
            _opaques.Add(id.Index, present);
            return present;
        }

        OpaqueId created = new ModuleBuilder(_destination).DeclareOpaque(key, key, SourceSpan.None, Origin(declaration.Origin, _source.Text(declaration.Key)));
        _opaques.Add(id.Index, created);
        _destination.Opaques[created.Index] = _destination.Opaques[created.Index] with { Attributes = Attributes(declaration.Attributes) };
        return created;
    }

    public FunctionId Function(FunctionId id)
    {
        if (_functions.TryGetValue(id.Index, out FunctionId existing))
        {
            return existing;
        }

        FunctionDecl declaration = _source.Functions[id.Index];
        string key = Key(declaration.Key);
        if (_destination.FunctionsByKey.TryGetValue(key, out FunctionId present))
        {
            _functions.Add(id.Index, present);
            return present;
        }

        var created = new FunctionId(_destination.Functions.Count);
        _destination.Functions.Add(declaration);
        _destination.Bodies.Add(null);
        _destination.FunctionsByKey.Add(key, created);
        _functions.Add(id.Index, created);
        _functionAdded(created);
        var parameters = new List<ParamDecl>();
        for (int i = 0; i < declaration.Params.Count; i++)
        {
            ParamDecl parameter = _source.Params[declaration.Params.Start + i];
            parameters.Add(parameter with { Name = String(parameter.Name), Type = Type(parameter.Type), Attributes = Attributes(parameter.Attributes) });
        }

        int parameterStart = _destination.Params.Count;
        _destination.Params.AddRange(parameters);
        _destination.Functions[created.Index] = declaration with
        {
            Key = _destination.Intern(key),
            Name = _destination.Intern(key),
            Span = SourceSpan.None,
            Origin = Origin(declaration.Origin, _source.Text(declaration.Key)),
            Attributes = Attributes(declaration.Attributes),
            Params = new IdRange(parameterStart, parameters.Count),
            Return = Type(declaration.Return),
            ExportName = String(declaration.ExportName),
            Section = String(declaration.Section),
            TypeParams = IdRange.Empty,
        };
        return created;
    }

    public GlobalId Global(GlobalId id)
    {
        if (_globals.TryGetValue(id.Index, out GlobalId existing))
        {
            return existing;
        }

        GlobalDecl declaration = _source.Globals[id.Index];
        string key = Key(declaration.Key);
        if (_destination.GlobalsByKey.TryGetValue(key, out GlobalId present))
        {
            _globals.Add(id.Index, present);
            return present;
        }

        var created = new GlobalId(_destination.Globals.Count);
        _destination.Globals.Add(declaration);
        _destination.GlobalsByKey.Add(key, created);
        _globals.Add(id.Index, created);
        _destination.Globals[created.Index] = declaration with
        {
            Key = _destination.Intern(key),
            Name = _destination.Intern(key),
            Span = SourceSpan.None,
            Origin = Origin(declaration.Origin, _source.Text(declaration.Key)),
            Attributes = Attributes(declaration.Attributes),
            Type = Type(declaration.Type),
            Initializer = Constant(declaration.Initializer),
            ExportName = String(declaration.ExportName),
            Section = String(declaration.Section),
            ComptimeInitializer = null,
            TypeParams = IdRange.Empty,
        };
        return created;
    }
}
