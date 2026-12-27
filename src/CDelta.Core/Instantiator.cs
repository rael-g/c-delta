using CDelta.Core.Comptime;
using CDelta.Diagnostics;
using CDelta.Ir;

namespace CDelta.Core;

public sealed partial class Instantiator
{
    private readonly Module _source;
    private readonly IBodyProvider _provider;
    private readonly DiagnosticBag _diagnostics;
    private readonly Module _destination;
    private readonly ModuleBuilder _builder;
    private readonly ModuleRemapper _remap;
    private const int MaxInstantiationDepth = 64;

    private readonly Dictionary<string, FunctionId> _mapped = [];
    private readonly Dictionary<int, Body?> _bodies = [];
    private readonly Dictionary<(int Source, string Arguments), GlobalId> _globals = [];
    private readonly Dictionary<int, int> _strongFunctions = [];
    private readonly Dictionary<int, int> _strongGlobals = [];
    private readonly Queue<Instance> _pending = new();
    private int _depth;
    private Dictionary<string, ImplDecl>? _impls;
    private readonly List<ImplDecl> _genericImpls = [];
    private int _indexedImpls;
    private readonly Dictionary<string, int> _reachedImpls = [];

    private readonly record struct Instance(FunctionId Source, FunctionId Destination, Dictionary<int, TypeId> Bindings, int Depth, IReadOnlyList<ConstId> Constants);

    public Instantiator(Module source, IBodyProvider provider, DiagnosticBag diagnostics, BuildFacts? facts = null)
    {
        _facts = facts;
        _source = source;
        _provider = provider;
        _diagnostics = diagnostics;
        _destination = new Module(source.Name) { Stage = ModuleStage.Instantiated };
        _builder = new ModuleBuilder(_destination);
        _remap = new ModuleRemapper(source, _destination)
        {
            ImplOf = index => ReachImpl(Blank(index)),
            FunctionOf = index => Reach(new FunctionId(index), []).Index,
            GlobalOf = index => ReachGlobal(new GlobalId(index)).Index,
        };
        FindStrongReplacements();
    }

    private void FindStrongReplacements()
    {
        var strongFunctions = new Dictionary<string, int>();
        for (int i = 0; i < _source.Functions.Count; i++)
        {
            FunctionDecl function = _source.Functions[i];
            if (function.Linkage == LinkageKind.Export && !function.ExportWeak)
            {
                strongFunctions[_source.Text(function.ExportName)] = i;
            }
        }

        for (int i = 0; i < _source.Functions.Count; i++)
        {
            FunctionDecl function = _source.Functions[i];
            if (function.Linkage == LinkageKind.Export && function.ExportWeak && strongFunctions.TryGetValue(_source.Text(function.ExportName), out int strong))
            {
                _strongFunctions[i] = strong;
            }
        }

        var strongGlobals = new Dictionary<string, int>();
        for (int i = 0; i < _source.Globals.Count; i++)
        {
            GlobalDecl global = _source.Globals[i];
            if (global.Linkage == LinkageKind.Export && !global.ExportWeak)
            {
                strongGlobals[_source.Text(global.ExportName)] = i;
            }
        }

        for (int i = 0; i < _source.Globals.Count; i++)
        {
            GlobalDecl global = _source.Globals[i];
            if (global.Linkage == LinkageKind.Export && global.ExportWeak && strongGlobals.TryGetValue(_source.Text(global.ExportName), out int strong))
            {
                _strongGlobals[i] = strong;
            }
        }
    }

    public Module Run(IReadOnlyList<FunctionId> roots)
    {
        _destination.Sources.AddRange(_source.Sources);
        _destination.Packages.AddRange(_source.Packages.Skip(1));
        foreach (FunctionId root in roots)
        {
            if (_source.Functions[root.Index].TypeParams.Count == 0)
            {
                _rootInstances.Add(Reach(root, []));
            }
        }

        for (int i = 0; i < _source.Structs.Count; i++)
        {
            if (!_source.Structs[i].ExportName.IsNone && _source.Structs[i].TypeParams.Count == 0)
            {
                _remap.Struct(new StructId(i));
            }
        }

        for (int i = 0; i < _source.Enums.Count; i++)
        {
            if (!_source.Enums[i].ExportName.IsNone)
            {
                _remap.Enum(new EnumId(i));
            }
        }

        for (int i = 0; i < _source.Globals.Count; i++)
        {
            if (_source.Globals[i].Linkage == LinkageKind.Export)
            {
                ReachGlobal(new GlobalId(i));
            }
        }

        DrainPending();
        EvaluateInitializers();
        ReportPostponed();
        ReportCompileErrors();
        ReportComptimeOnlyValues();

        _destination.CImports.AddRange(_source.CImports);
        if (_facts is { } facts && !_diagnostics.HasError)
        {
            LayoutPass.Compute(_destination, facts.Target);
        }

        return _destination;
    }

    private void DrainPending()
    {
        while (_pending.Count > 0)
        {
            Instance instance = _pending.Dequeue();
            FunctionId id = instance.Source;
            Body? body = SourceBody(id);
            FunctionDecl declaration = _source.Functions[id.Index];
            if (body is null)
            {
                if (_provider.HasErrors(id))
                {
                    _blocked = true;
                    continue;
                }

                if (declaration.Linkage == LinkageKind.Internal)
                {
                    ReportMissingBody(declaration);
                }

                continue;
            }

            _remap.Bindings = instance.Bindings;
            _depth = instance.Depth;
            FunctionId outer = _current;
            _current = instance.Destination;
            _destination.Bodies[instance.Destination.Index] = CopyBody(body, declaration, instance.Constants, IsDefaultFunction(instance.Source));
            _current = outer;
            _remap.Bindings = null;
        }
    }

    private Body? SourceBody(FunctionId function)
    {
        if (!_bodies.TryGetValue(function.Index, out Body? body))
        {
            body = _provider.Lower(function);
            _bodies.Add(function.Index, body);
        }

        return body;
    }

    private void ReportMissingBody(FunctionDecl declaration)
    {
        string path = declaration.Span.IsNone ? _source.Name : _source.Sources[declaration.Span.File.Index].FullPath;
        if (!_diagnostics.HasError)
        {
            _diagnostics.Add(
                DiagnosticCode.CD9001,
                new Location(path, declaration.Span.Line, declaration.Span.Column),
                new Note(null, "no body was produced for " + _source.Text(declaration.Key)));
        }
    }

    private FunctionId Reach(FunctionId id, IReadOnlyList<TypeId> typeArguments, IReadOnlyList<ConstId>? comptimeArguments = null)
    {
        IReadOnlyList<ConstId> constants = comptimeArguments ?? [];
        if (_strongFunctions.TryGetValue(id.Index, out int strongFunction))
        {
            id = new FunctionId(strongFunction);
        }

        string instanceKey = id.Index + "|" + string.Join(",", typeArguments.Select(argument => argument.Index)) + "|" + string.Join(",", constants.Select(constant => constant.Index));
        if (_mapped.TryGetValue(instanceKey, out FunctionId existing))
        {
            return existing;
        }

        FunctionDecl declaration = _source.Functions[id.Index];
        int depth = typeArguments.Count > 0 ? _depth + 1 : _depth;
        if (depth > MaxInstantiationDepth)
        {
            if (!_diagnostics.HasError)
            {
                string path = declaration.Span.IsNone ? _source.Name : _source.Sources[declaration.Span.File.Index].FullPath;
                _diagnostics.Add(
                    DiagnosticCode.CD5005,
                    new Location(path, declaration.Span.Line, declaration.Span.Column),
                    new Note(null, "while instantiating " + _source.Text(declaration.Key)));
            }

            return existing;
        }

        var bindings = new Dictionary<int, TypeId>();
        for (int i = 0; i < declaration.TypeParams.Count; i++)
        {
            bindings[_source.TypeParams[declaration.TypeParams.Start + i].Index] = typeArguments[i];
        }

        Dictionary<int, TypeId>? saved = _remap.Bindings;
        _remap.Bindings = bindings;
        var parameters = new List<ParamDecl>();
        var parameterAttributes = new List<IdRange>();
        for (int i = 0; i < declaration.Params.Count; i++)
        {
            ParamDecl parameter = _source.Params[declaration.Params.Start + i];
            if (parameter.Comptime)
            {
                continue;
            }

            StringId name = _remap.String(parameter.Name);
            TypeId type = _remap.Type(parameter.Type);
            parameters.Add(new ParamDecl(name, type, parameter.Mode, parameter.NoAlias, false, IdRange.Empty));
            parameterAttributes.Add(parameter.Attributes);
        }

        var attributes = new List<string>();
        for (int i = 0; i < declaration.Attributes.Count; i++)
        {
            attributes.Add(_source.Text(_source.Attributes[declaration.Attributes.Start + i].Name));
        }

        bool macroInstance = declaration.Linkage == LinkageKind.CMacro && typeArguments.Count + constants.Count > 0;
        if (macroInstance)
        {
            attributes.Add(IrTypes.MacroTypeArgumentsAttribute);
        }

        string[] arguments =
        [
            .. typeArguments.Select(argument => IrPrinter.TypeText(_destination, argument)),
            .. constants.Select(constant => IrPrinter.ConstantText(_destination, constant)),
        ];
        string instanceName = arguments.Length == 0 ? _source.Text(declaration.Key) : _source.Text(declaration.Key) + "<" + string.Join(", ", arguments) + ">";
        string? macroText = declaration.Linkage == LinkageKind.CMacro && constants.Count > 0 ? WrittenMacro(declaration, constants) : null;
        FunctionId created = _builder.DeclareFunction(
            instanceName,
            arguments.Length == 0 ? _source.Text(declaration.Name) : instanceName,
            declaration.Span,
            _remap.Origin(declaration.Origin),
            parameters,
            declaration.Variadic,
            _remap.Type(declaration.Return),
            declaration.Conv,
            declaration.Linkage,
            macroText ?? (declaration.ExportName.IsNone ? null : _source.Text(declaration.ExportName)),
            attributes,
            declaration.ReturnMode);
        _destination.Functions[created.Index] = _destination.Functions[created.Index] with
        {
            Inline = declaration.Inline,
            Safety = declaration.Safety,
            ExportWeak = declaration.ExportWeak,
            Section = _remap.String(declaration.Section),
            MacroTemplate = declaration.MacroTemplate || macroText is not null,
        };
        _mapped.Add(instanceKey, created);
        int parameterStart = _destination.Functions[created.Index].Params.Start;
        for (int i = 0; i < parameterAttributes.Count; i++)
        {
            IdRange copies = _remap.CopyAttributes(parameterAttributes[i]);
            int slot = parameterStart + i;
            _destination.Params[slot] = _destination.Params[slot] with { Attributes = copies };
        }

        for (int i = 0; i < declaration.Attributes.Count; i++)
        {
            AttributeNode source = _source.Attributes[declaration.Attributes.Start + i];
            var copied = new List<(string? Name, ConstId Value)>();
            for (int j = 0; j < source.Args.Count; j++)
            {
                AttributeArg argument = _source.AttributeArgs[source.Args.Start + j];
                copied.Add((argument.Name.IsNone ? null : _source.Text(argument.Name), _remap.Constant(argument.Value)));
            }

            TypeId attributeType = _remap.Type(source.Type);
            int slot = _destination.Functions[created.Index].Attributes.Start + i;
            _destination.Attributes[slot] = _destination.Attributes[slot] with { Type = attributeType };
            if (copied.Count > 0)
            {
                _builder.SetAttributeArguments(_destination.Functions[created.Index].Attributes, i, copied);
            }
        }

        if (macroInstance)
        {
            var named = new List<(string? Name, ConstId Value)>();
            for (int i = 0; i < typeArguments.Count; i++)
            {
                named.Add((_source.Text(_source.TypeParams[declaration.TypeParams.Start + i]), _builder.TypeConstant(typeArguments[i])));
            }

            string[] comptimeNames = [.. Enumerable.Range(declaration.Params.Start, declaration.Params.Count)
                .Where(index => _source.Params[index].Comptime)
                .Select(index => _source.Text(_source.Params[index].Name))];
            named.AddRange(constants.Select((constant, index) => ((string?)comptimeNames[index], constant)));

            _builder.SetAttributeArguments(_destination.Functions[created.Index].Attributes, attributes.Count - 1, named);
        }

        _remap.Bindings = saved;
        _pending.Enqueue(new Instance(id, created, bindings, depth, constants));
        return created;
    }

    private string WrittenMacro(FunctionDecl declaration, IReadOnlyList<ConstId> constants)
    {
        string[] replacements = new string[declaration.Params.Count];
        int bound = 0;
        int kept = 0;
        for (int i = 0; i < declaration.Params.Count; i++)
        {
            if (!_source.Params[declaration.Params.Start + i].Comptime)
            {
                replacements[i] = "{" + kept++ + "}";
                continue;
            }

            ConstNode constant = _destination.Constants[constants[bound++].Index];
            replacements[i] = constant.Kind == ConstKind.Bytes ? System.Text.Encoding.UTF8.GetString(_destination.Bytes[constant.Bytes.Index]) : string.Empty;
        }

        string text = _source.Text(declaration.ExportName);
        string template = declaration.MacroTemplate
            ? text
            : text + "(" + string.Join(", ", Enumerable.Range(0, declaration.Params.Count).Select(index => "{" + index + "}")) + ")";
        return Renumbered(template, replacements);
    }

    private static string Renumbered(string template, string[] replacements)
    {
        var text = new System.Text.StringBuilder();
        int i = 0;
        while (i < template.Length)
        {
            int close = template[i] == '{' ? template.IndexOf('}', i) : -1;
            if (close > 0 && int.TryParse(template[(i + 1)..close], out int index) && index >= 0 && index < replacements.Length)
            {
                text.Append(replacements[index]);
                i = close + 1;
                continue;
            }

            text.Append(template[i]);
            i++;
        }

        return text.ToString();
    }

    private GlobalId ReachGlobal(GlobalId id, IReadOnlyList<TypeId>? typeArguments = null)
    {
        if (_strongGlobals.TryGetValue(id.Index, out int strongGlobal))
        {
            id = new GlobalId(strongGlobal);
        }

        typeArguments ??= [];
        string suffix = typeArguments.Count == 0
            ? string.Empty
            : "<" + string.Join(", ", typeArguments.Select(argument => IrPrinter.TypeText(_destination, argument))) + ">";
        if (_globals.TryGetValue((id.Index, suffix), out GlobalId existing))
        {
            return existing;
        }

        GlobalDecl declaration = _source.Globals[id.Index];
        Dictionary<int, TypeId>? saved = _remap.Bindings;
        if (typeArguments.Count > 0)
        {
            _remap.Bindings = Enumerable.Range(0, typeArguments.Count)
                .ToDictionary(index => _source.TypeParams[declaration.TypeParams.Start + index].Index, index => typeArguments[index]);
        }

        GlobalId created = _builder.DeclareGlobal(
            _source.Text(declaration.Key) + suffix,
            _source.Text(declaration.Name) + suffix,
            declaration.Span,
            _remap.Origin(declaration.Origin),
            _remap.Type(declaration.Type),
            declaration.Mutable,
            declaration.ThreadLocal,
            ConstId.None,
            declaration.Linkage,
            declaration.ExportName.IsNone ? null : _source.Text(declaration.ExportName));
        _destination.Globals[created.Index] = _destination.Globals[created.Index] with
        {
            Section = _remap.String(declaration.Section),
            Alignment = declaration.Alignment,
            ExportWeak = declaration.ExportWeak,
        };
        _globals.Add((id.Index, suffix), created);
        if (!declaration.Initializer.IsNone)
        {
            ConstId value = _remap.Constant(declaration.Initializer);
            GlobalDecl mapped = _destination.Globals[created.Index];
            _destination.Globals[created.Index] = mapped with { Initializer = value };
        }

        _remap.Bindings = saved;
        if (declaration.ComptimeInitializer is { } initializer)
        {
            _uninitialized.Add(created.Index, (initializer, typeArguments));
        }

        return created;
    }

    private Body CopyBody(Body source, FunctionDecl declaration, IReadOnlyList<ConstId> constants, bool insideDefault)
    {
        var body = new Body();
        foreach (LocalDecl local in source.Locals)
        {
            body.Locals.Add(local with { Name = _remap.String(local.Name), Type = _remap.Type(local.Type) });
        }

        foreach (Block block in source.Blocks)
        {
            body.Blocks.Add(new Block(new List<StatementId>(block.Statements), block.Terminator));
        }

        foreach (Statement statement in source.Statements)
        {
            body.Statements.Add(statement with { Message = _remap.String(statement.Message) });
        }

        foreach (Place place in source.Places)
        {
            body.Places.Add(place.Base == PlaceBase.Global
                ? place with
                {
                    Id = ReachGlobal(new GlobalId(place.Id), [.. IrTyper.PlaceTypeArgs(_source, place).Select(argument => _remap.Type(new TypeId(argument)))]).Index,
                    Args = 0,
                }
                : place);
        }

        body.Projections.AddRange(source.Projections);
        foreach (Operand operand in source.Operands)
        {
            body.Operands.Add(operand.Kind switch
            {
                OperandKind.Const => operand with { A = _remap.Constant(new ConstId(operand.A)).Index },
                OperandKind.Undef => operand with { A = _remap.Type(new TypeId(operand.A)).Index },
                _ => operand,
            });
        }

        foreach (Rvalue rvalue in source.Rvalues)
        {
            Rvalue copy = rvalue with { Type = _remap.Type(rvalue.Type) };
            if (rvalue.Kind == RvalueKind.Intrinsic)
            {
                copy = copy with { Aux = _remap.String(new StringId(rvalue.Aux)).Index };
            }

            if (rvalue.Kind == RvalueKind.ResultOk && _destination.Types[_destination.Types[copy.Type.Index].A].Kind == TypeKind.Void)
            {
                copy = copy with { A = OperandId.None };
            }

            body.Rvalues.Add(copy);
        }

        body.Args.AddRange(source.Args);
        foreach (SwitchCase item in source.SwitchCases)
        {
            body.SwitchCases.Add(item with { Value = _remap.Constant(item.Value) });
        }

        HashSet<int> comptimeLocals = BindComptimeParameters(body, declaration, constants);
        ComptimeEvaluator? evaluator = _facts is null ? null : Evaluator();
        var origins = new Dictionary<int, int>();
        var quota = new UnrollQuota(IrTypes.ComptimeQuotaOf(_source, declaration) ?? Interpreter.DefaultQuota);
        Folding.Fold(_destination, body, evaluator, declaration.Safety, comptimeLocals, origins, quota,
            index => EvaluateRegion(body, source, origins.GetValueOrDefault(index, index), index));
        Link(body, source, origins, insideDefault);
        return body;
    }

    private HashSet<int> BindComptimeParameters(Body body, FunctionDecl declaration, IReadOnlyList<ConstId> constants)
    {
        var bound = new HashSet<int>();
        if (constants.Count == 0)
        {
            return bound;
        }

        var parameterLocals = new List<int>();
        for (int i = 0; i < body.Locals.Count; i++)
        {
            if (body.Locals[i].Kind == LocalKind.Param)
            {
                parameterLocals.Add(i);
            }
        }

        var prologue = new List<StatementId>();
        for (int i = 0; i < declaration.Params.Count; i++)
        {
            if (!_source.Params[declaration.Params.Start + i].Comptime)
            {
                continue;
            }

            int local = parameterLocals[i];
            body.Locals[local] = body.Locals[local] with { Kind = LocalKind.User };
            body.Operands.Add(new Operand(OperandKind.Const, constants[bound.Count].Index));
            var builder = new FunctionBuilder(_destination, body);
            RvalueId value = builder.Use(new OperandId(body.Operands.Count - 1));
            body.Places.Add(new Place(PlaceBase.Local, local, IdRange.Empty));
            body.Statements.Add(new Statement(StatementKind.Assign, new PlaceId(body.Places.Count - 1), value, OperandId.None, 0, StringId.None, declaration.Span));
            prologue.Add(new StatementId(body.Statements.Count - 1));
            bound.Add(local);
        }

        body.Blocks[0].Statements.InsertRange(0, prologue);
        return MoveAfterParameters(body, bound);
    }

    private static HashSet<int> MoveAfterParameters(Body body, HashSet<int> bound)
    {
        int[] order =
        [
            .. Enumerable.Range(0, body.Locals.Count).Where(index => body.Locals[index].Kind == LocalKind.Param),
            .. bound.Order(),
            .. Enumerable.Range(0, body.Locals.Count).Where(index => body.Locals[index].Kind != LocalKind.Param && !bound.Contains(index)),
        ];
        int[] moved = new int[order.Length];
        for (int i = 0; i < order.Length; i++)
        {
            moved[order[i]] = i;
        }

        LocalDecl[] locals = [.. order.Select(index => body.Locals[index])];
        body.Locals.Clear();
        body.Locals.AddRange(locals);
        for (int i = 0; i < body.Places.Count; i++)
        {
            if (body.Places[i].Base != PlaceBase.Global)
            {
                body.Places[i] = body.Places[i] with { Id = moved[body.Places[i].Id] };
            }
        }

        for (int i = 0; i < body.Statements.Count; i++)
        {
            if (body.Statements[i].Kind is StatementKind.Live or StatementKind.Dead or StatementKind.TraceSave or StatementKind.TraceRestore)
            {
                body.Statements[i] = body.Statements[i] with { Aux = moved[body.Statements[i].Aux] };
            }
        }

        return [.. bound.Select(index => moved[index])];
    }

    private void Link(Body body, Body source, IReadOnlyDictionary<int, int> origins, bool insideDefault)
    {
        var used = new UsedParts(body);
        body.Operands.Add(new Operand(OperandKind.Const, _builder.IntConstant(_builder.Primitive(TypeKind.I32), 0).Index));
        var nothing = new OperandId(body.Operands.Count - 1);
        for (int i = 0; i < source.Operands.Count; i++)
        {
            Operand operand = body.Operands[i];
            if (operand.Kind == OperandKind.FnRef)
            {
                List<TypeId> referencedArguments = operand.B > 0 ? [.. _source.TypeLists[operand.B - 1].Select(argument => _remap.Type(new TypeId(argument)))] : [];
                body.Operands[i] = used.Operands.Contains(i)
                    ? operand with { A = Reach(new FunctionId(operand.A), referencedArguments).Index, B = 0 }
                    : body.Operands[nothing.Index];
            }
        }

        var defaultCalls = new List<int>();
        var unionCalls = new List<(int Index, Rvalue Before)>();
        var newCalls = new List<(int Index, SourceSpan Span)>();
        int count = body.Rvalues.Count;
        for (int i = 0; i < count; i++)
        {
            if (i >= source.Rvalues.Count && !origins.ContainsKey(i))
            {
                continue;
            }

            Rvalue rvalue = source.Rvalues[origins.GetValueOrDefault(i, i)];
            Rvalue copy = body.Rvalues[i];
            if (!used.Rvalues.TryGetValue(i, out SourceSpan span))
            {
                if (rvalue.Kind is RvalueKind.Call or RvalueKind.ClosureMake or RvalueKind.DynMake or RvalueKind.Comptime)
                {
                    body.Rvalues[i] = copy with { Kind = RvalueKind.Use, Callee = CalleeKind.Direct, A = nothing, B = OperandId.None, Args = IdRange.Empty, Aux = 0 };
                }

                continue;
            }

            if (rvalue.Kind == RvalueKind.Call && rvalue.Callee == CalleeKind.Union)
            {
                unionCalls.Add((i, copy));
                copy = copy with { Callee = CalleeKind.Direct, CalleeId = UnionDispatcher(source, rvalue).Index, Aux = 0 };
            }

            if (rvalue.Kind == RvalueKind.Call && rvalue.Callee == CalleeKind.New)
            {
                newCalls.Add((i, span));
            }

            if (rvalue.Kind == RvalueKind.ClosureMake)
            {
                var closureArguments = IrTypes.CallTypeArgs(_source, rvalue).Select(argument => _remap.Type(new TypeId(argument))).ToList();
                copy = copy with { CalleeId = Reach(new FunctionId(rvalue.CalleeId), closureArguments, []).Index, Aux = 0 };
            }

            if (rvalue.Kind == RvalueKind.Intrinsic && _destination.Strings[copy.Aux] is IrTyper.ValueEqlIntrinsic or IrTyper.ValueHashIntrinsic)
            {
                TypeId compared = IrTyper.OfOperand(_destination, body, body.Args[copy.Args.Start]);
                FunctionId made = _destination.Strings[copy.Aux] == IrTyper.ValueEqlIntrinsic ? Equality(compared, span) : Hashing(compared, span);
                copy = copy with { Kind = RvalueKind.Call, Callee = CalleeKind.Direct, CalleeId = made.Index, Aux = 0 };
            }

            if (rvalue.Kind == RvalueKind.Intrinsic && _destination.Strings[copy.Aux].StartsWith(IrTyper.ImplementedMaskPrefix, StringComparison.Ordinal))
            {
                TypeId pointer = IrTyper.OfOperand(_destination, body, body.Args[copy.Args.Start]);
                body.Operands.Add(new Operand(OperandKind.Const, _builder.IntConstant(_builder.Primitive(TypeKind.U64), ImplementedMask(new TypeId(_destination.Types[pointer.Index].A), _destination.Strings[copy.Aux][IrTyper.ImplementedMaskPrefix.Length..])).Index));
                copy = new Rvalue(RvalueKind.Use, 0, ArithMode.Default, new OperandId(body.Operands.Count - 1), OperandId.None, copy.Type, CalleeKind.Direct, -1, IdRange.Empty, PlaceId.None, 0);
            }

            if (rvalue.Kind == RvalueKind.DynMake)
            {
                copy = copy with { Callee = CalleeKind.Direct, Aux = ReachImpl(rvalue) };
            }

            if (rvalue.Kind == RvalueKind.Call && rvalue.Callee == CalleeKind.Constrained)
            {
                (FunctionId method, List<TypeId> arguments) = ResolveConstrained(rvalue);
                if (PrimitiveOperator(body, rvalue, copy, method) is { } operation)
                {
                    copy = operation;
                }
                else
                {
                    copy = CallInstance(body, copy with { Callee = CalleeKind.Direct, Mode = ArithMode.Default }, method, arguments, span);
                    if (_resolvedToDefault)
                    {
                        defaultCalls.Add(i);
                    }
                }
            }

            if (rvalue.Kind == RvalueKind.Call && rvalue.Callee == CalleeKind.Direct)
            {
                var arguments = IrTypes.CallTypeArgs(_source, rvalue).Select(argument => _remap.Type(new TypeId(argument))).ToList();
                copy = CallInstance(body, copy, new FunctionId(rvalue.CalleeId), arguments, span);
            }

            body.Rvalues[i] = copy;
        }

        foreach ((int index, Rvalue original) in unionCalls)
        {
            Rvalue call = body.Rvalues[index];
            int start = body.Args.Count;
            body.Args.Add(new OperandId(original.CalleeId));
            for (int i = 0; i < original.Args.Count; i++)
            {
                body.Args.Add(body.Args[original.Args.Start + i]);
            }

            body.Rvalues[index] = call with { Args = new IdRange(start, original.Args.Count + 1) };
        }

        CopyNewCalls(body, newCalls);
        CopyDefaultReceivers(body, defaultCalls, insideDefault);
    }

    private Rvalue CallInstance(Body body, Rvalue call, FunctionId callee, IReadOnlyList<TypeId> typeArguments, SourceSpan span)
    {
        FunctionDecl declaration = _source.Functions[callee.Index];
        var constants = new List<ConstId>();
        var kept = new List<OperandId>();
        for (int i = 0; i < call.Args.Count; i++)
        {
            OperandId argument = body.Args[call.Args.Start + i];
            if (i >= declaration.Params.Count || !_source.Params[declaration.Params.Start + i].Comptime)
            {
                kept.Add(argument);
                continue;
            }

            Operand operand = body.Operands[argument.Index];
            if (operand.Kind == OperandKind.Const)
            {
                constants.Add(new ConstId(operand.A));
                continue;
            }

            string path = span.IsNone ? _source.Name : _source.Sources[span.File.Index].FullPath;
            _diagnostics.Add(DiagnosticCode.CD4003, new Location(path, span.Line, span.Column));
            constants.Add(_builder.UndefConstant(_remap.Type(_source.Params[declaration.Params.Start + i].Type)));
        }

        IdRange arguments = call.Args;
        if (constants.Count > 0)
        {
            arguments = new IdRange(body.Args.Count, kept.Count);
            body.Args.AddRange(kept);
        }

        FunctionId instance = Reach(callee, typeArguments, constants);
        RecordCall(instance, span);
        return call with { CalleeId = instance.Index, Args = arguments, Aux = 0 };
    }

    private ImplDecl FindImpl(TypeId concrete, TypeNode interfaceNode, out Dictionary<int, TypeId> bindings, out string key)
    {
        key = ImplKey(concrete, interfaceNode);
        Dictionary<string, ImplDecl> impls = Impls();
        bindings = [];
        if (!impls.TryGetValue(key, out ImplDecl impl) && !TryMatchGeneric(concrete, interfaceNode.A, key, out impl, out bindings))
        {
            throw new InvalidOperationException("no impl of " + key + " was found");
        }

        return impl;
    }

    private bool TryFindImpl(TypeId concrete, TypeNode contract, out ImplDecl impl, out Dictionary<int, TypeId> bindings)
    {
        string interfaceKey = _destination.Text(_destination.Interfaces[contract.A].Key);
        string key = ImplKey(concrete, interfaceKey, IrTypes.StructTypeArgs(_destination, contract).Select(argument => new TypeId(argument)));
        bindings = [];
        if (Impls().TryGetValue(key, out impl))
        {
            return true;
        }

        int declared = SourceInterface(interfaceKey);
        return declared >= 0 && TryMatchGeneric(concrete, declared, key, out impl, out bindings);
    }

    private int SourceInterface(string key) =>
        Enumerable.Range(0, _source.Interfaces.Count).FirstOrDefault(index => _source.Text(_source.Interfaces[index].Key) == key, -1);

    private static Rvalue Blank(int impl) => default(Rvalue) with { Kind = RvalueKind.DynMake, Callee = CalleeKind.Direct, Aux = impl };

    private int ReachImpl(Rvalue rvalue)
    {
        ImplDecl impl;
        Dictionary<int, TypeId> bindings;
        string key;
        if (rvalue.Callee == CalleeKind.Constrained)
        {
            ConstrainedRef reference = _source.ConstrainedRefs[rvalue.Aux];
            impl = FindImpl(_remap.Bindings![reference.Param.Index], _source.Types[reference.Interface.Index], out bindings, out key);
        }
        else
        {
            impl = _source.Impls[rvalue.Aux];
            if (HasParam(impl.Type))
            {
                impl = FindImpl(_remap.Type(impl.Type), _source.Types[impl.Interface.Index], out bindings, out key);
            }
            else
            {
                bindings = [];
                key = Impls().First(pair => pair.Value.Key == impl.Key).Key;
            }
        }

        return ReachFound(impl, bindings, key);
    }

    private int ReachFound(ImplDecl impl, Dictionary<int, TypeId> bindings, string key)
    {
        if (_reachedImpls.TryGetValue(key, out int existing))
        {
            return existing;
        }

        Dictionary<int, TypeId>? saved = _remap.Bindings;
        _remap.Bindings = bindings;
        TypeId type = _remap.Type(impl.Type);
        TypeId contract = _remap.Type(impl.Interface);
        var methods = new List<ImplMethod>();
        for (int i = 0; i < impl.Methods.Count; i++)
        {
            ImplMethod item = _source.ImplMethods[impl.Methods.Start + i];
            List<TypeId> arguments = item.TypeArgs.IsNone
                ? []
                : _source.TypeLists[item.TypeArgs.Index].Select(argument => _remap.Type(new TypeId(argument))).ToList();
            methods.Add(new ImplMethod(_remap.String(item.Name), Reach(item.Function, arguments), TypeListId.None));
        }

        _remap.Bindings = saved;
        _builder.DeclareImpl(key, type, contract, methods);
        _reachedImpls.Add(key, _destination.Impls.Count - 1);
        int reached = _destination.Impls.Count - 1;
        ReachExtended(type, contract);
        return reached;
    }

    private void ReachExtended(TypeId concrete, TypeId contract)
    {
        Dictionary<int, TypeId> bindings;
        foreach (TypeId extended in IrTypes.ExtendedInterfaces(_destination, contract))
        {
            if (!_remap.InterfaceInstances.TryGetValue(new InterfaceId(_destination.Types[extended.Index].A), out (InterfaceId Source, IReadOnlyList<TypeId> Arguments) origin))
            {
                continue;
            }

            string key = ImplKey(concrete, _source.Text(_source.Interfaces[origin.Source.Index].Key), origin.Arguments);
            bindings = [];
            if (Impls().TryGetValue(key, out ImplDecl found) || TryMatchGeneric(concrete, origin.Source.Index, key, out found, out bindings))
            {
                ReachFound(found, bindings, key);
            }
        }
    }

    private Rvalue? PrimitiveOperator(Body body, Rvalue constrained, Rvalue call, FunctionId method)
    {
        string name = _source.Text(_source.ConstrainedRefs[constrained.CalleeId].Method);
        if (!IrNames.IsOperatorMethod(name) || _source.Functions[method.Index].Origin != Origin.Synthetic)
        {
            return null;
        }

        Rvalue operation = SourceBody(method)!.Rvalues.Single(rvalue => rvalue.Kind == RvalueKind.Binop);
        return operation with
        {
            Mode = IrNames.HasMode((BinOp)operation.Op) ? constrained.Mode : operation.Mode,
            A = body.Args[call.Args.Start],
            B = body.Args[call.Args.Start + 1],
        };
    }

    private ulong ImplementedMask(TypeId concrete, string interfaceKey)
    {
        int declared = SourceInterface(interfaceKey);
        ImplDecl impl = FindImpl(concrete, new TypeNode(TypeKind.Interface, TypeFlags.None, declared, 0), out Dictionary<int, TypeId> bindings, out string _);
        InterfaceDecl contract = _source.Interfaces[declared];
        ulong mask = 0;
        int bit = 0;
        for (int i = 0; i < contract.Methods.Count; i++)
        {
            InterfaceMethod method = _source.InterfaceMethods[contract.Methods.Start + i];
            if (method.IsStatic)
            {
                continue;
            }

            if (ImplementingMethod(impl, bindings, _source.Text(method.Name)) is { } found && found.Function != method.Default)
            {
                mask |= 1UL << bit;
            }

            bit++;
        }

        return mask;
    }

    private (FunctionId Function, List<TypeId> Arguments) ResolveConstrained(Rvalue rvalue)
    {
        ConstrainedRef reference = _source.ConstrainedRefs[rvalue.CalleeId];
        TypeId concrete = _remap.Bindings![reference.Param.Index];
        TypeNode interfaceNode = _source.Types[reference.Interface.Index];
        ImplDecl impl = FindImpl(concrete, interfaceNode, out Dictionary<int, TypeId> bindings, out string key);

        string method = _source.Text(reference.Method);
        if (ImplementingMethod(impl, bindings, method) is not { } found)
        {
            throw new InvalidOperationException("the impl " + key + " has no method " + method);
        }

        found.Arguments.AddRange(IrTypes.CallTypeArgs(_source, rvalue).Select(argument => _remap.Type(new TypeId(argument))));
        _resolvedToDefault = IsDefaultFunction(found.Function);
        return found;
    }

    private (FunctionId Function, List<TypeId> Arguments)? ImplementingMethod(ImplDecl impl, Dictionary<int, TypeId> bindings, string method)
    {
        for (int i = 0; i < impl.Methods.Count; i++)
        {
            ImplMethod item = _source.ImplMethods[impl.Methods.Start + i];
            if (_source.Text(item.Name) != method)
            {
                continue;
            }

            var arguments = new List<TypeId>();
            Dictionary<int, TypeId>? saved = _remap.Bindings;
            _remap.Bindings = bindings;
            if (!item.TypeArgs.IsNone)
            {
                arguments.AddRange(_source.TypeLists[item.TypeArgs.Index].Select(argument => _remap.Type(new TypeId(argument))));
            }

            _remap.Bindings = saved;
            return (item.Function, arguments);
        }

        return null;
    }

    private Dictionary<string, ImplDecl> Impls()
    {
        if (_impls is null || _indexedImpls != _source.Impls.Count)
        {
            _genericImpls.Clear();
            _indexedImpls = _source.Impls.Count;
            _impls = IndexImpls();
        }

        return _impls;
    }

    private Dictionary<string, ImplDecl> IndexImpls()
    {
        var impls = new Dictionary<string, ImplDecl>();
        Dictionary<int, TypeId>? saved = _remap.Bindings;
        _remap.Bindings = null;
        foreach (ImplDecl impl in _source.Impls)
        {
            if (HasParam(impl.Type))
            {
                _genericImpls.Add(impl);
                continue;
            }

            impls[ImplKey(_remap.Type(impl.Type), _source.Types[impl.Interface.Index])] = impl;
        }

        _remap.Bindings = saved;
        return impls;
    }

    private bool HasParam(TypeId type)
    {
        TypeNode node = _source.Types[type.Index];
        return node.Kind switch
        {
            TypeKind.Param or TypeKind.ErrorParam => true,
            TypeKind.Struct or TypeKind.Interface => IrTypes.StructTypeArgs(_source, node).Any(argument => HasParam(new TypeId(argument))),
            _ => false,
        };
    }

    private bool TryMatchGeneric(TypeId concrete, int contract, string wanted, out ImplDecl found, out Dictionary<int, TypeId> bindings)
    {
        found = default;
        bindings = [];
        TypeNode destination = _destination.Types[concrete.Index];
        if (destination.Kind != TypeKind.Struct || !_remap.Instances.TryGetValue(new StructId(destination.A), out (StructId Source, IReadOnlyList<TypeId> Arguments) origin))
        {
            return false;
        }

        foreach (ImplDecl impl in _genericImpls)
        {
            TypeNode implNode = _source.Types[impl.Type.Index];
            TypeNode implInterface = _source.Types[impl.Interface.Index];
            if (implNode.Kind != TypeKind.Struct || implNode.A != origin.Source.Index || implInterface.A != contract)
            {
                continue;
            }

            var candidate = new Dictionary<int, TypeId>();
            int[] implArguments = IrTypes.StructTypeArgs(_source, implNode);
            if (!implArguments.Select((argument, index) => Unify(new TypeId(argument), origin.Arguments[index], candidate)).All(matched => matched))
            {
                continue;
            }

            Dictionary<int, TypeId>? saved = _remap.Bindings;
            _remap.Bindings = candidate;
            string actual = ImplKey(concrete, implInterface);
            _remap.Bindings = saved;
            if (actual == wanted)
            {
                found = impl;
                bindings = candidate;
                return true;
            }
        }

        return false;
    }

    private bool Unify(TypeId pattern, TypeId concrete, Dictionary<int, TypeId> bindings)
    {
        TypeNode node = _source.Types[pattern.Index];
        if (node.Kind == TypeKind.Param)
        {
            return bindings.TryGetValue(node.A, out TypeId existing) ? existing == concrete : bindings.TryAdd(node.A, concrete);
        }

        if (HasParam(pattern))
        {
            return false;
        }

        Dictionary<int, TypeId>? saved = _remap.Bindings;
        _remap.Bindings = null;
        bool same = _remap.Type(pattern) == concrete;
        _remap.Bindings = saved;
        return same;
    }

    private string ImplKey(TypeId type, TypeNode interfaceNode) =>
        ImplKey(type, _source.Text(_source.Interfaces[interfaceNode.A].Key), IrTypes.StructTypeArgs(_source, interfaceNode).Select(argument => _remap.Type(new TypeId(argument))));

    private string ImplKey(TypeId type, string interfaceKey, IEnumerable<TypeId> arguments) =>
        IrPrinter.TypeText(_destination, type) + " : " + interfaceKey + "<" + string.Join(", ", arguments.Select(argument => IrPrinter.TypeText(_destination, argument))) + ">";
}
