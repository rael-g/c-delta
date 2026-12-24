namespace CDelta.Ir;

internal sealed class ModuleParser
{
    private readonly string[] _lines;
    private readonly List<int> _sourceLines = [];
    private readonly List<(IdRange Range, List<PendingAttribute> Attributes)> _pendingAttributes = [];
    private Module _module = null!;
    private ModuleBuilder _builder = null!;
    private TypeParser _types = null!;
    private readonly List<(int Index, string Function, int Line)> _pendingDefaults = [];
    private readonly List<(IrCursor Cursor, Action<TypeId> Assign)> _pendingDeclaring = [];
    private readonly List<(GlobalId Global, string Function, int Line)> _pendingInitializers = [];

    private readonly Func<string, Target?>? _targets;

    public ModuleParser(string text, Func<string, Target?>? targets)
    {
        _lines = text.Split('\n');
        _targets = targets;
    }

    public Module Run()
    {
        ParseHeader();
        _types = new TypeParser(_module, _builder);
        var items = new List<(int Start, int End, List<PendingAttribute> Attributes)>();
        var pending = new List<PendingAttribute>();
        int i = 1;
        while (i < _lines.Length)
        {
            string line = _lines[i];
            if (line.Length == 0)
            {
                i++;
                continue;
            }

            if (line.StartsWith("source ", StringComparison.Ordinal))
            {
                ParseSource(line, i);
                i++;
                continue;
            }

            if (line.StartsWith("package ", StringComparison.Ordinal))
            {
                ParsePackage(line, i);
                i++;
                continue;
            }

            if (line.StartsWith("error ", StringComparison.Ordinal))
            {
                var errorCursor = new IrCursor(line, i + 1);
                errorCursor.ExpectWord("error");
                string errorName = errorCursor.ReadWord();
                errorCursor.Expect('=');
                _module.ErrorNames[errorName] = errorCursor.ReadInt();
                i++;
                continue;
            }

            if (line.StartsWith("#[", StringComparison.Ordinal))
            {
                pending.Add(ReadAttribute(line, i + 1));
                i++;
                continue;
            }

            int end = i;
            if (line.TrimEnd().EndsWith('{'))
            {
                while (end < _lines.Length && _lines[end] != "}")
                {
                    end++;
                }
            }

            items.Add((i, end, pending));
            pending = [];
            i = end + 1;
        }

        DeclareShells(items);
        foreach ((int start, int end, List<PendingAttribute> attributes) in items)
        {
            string kind = FirstWord(_lines[start]);
            if (kind == "struct")
            {
                DefineStruct(start, end);
            }
            else if (kind == "interface")
            {
                DefineInterface(start, end);
            }
            else if (kind == "union")
            {
                DefineUnion(start, end);
            }
        }

        foreach ((IrCursor declaring, Action<TypeId> assign) in _pendingDeclaring)
        {
            assign(_types.ParseType(declaring));
        }

        foreach ((int start, _, _) in items.Where(item => FirstWord(_lines[item.Start]) == "impl"))
        {
            var header = new IrCursor(_lines[start], start + 1);
            header.ExpectWord("impl");
            string key = header.ReadReference();
            header.Expect('=');
            _types.Impls.Add(key, (_types.Impls.Count, _types.ParseType(header)));
        }

        foreach ((int start, int end, List<PendingAttribute> attributes) in items)
        {
            if (FirstWord(_lines[start]) == "global")
            {
                DeclareGlobal(start, attributes);
            }
        }

        var bodies = new List<(FunctionId Id, int Start, int End)>();
        foreach ((int start, int end, List<PendingAttribute> attributes) in items)
        {
            if (FirstWord(_lines[start]) == "fn")
            {
                bodies.Add((DeclareFunction(start, attributes), start, end));
            }
        }

        CompleteAttributes();
        _types.ResolveAddresses();
        foreach ((GlobalId global, string functionKey, int line) in _pendingInitializers)
        {
            if (!_module.FunctionsByKey.TryGetValue(functionKey, out FunctionId function))
            {
                throw new IrParseException("unknown function " + functionKey, line);
            }

            _module.Globals[global.Index] = _module.Globals[global.Index] with { ComptimeInitializer = function };
        }

        foreach ((int index, string functionKey, int line) in _pendingDefaults)
        {
            if (!_module.FunctionsByKey.TryGetValue(functionKey, out FunctionId function))
            {
                throw new IrParseException("unknown function " + functionKey, line);
            }

            _module.InterfaceMethods[index] = _module.InterfaceMethods[index] with { Default = function };
        }

        foreach ((int start, int end, List<PendingAttribute> attributes) in items)
        {
            if (FirstWord(_lines[start]) == "impl")
            {
                DeclareImpl(start, end);
            }
        }

        foreach ((FunctionId id, int start, int end) in bodies)
        {
            if (end > start)
            {
                Body body = new BodyParser(_module, _types, _lines, start + 1, end).Run();
                _builder.SetBody(id, body);
            }
        }

        return _module;
    }

    private static string FirstWord(string line)
    {
        int space = line.IndexOf(' ');
        return space < 0 ? line : line[..space];
    }

    private void ParseHeader()
    {
        var cursor = new IrCursor(_lines[0], 1);
        cursor.ExpectWord("module");
        string name = cursor.ReadReference();
        cursor.ExpectWord("stage");
        string stage = cursor.ReadWord();
        _module = new Module(name)
        {
            Stage = stage switch
            {
                "lowered" => ModuleStage.Lowered,
                "instantiated" => ModuleStage.Instantiated,
                "final" => ModuleStage.Final,
                _ => throw cursor.Error("unknown stage"),
            },
        };
        _builder = new ModuleBuilder(_module);
        if (cursor.TryWord("target"))
        {
            string triple = cursor.ReadToken();
            _module.Target = _targets?.Invoke(triple) ?? TargetFor(triple, cursor);
        }
    }

    private static Target TargetFor(string triple, IrCursor cursor) => new(triple, 0, 0, TypeKind.I32, true, true, true, BitFieldRules.SysV);

    private void ParseSource(string line, int index)
    {
        var cursor = new IrCursor(line, index + 1);
        cursor.ExpectWord("source");
        cursor.ReadInt();
        string full = cursor.ReadString();
        string display = cursor.ReadString();
        _builder.AddSource(full, display);
    }

    private sealed record PendingAttribute(string Name, IrCursor Rest);

    private static PendingAttribute ReadAttribute(string line, int number)
    {
        var cursor = new IrCursor(line.TrimStart(), number);
        cursor.ExpectText("#[");
        return new PendingAttribute(cursor.ReadReference(), cursor);
    }

    private void CompleteAttributes()
    {
        foreach ((IdRange range, List<PendingAttribute> attributes) in _pendingAttributes)
        {
            for (int i = 0; i < attributes.Count; i++)
            {
                (TypeId type, List<(string? Name, ConstId Value)> arguments) = ReadAttributeTail(attributes[i].Rest);
                _module.Attributes[range.Start + i] = _module.Attributes[range.Start + i] with { Type = type };
                if (arguments.Count > 0)
                {
                    _builder.SetAttributeArguments(range, i, arguments);
                }
            }
        }
    }

    private (TypeId Type, List<(string? Name, ConstId Value)> Arguments) ReadAttributeTail(IrCursor cursor)
    {
        TypeId type = cursor.TryChar(':') ? _types.ParseType(cursor) : TypeId.None;
        var arguments = new List<(string? Name, ConstId Value)>();
        if (cursor.TryChar('(') && !cursor.TryChar(')'))
        {
            do
            {
                string? argumentName = cursor.TryNamedArgument();
                arguments.Add((argumentName, _types.ParseConstant(cursor)));
            }
            while (cursor.TryChar(','));
            cursor.Expect(')');
        }

        cursor.Expect(']');
        return (type, arguments);
    }

    private IdRange ReadInlineAttributes(IrCursor cursor)
    {
        var attributes = new List<(string Name, TypeId Type, IReadOnlyList<(string? Name, ConstId Value)> Arguments)>();
        while (cursor.TryText("#["))
        {
            string name = cursor.ReadReference();
            (TypeId type, List<(string? Name, ConstId Value)> arguments) = ReadAttributeTail(cursor);
            attributes.Add((name, type, arguments));
        }

        return attributes.Count == 0 ? IdRange.Empty : _builder.AddAttributes(attributes);
    }

    private IdRange Defer(IdRange range, List<PendingAttribute> attributes)
    {
        _pendingAttributes.Add((range, attributes));
        return range;
    }

    private IdRange Named(List<PendingAttribute> attributes) =>
        Defer(_builder.AddAttributes([.. attributes.Select(a => (a.Name, TypeId.None, (IReadOnlyList<(string?, ConstId)>)[]))]), attributes);

    private void DeclareShells(List<(int Start, int End, List<PendingAttribute> Attributes)> items)
    {
        foreach ((int start, int end, List<PendingAttribute> attributes) in items)
        {
            string kind = FirstWord(_lines[start]);
            if (kind == "enum")
            {
                DeclareEnum(start, end, attributes);
            }
            else if (kind == "struct")
            {
                DeclareStructShell(start, attributes);
            }
            else if (kind == "opaque")
            {
                DeclareOpaque(start);
            }
            else if (kind == "interface")
            {
                DeclareInterfaceShell(start);
            }
            else if (kind == "union")
            {
                DeclareUnionShell(start);
            }
            else if (kind == "cimport")
            {
                DeclareCImport(start, end);
            }
        }
    }

    private (StringId? Namespace, bool Partial, IrCursor? Declaring) ParseScope(IrCursor cursor)
    {
        StringId? space = cursor.TryWord("namespace") ? _module.Intern(cursor.ReadString()) : null;
        bool partial = cursor.TryWord("partial");
        if (!cursor.TryWord("in"))
        {
            return (space, partial, null);
        }

        IrCursor declaring = cursor.Fork();
        cursor.ReadWord();
        cursor.ReadReference();
        cursor.SkipTypeArguments();
        return (space, partial, declaring);
    }

    private void DeferDeclaring(IrCursor? declaring, Action<TypeId> assign)
    {
        if (declaring is not null)
        {
            _pendingDeclaring.Add((declaring, assign));
        }
    }

    private List<string> ParseTypeParams(IrCursor cursor)
    {
        var typeParams = new List<string>();
        if (cursor.TryChar('<'))
        {
            do
            {
                cursor.ExpectWord("type");
                typeParams.Add(cursor.ReadWord());
            }
            while (cursor.TryChar(','));
            cursor.Expect('>');
        }

        return typeParams;
    }

    private void DeclareUnionShell(int start)
    {
        var cursor = new IrCursor(_lines[start], start + 1);
        cursor.ExpectWord("union");
        string key = cursor.ReadReference();
        string declaredName = cursor.ReadName(key);
        _builder.DeclareUnion(key, declaredName, SourceSpan.None);
    }

    private void DefineUnion(int start, int end)
    {
        var header = new IrCursor(_lines[start], start + 1);
        header.ExpectWord("union");
        string key = header.ReadReference();
        _ = header.ReadName(key);
        UnionId id = _module.UnionsByKey[key];
        (StringId? space, _, IrCursor? declaring) = ParseScope(header);
        DeferDeclaring(declaring, type => _module.Unions[id.Index] = _module.Unions[id.Index] with { Declaring = type });
        header.ExpectWord("of");
        TypeId contract = _types.ParseType(header);
        TypeId tag = TypeId.None;
        int size = UnionDecl.NotComputed;
        int alignment = UnionDecl.NotComputed;
        if (header.TryWord("tag"))
        {
            tag = _types.ParseType(header);
            header.ExpectWord("size");
            size = header.ReadInt();
            header.ExpectWord("align");
            alignment = header.ReadInt();
        }

        var members = new List<TypeId>();
        for (int i = start + 1; i < end; i++)
        {
            var line = new IrCursor(_lines[i], i + 1);
            members.Add(_types.ParseType(line));
            if (line.TryChar('='))
            {
                line.ReadInt();
            }
        }

        _builder.DefineUnionMembers(id, members);
        _module.Unions[id.Index] = _module.Unions[id.Index] with { Interface = contract, Namespace = space, Span = ParseSpan(header), Tag = tag, Size = size, Alignment = alignment };
    }

    private void DeclareInterfaceShell(int start)
    {
        var cursor = new IrCursor(_lines[start], start + 1);
        cursor.ExpectWord("interface");
        string key = cursor.ReadReference();
        string declaredName = cursor.ReadName(key);
        List<string> typeParams = ParseTypeParams(cursor);
        (StringId? space, bool partial, IrCursor? declaring) = ParseScope(cursor);
        bool thin = cursor.TryWord("thin");
        if (cursor.TryWord("extends"))
        {
            while (cursor.Peek != '@')
            {
                cursor.ReadToken();
            }
        }

        InterfaceId id = _builder.DeclareInterface(key, declaredName, ParseSpan(cursor), typeParams);
        _module.Interfaces[id.Index] = _module.Interfaces[id.Index] with { Namespace = space, Partial = partial, Thin = thin };
        DeferDeclaring(declaring, type => _module.Interfaces[id.Index] = _module.Interfaces[id.Index] with { Declaring = type });
    }

    private void DefineInterface(int start, int end)
    {
        var header = new IrCursor(_lines[start], start + 1);
        header.ExpectWord("interface");
        string key = header.ReadReference();
        _ = header.ReadName(key);
        InterfaceId id = _module.InterfacesByKey[key];
        ParseTypeParams(header);
        ParseScope(header);
        header.TryWord("thin");
        if (header.TryWord("extends"))
        {
            var bases = new List<TypeId>();
            do
            {
                bases.Add(_types.ParseType(header));
            }
            while (header.TryChar(','));
            _builder.DefineInterfaceBases(id, bases);
        }

        var methods = new List<InterfaceMethod>();
        for (int i = start + 1; i < end; i++)
        {
            var cursor = new IrCursor(_lines[i], i + 1);
            bool isStatic = cursor.TryWord("static");
            cursor.ExpectWord("fn");
            string name = cursor.ReadWord();
            SigId sig = _types.ParseSig(cursor);
            if (cursor.TryWord("default"))
            {
                _pendingDefaults.Add((methods.Count + _module.InterfaceMethods.Count, cursor.ReadReference(), i + 1));
            }

            methods.Add(new InterfaceMethod(_module.Intern(name), isStatic, sig, FunctionId.None));
        }

        _builder.DefineInterfaceMethods(id, methods);
    }

    private void DeclareImpl(int start, int end)
    {
        var cursor = new IrCursor(_lines[start], start + 1);
        cursor.ExpectWord("impl");
        string key = cursor.ReadReference();
        cursor.Expect('=');
        TypeId type = _types.ParseType(cursor);
        cursor.Expect(':');
        TypeId interfaceType = _types.ParseType(cursor);
        var methods = new List<ImplMethod>();
        for (int i = start + 1; i < end; i++)
        {
            var line = new IrCursor(_lines[i], i + 1);
            string name = line.ReadWord();
            line.Expect('=');
            string functionKey = line.ReadReference();
            if (!_module.FunctionsByKey.TryGetValue(functionKey, out FunctionId function))
            {
                throw line.Error("unknown function " + functionKey);
            }

            TypeListId typeArgs = TypeListId.None;
            if (line.TryChar('<'))
            {
                var args = new List<int>();
                do
                {
                    args.Add(_types.ParseType(line).Index);
                }
                while (line.TryChar(','));
                line.Expect('>');
                typeArgs = _module.TypeList([.. args]);
            }

            methods.Add(new ImplMethod(_module.Intern(name), function, typeArgs));
        }

        _builder.DeclareImpl(key, type, interfaceType, methods);
    }

    private void DeclareOpaque(int start)
    {
        var cursor = new IrCursor(_lines[start], start + 1);
        cursor.ExpectWord("opaque");
        string key = cursor.ReadReference();
        string declaredName = cursor.ReadName(key);
        Origin origin = ParseOrigin(cursor);
        _builder.DeclareOpaque(key, declaredName, ParseSpan(cursor), origin);
    }

    private void DeclareCImport(int start, int end)
    {
        var headers = new List<string>();
        var defines = new List<string>();
        var includes = new List<string>();
        for (int i = start + 1; i < end; i++)
        {
            var cursor = new IrCursor(_lines[i], i + 1);
            string word = cursor.ReadWord();
            string value = cursor.ReadString();
            (word == "header" ? headers : word == "define" ? defines : includes).Add(value);
        }

        _builder.AddCImport(new CImportDecl(headers, defines, includes));
    }

    private void DeclareEnum(int start, int end, List<PendingAttribute> attributes)
    {
        var cursor = new IrCursor(_lines[start], start + 1);
        cursor.ExpectWord("enum");
        string key = cursor.ReadReference();
        string declaredName = cursor.ReadName(key);
        (StringId? space, bool partial, IrCursor? declaring) = ParseScope(cursor);
        cursor.Expect(':');
        TypeId underlying = _types.ParseType(cursor);
        bool exhaustive = cursor.TryWord("exhaustive");
        string? enumExport = null;
        if (cursor.TryWord("export"))
        {
            cursor.Expect('(');
            enumExport = cursor.ReadString();
            cursor.Expect(')');
        }

        Origin origin = ParseOrigin(cursor);
        SourceSpan span = ParseSpan(cursor);
        var members = new List<(string Name, Int128 Value)>();
        var memberAttributes = new List<List<PendingAttribute>>();
        var pending = new List<PendingAttribute>();
        for (int i = start + 1; i < end; i++)
        {
            if (_lines[i].TrimStart().StartsWith("#[", StringComparison.Ordinal))
            {
                pending.Add(ReadAttribute(_lines[i], i + 1));
                continue;
            }

            memberAttributes.Add(pending);
            pending = [];
            var member = new IrCursor(_lines[i], i + 1);
            string name = member.ReadWord();
            member.Expect('=');
            members.Add((name, member.ReadInt128()));
        }

        EnumId enumId = _builder.DeclareEnum(key, declaredName, span, origin, underlying, exhaustive, members);
        IdRange declared = _module.Enums[enumId.Index].Members;
        for (int i = 0; i < declared.Count; i++)
        {
            _module.EnumMembers[declared.Start + i] = _module.EnumMembers[declared.Start + i] with { Attributes = Named(memberAttributes[i]) };
        }
        if (enumExport is not null)
        {
            _module.Enums[enumId.Index] = _module.Enums[enumId.Index] with { ExportName = _module.Intern(enumExport) };
        }

        IdRange range = Named(attributes);

        _module.Enums[enumId.Index] = _module.Enums[enumId.Index] with { Attributes = range, Namespace = space, Partial = partial };
        DeferDeclaring(declaring, type => _module.Enums[enumId.Index] = _module.Enums[enumId.Index] with { Declaring = type });
    }

    private void DeclareStructShell(int start, List<PendingAttribute> attributes)
    {
        var cursor = new IrCursor(_lines[start], start + 1);
        cursor.ExpectWord("struct");
        string key = cursor.ReadReference();
        string declaredName = cursor.ReadName(key);
        var typeParams = new List<string>();
        if (cursor.TryChar('<'))
        {
            do
            {
                cursor.ExpectWord("type");
                typeParams.Add(cursor.ReadWord());
            }
            while (cursor.TryChar(','));
            cursor.Expect('>');
        }

        (StringId? space, bool partial, IrCursor? declaring) = ParseScope(cursor);
        cursor.ExpectWord("layout");
        string layoutWord = cursor.ReadWord();
        int pack = 0;
        StructLayoutKind layout;
        switch (layoutWord)
        {
            case "c":
                layout = StructLayoutKind.C;
                break;
            case "c.packed":
                layout = StructLayoutKind.Packed;
                cursor.Expect('(');
                pack = cursor.ReadInt();
                cursor.Expect(')');
                break;
            case "auto":
                layout = StructLayoutKind.Auto;
                break;
            default:
                layout = StructLayoutKind.Explicit;
                break;
        }

        int size = StructDecl.NotComputed;
        int align = StructDecl.NotComputed;
        if (cursor.TryWord("size"))
        {
            size = cursor.ReadInt();
            cursor.ExpectWord("align");
            align = cursor.ReadInt();
        }

        int minSize = cursor.TryWord("minsize") ? cursor.ReadInt() : 0;
        int minAlign = cursor.TryWord("minalign") ? cursor.ReadInt() : 0;
        string? structExport = null;
        if (cursor.TryWord("export"))
        {
            cursor.Expect('(');
            structExport = cursor.ReadString();
            cursor.Expect(')');
        }

        Origin origin = ParseOrigin(cursor);
        SourceSpan span = ParseSpan(cursor);
        StructId id = _builder.BeginStruct(key, declaredName, span, origin, layout, pack, minSize, [.. attributes.Select(a => a.Name)]);
        Defer(_module.Structs[id.Index].Attributes, attributes);
        _module.Structs[id.Index] = _module.Structs[id.Index] with
        {
            Size = size,
            Alignment = align,
            Namespace = space,
            Partial = partial,
            MinAlign = minAlign,
            ExportName = structExport is null ? StringId.None : _module.Intern(structExport),
        };
        _builder.SetStructTypeParams(id, typeParams);
        DeferDeclaring(declaring, type => _module.Structs[id.Index] = _module.Structs[id.Index] with { Declaring = type });
    }

    private void DefineStruct(int start, int end)
    {
        var header = new IrCursor(_lines[start], start + 1);
        header.ExpectWord("struct");
        StructId id = _module.StructsByKey[header.ReadReference()];
        var fields = new List<FieldDecl>();
        var attributes = new List<PendingAttribute>();
        for (int i = start + 1; i < end; i++)
        {
            if (_lines[i].TrimStart().StartsWith("#[", StringComparison.Ordinal))
            {
                attributes.Add(ReadAttribute(_lines[i], i + 1));
                continue;
            }

            var cursor = new IrCursor(_lines[i], i + 1);
            string name = cursor.ReadWord();
            cursor.Expect(':');
            TypeId type = _types.ParseType(cursor);
            int fieldAlign = cursor.TryWord("align") ? cursor.ReadInt() : 0;
            int bits = FieldDecl.NoBits;
            int bitOffset = FieldDecl.NoBitOffset;
            int offset = FieldDecl.NoOffset;
            if (cursor.TryWord("bits"))
            {
                bits = cursor.ReadInt();
                if (cursor.TryWord("at"))
                {
                    bitOffset = cursor.ReadInt();
                    offset = bitOffset / 8;
                }
            }

            SourceSpan? placed = null;
            while (cursor.TryChar('@'))
            {
                int first = cursor.ReadInt();
                if (!cursor.TryChar(':'))
                {
                    offset = first;
                    continue;
                }

                int line = cursor.ReadInt();
                cursor.Expect(':');
                placed = new SourceSpan(new SourceId(first - 1), line, cursor.ReadInt());
            }

            fields.Add(new FieldDecl(_module.Intern(name), type, Named(attributes), bits, offset, bitOffset, fieldAlign, placed));
            attributes = [];
        }

        _builder.DefineFields(id, fields);
    }

    private void DeclareGlobal(int start, List<PendingAttribute> attributes)
    {
        var cursor = new IrCursor(_lines[start], start + 1);
        cursor.ExpectWord("global");
        string key = cursor.ReadReference();
        string declaredName = cursor.ReadName(key);
        List<string> typeParams = ParseTypeParams(cursor);
        cursor.Expect(':');
        TypeId type = _types.ParseType(cursor);
        bool mutable = false;
        bool threadLocal = false;
        LinkageKind linkage = LinkageKind.Internal;
        string? exportName = null;
        string? section = null;
        int alignment = 0;
        bool globalWeak = false;
        while (true)
        {
            if (cursor.TryWord("mutable"))
            {
                mutable = true;
            }
            else if (cursor.TryWord("threadlocal"))
            {
                threadLocal = true;
            }
            else if (cursor.TryWord("extern"))
            {
                linkage = LinkageKind.Extern;
            }
            else if (cursor.TryWord("export"))
            {
                linkage = LinkageKind.Export;
                cursor.Expect('(');
                exportName = cursor.ReadString();
                cursor.Expect(')');
                globalWeak = cursor.TryWord("weak");
            }
            else if (cursor.TryWord("section"))
            {
                section = cursor.ReadString();
            }
            else if (cursor.TryWord("align"))
            {
                alignment = cursor.ReadInt();
            }
            else
            {
                break;
            }
        }

        ConstId initializer = ConstId.None;
        string? comptime = null;
        if (cursor.TryChar('='))
        {
            if (cursor.TryWord("comptime"))
            {
                comptime = cursor.ReadReference();
                if (cursor.TryChar('<'))
                {
                    do
                    {
                        _types.ParseType(cursor);
                    }
                    while (cursor.TryChar(','));
                    cursor.Expect('>');
                }
            }
            else
            {
                initializer = _types.ParseConstant(cursor);
            }
        }

        Origin origin = ParseOrigin(cursor);
        SourceSpan span = ParseSpan(cursor);
        GlobalId id = _builder.DeclareGlobal(key, declaredName, span, origin, type, mutable, threadLocal, initializer, linkage, exportName);
        _builder.SetTypeParams(id, typeParams);
        _module.Globals[id.Index] = _module.Globals[id.Index] with
        {
            Attributes = Named(attributes),
            Section = section is null ? StringId.None : _module.Intern(section),
            Alignment = alignment,
            ExportWeak = globalWeak,
        };
        if (comptime is not null)
        {
            _pendingInitializers.Add((id, comptime, start + 1));
        }
    }

    private FunctionId DeclareFunction(int start, List<PendingAttribute> attributes)
    {
        var cursor = new IrCursor(_lines[start], start + 1);
        cursor.ExpectWord("fn");
        string key = cursor.ReadReference();
        string declaredName = cursor.ReadName(key);
        var typeParams = new List<string>();
        if (cursor.TryChar('<'))
        {
            do
            {
                cursor.ExpectWord("type");
                typeParams.Add(cursor.ReadWord());
            }
            while (cursor.TryChar(','));
            cursor.Expect('>');
        }

        cursor.Expect('(');
        var parameters = new List<ParamDecl>();
        bool variadic = false;
        while (!cursor.TryChar(')'))
        {
            if (parameters.Count > 0 || variadic)
            {
                cursor.Expect(',');
            }

            if (cursor.TryText("..."))
            {
                variadic = true;
                continue;
            }

            IdRange parameterAttributes = ReadInlineAttributes(cursor);
            string name = cursor.ReadWord();
            cursor.Expect(':');
            bool comptime = cursor.TryWord("comptime");
            bool noAlias = cursor.TryWord("noalias");
            ParamMode mode = _types.ParseMode(cursor);
            parameters.Add(new ParamDecl(_module.Intern(name), _types.ParseType(cursor), mode, noAlias, comptime, parameterAttributes));
        }

        cursor.ExpectText("->");
        ParamMode returnMode = _types.ParseMode(cursor);
        TypeId result = _types.ParseType(cursor);
        CallConv conv = CallConv.Default;
        LinkageKind linkage = LinkageKind.Internal;
        string? exportName = null;
        bool weak = false;
        string? functionSection = null;
        bool macroTemplate = false;
        InlineKind inline = InlineKind.Default;
        SafetyOverride safety = SafetyOverride.Default;
        while (true)
        {
            if (cursor.TryWord("cc"))
            {
                conv = IrNames.ParseConv(cursor.ReadWord());
            }
            else if (cursor.TryWord("export"))
            {
                linkage = LinkageKind.Export;
                cursor.Expect('(');
                exportName = cursor.ReadString();
                cursor.Expect(')');
                weak = cursor.TryWord("weak");
            }
            else if (cursor.TryWord("extern"))
            {
                linkage = LinkageKind.Extern;
            }
            else if (cursor.TryWord("c.macro"))
            {
                linkage = LinkageKind.CMacro;
                macroTemplate = cursor.TryWord("template");
                exportName = cursor.ReadString();
            }
            else if (cursor.TryWord("section"))
            {
                functionSection = cursor.ReadString();
            }
            else if (cursor.TryWord("inline"))
            {
                inline = cursor.ReadWord() == "always" ? InlineKind.Always : InlineKind.Never;
            }
            else if (cursor.TryWord("safety"))
            {
                safety = cursor.ReadWord() == "on" ? SafetyOverride.On : SafetyOverride.Off;
            }
            else
            {
                break;
            }
        }

        Origin origin = ParseOrigin(cursor);
        SourceSpan span = ParseSpan(cursor);
        FunctionId id = _builder.DeclareFunction(key, declaredName, span, origin, parameters, variadic, result, conv, linkage, exportName, [.. attributes.Select(a => a.Name)], returnMode);
        Defer(_module.Functions[id.Index].Attributes, attributes);
        _module.Functions[id.Index] = _module.Functions[id.Index] with { Inline = inline, Safety = safety, ExportWeak = weak, MacroTemplate = macroTemplate, Section = functionSection is null ? StringId.None : _module.Intern(functionSection) };
        _builder.SetTypeParams(id, typeParams);
        return id;
    }

    private Origin ParseOrigin(IrCursor cursor)
    {
        if (!cursor.TryWord("origin"))
        {
            return Origin.FromSource(StringId.None);
        }

        string kind = cursor.ReadWord();
        switch (kind)
        {
            case "synthetic":
                return Origin.Synthetic;
            case "source":
                cursor.Expect('(');
                string language = cursor.ReadWord();
                cursor.Expect(')');
                return Origin.FromSource(_module.Intern(language));
            case "clibrary":
                cursor.Expect('(');
                string library = cursor.ReadString();
                cursor.Expect(',');
                string cName = cursor.ReadString();
                cursor.Expect(')');
                return Origin.FromLibrary(_module.Intern(library), _module.Intern(cName));
            default:
                cursor.Expect('(');
                int import = cursor.ReadInt();
                cursor.Expect(',');
                string header = cursor.ReadString();
                cursor.Expect(')');
                return new Origin(OriginKind.CHeader, StringId.None, import, StringId.None, _module.Intern(header));
        }
    }

    private void ParsePackage(string line, int index)
    {
        var cursor = new IrCursor(line, index + 1);
        cursor.ExpectWord("package");
        int id = cursor.ReadInt();
        string name = cursor.ReadString();
        if (id == 0 && name == _module.Name)
        {
            return;
        }

        if (id != _module.Packages.Count)
        {
            throw new IrParseException("package " + id + " is out of order", index + 1);
        }

        _module.Packages.Add(name);
    }

    private static SourceSpan ParseSpan(IrCursor cursor) => SpanParser.Parse(cursor);
}
