using System.Text;
using System.Text.RegularExpressions;
using CDelta.Ir;

namespace CDelta.Backend.C;

internal sealed partial class CFunctionWriter(
    Module module,
    FunctionId id,
    CNames names,
    BackendOptions options,
    CEmitState state)
{
    private const string Indent = "    ";
    private const string ContextParameter = "cd_context";
    private const string UnknownFile = "<unknown>";
    private const string IntegerOverflow = "integer overflow";
    private const string AllocaFill = "0xAA";
    private const string CastTruncated = "integer cast truncated bits";
    private const string Unreachable = "reached unreachable code";

    private readonly FunctionDecl _function = module.Functions[id.Index];
    private readonly Body _body = module.Bodies[id.Index]!;
    private readonly StringBuilder _text = new();
    private string[] _locals = [];

    [GeneratedRegex(@"^[A-Za-z_][A-Za-z0-9_]*$")]
    private static partial Regex Identifier();

    public static string Signature(Module module, FunctionId id, CNames names, bool withNames, string[]? localNames, bool[]? unread = null, bool exportMarker = false)
    {
        FunctionDecl function = module.Functions[id.Index];
        var text = new StringBuilder();
        bool exported = function.Linkage == LinkageKind.Export && !names.Implements(id);
        if (exportMarker && exported)
        {
            text.Append("CD_EXPORT ");
        }

        if (InterruptAttributeText(module, function) is { } interrupt)
        {
            text.Append(interrupt).Append(' ');
        }

        bool weak = exported && function.ExportWeak;
        if (weak)
        {
            text.Append("CD_WEAK ");
        }

        if (!function.Section.IsNone && !names.Implements(id))
        {
            text.Append("CD_SECTION_FN(").Append(CConstants.Quote(module.Text(function.Section))).Append(") ");
        }

        if (function.Linkage == LinkageKind.Internal || names.Implements(id))
        {
            text.Append("static ");
        }

        string functionName = weak && withNames ? "CD_WEAK_NAME(" + names.Function(id) + ")" : names.Function(id);
        text.Append(CTypes.Spell(module, names, function.Return)).Append(' ').Append(functionName).Append('(');
        if (function.Params.Count == 0 && !function.Variadic)
        {
            text.Append("void");
        }

        for (int i = 0; i < function.Params.Count; i++)
        {
            if (i > 0)
            {
                text.Append(", ");
            }

            ParamDecl parameter = module.Params[function.Params.Start + i];
            bool context = i == 0 && names.TakesContext(id);
            text.Append(context ? "void*" : CTypes.Spell(module, names, parameter.Type));
            if (parameter.NoAlias)
            {
                text.Append(" restrict");
            }

            if (withNames)
            {
                text.Append(' ').Append(context ? ContextParameter : localNames![i]);
                if (unread is not null && unread[i])
                {
                    text.Append(" CD_UNUSED");
                }
            }
        }

        if (function.Variadic)
        {
            text.Append(function.Params.Count > 0 ? ", ..." : "...");
        }

        return text.Append(')').ToString();
    }

    public const string TraceSaveMarker = "@@TRACE_SAVE@@";

    public const string EntryMarker = "@@ENTRY@@";

    private const string EntryName = "main";

    private bool IsProcessEntry() =>
        _function.Linkage == LinkageKind.Export && _function.Origin.Kind == OriginKind.Synthetic && module.Text(_function.ExportName) == EntryName;

    public const string TraceRestoreMarker = "@@TRACE_RESTORE@@";

    private static string? InterruptAttributeText(Module module, FunctionDecl function) =>
        IrTypes.InterruptKindOf(module, function) switch
        {
            0 => "__attribute__((interrupt(\"IRQ\")))",
            1 => "__attribute__((interrupt(\"machine\")))",
            2 => "__attribute__((interrupt(\"supervisor\")))",
            _ => null,
        };

    public string Write()
    {
        _locals = NameLocals();
        bool[] unread = UnreadLocals();
        foreach (bool flag in unread)
        {
            state.UsesUnusedMarker |= flag;
        }

        Line(_function.Span);
        _text.Append(Signature(module, id, names, true, _locals, unread, options.SharedLibrary)).Append('\n').Append("{\n");
        if (names.TakesContext(id) && !unread[0])
        {
            string context = CTypes.Spell(module, names, module.Params[_function.Params.Start].Type);
            _text.Append(Indent).Append(context).Append(' ').Append(_locals[0]).Append(" = (").Append(context).Append(")").Append(ContextParameter).Append(";\n");
        }

        for (int i = _function.Params.Count; i < _body.Locals.Count; i++)
        {
            TypeId type = _body.Locals[i].Type;
            if (module.Types[type.Index].Kind != TypeKind.Void)
            {
                _text.Append(Indent).Append(CTypes.Spell(module, names, type)).Append(' ').Append(_locals[i])
                    .Append(unread[i] ? " CD_UNUSED" : string.Empty).Append(";\n");
            }
        }

        if (IsProcessEntry())
        {
            state.HasEntry = true;
            _text.Append(Indent).Append(EntryMarker).Append('\n');
        }

        if (IrTypes.InterruptKindOf(module, _function) is not null)
        {
            _text.Append(Indent).Append(TraceSaveMarker).Append('\n');
        }

        HashSet<int> targets = BranchTargets();
        for (int b = 0; b < _body.Blocks.Count; b++)
        {
            if (targets.Contains(b))
            {
                _text.Append("bb").Append(b).Append(":\n");
            }

            Block block = _body.Blocks[b];
            foreach (StatementId statementId in block.Statements)
            {
                WriteStatement(_body.Statements[statementId.Index]);
            }

            WriteTerminator(block.Terminator!.Value);
        }

        _text.Append("}\n");
        if (_function.Linkage == LinkageKind.Export && _function.ExportWeak && !names.Implements(id))
        {
            _text.Append("CD_WEAK_ALIAS(").Append(names.Function(id)).Append(")\n");
        }

        return _text.ToString();
    }

    private bool[] UnreadLocals()
    {
        bool[] read = new bool[_body.Locals.Count];
        foreach (Block block in _body.Blocks)
        {
            foreach (StatementId statementId in block.Statements)
            {
                Statement statement = _body.Statements[statementId.Index];
                if (!statement.Place.IsNone)
                {
                    Place destination = _body.Places[statement.Place.Index];
                    if (destination.Base == PlaceBase.DerefLocal)
                    {
                        read[destination.Id] = true;
                    }

                    MarkIndexReads(destination, read);
                }

                if (!statement.Rvalue.IsNone)
                {
                    MarkRvalueReads(_body.Rvalues[statement.Rvalue.Index], read);
                }

                if (!statement.Operand.IsNone)
                {
                    MarkOperandReads(statement.Operand, read);
                }
            }

            if (block.Terminator is Terminator terminator && !terminator.Operand.IsNone)
            {
                MarkOperandReads(terminator.Operand, read);
            }
        }

        bool[] unread = new bool[read.Length];
        for (int i = 0; i < read.Length; i++)
        {
            unread[i] = !read[i];
        }

        return unread;
    }

    private void MarkRvalueReads(Rvalue rvalue, bool[] read)
    {
        if (!rvalue.A.IsNone)
        {
            MarkOperandReads(rvalue.A, read);
        }

        if (!rvalue.B.IsNone)
        {
            MarkOperandReads(rvalue.B, read);
        }

        if (!rvalue.Place.IsNone)
        {
            MarkPlaceRead(_body.Places[rvalue.Place.Index], read);
        }

        if (rvalue.Kind == RvalueKind.Call && rvalue.Callee is CalleeKind.Indirect or CalleeKind.Dyn or CalleeKind.Closure)
        {
            MarkOperandReads(new OperandId(rvalue.CalleeId), read);
        }

        for (int i = 0; i < rvalue.Args.Count && rvalue.Kind is RvalueKind.Call or RvalueKind.Aggregate; i++)
        {
            MarkOperandReads(_body.Args[rvalue.Args.Start + i], read);
        }
    }

    private void MarkOperandReads(OperandId id, bool[] read)
    {
        Operand operand = _body.Operands[id.Index];
        if (operand.Kind == OperandKind.Copy)
        {
            MarkPlaceRead(_body.Places[operand.A], read);
        }
    }

    private void MarkPlaceRead(Place place, bool[] read)
    {
        if (place.Base != PlaceBase.Global)
        {
            read[place.Id] = true;
        }

        MarkIndexReads(place, read);
    }

    private void MarkIndexReads(Place place, bool[] read)
    {
        for (int i = 0; i < place.Projections.Count; i++)
        {
            Projection projection = _body.Projections[place.Projections.Start + i];
            if (projection.Kind == ProjectionKind.Index)
            {
                MarkOperandReads(new OperandId(projection.Value), read);
            }
        }
    }

    private string[] NameLocals()
    {
        string[] result = new string[_body.Locals.Count];
        var used = new HashSet<string>();
        for (int i = 0; i < result.Length; i++)
        {
            LocalDecl local = _body.Locals[i];
            string candidate = local.Name.IsNone ? string.Empty : module.Text(local.Name);
            bool valid = candidate.Length > 0
                && Identifier().IsMatch(candidate)
                && !candidate.StartsWith("cd_", StringComparison.Ordinal)
                && !names.IsTaken(candidate)
                && !used.Contains(candidate);
            string name = valid ? candidate : (local.Kind == LocalKind.Temp ? "t" : "l") + i;
            used.Add(name);
            result[i] = name;
        }

        return result;
    }

    private HashSet<int> BranchTargets()
    {
        var targets = new HashSet<int>();
        foreach (Block block in _body.Blocks)
        {
            if (block.Terminator is not Terminator t)
            {
                continue;
            }

            switch (t.Kind)
            {
                case TermKind.Goto:
                    targets.Add(t.Then.Index);
                    break;
                case TermKind.Branch:
                    targets.Add(t.Then.Index);
                    targets.Add(t.Else.Index);
                    break;
                case TermKind.Switch:
                    targets.Add(t.Else.Index);
                    for (int i = 0; i < t.Cases.Count; i++)
                    {
                        targets.Add(_body.SwitchCases[t.Cases.Start + i].Target.Index);
                    }

                    break;
            }
        }

        return targets;
    }

    private void Line(SourceSpan span)
    {
        if (options.LineDirectives && !span.IsNone)
        {
            string path = module.Sources[span.File.Index].FullPath.Replace("\\", "\\\\", StringComparison.Ordinal);
            _text.Append("#line ").Append(span.Line).Append(" \"").Append(path).Append("\"\n");
        }
    }

    private string DisplayPath(SourceSpan span) =>
        span.IsNone ? UnknownFile : module.Sources[span.File.Index].DisplayPath;

    private string PanicCall(string message, SourceSpan span)
    {
        state.UsesPanic = true;
        byte[] bytes = Encoding.UTF8.GetBytes(message);
        return "cd_panic((const uint8_t*)" + CConstants.StringLiteral(bytes) + ", " + bytes.Length + ", "
            + CConstants.StringLiteral(Encoding.UTF8.GetBytes(DisplayPath(span))) + ", " + span.Line + ");";
    }

    private string Place(PlaceId id)
    {
        Place place = _body.Places[id.Index];
        string text;
        TypeId current;
        bool importedArray = false;
        switch (place.Base)
        {
            case PlaceBase.Local:
                text = _locals[place.Id];
                current = _body.Locals[place.Id].Type;
                break;
            case PlaceBase.Global:
                text = names.Global(new GlobalId(place.Id));
                current = module.Globals[place.Id].Type;
                importedArray = IsImportedArrayGlobal(place.Id);
                break;
            default:
                text = "(*" + _locals[place.Id] + ")";
                current = IrTyper.Pointee(module, _body.Locals[place.Id].Type);
                break;
        }

        for (int i = 0; i < place.Projections.Count; i++)
        {
            Projection projection = _body.Projections[place.Projections.Start + i];
            if (projection.Kind == ProjectionKind.Field)
            {
                StructDecl declaration = module.Structs[module.Types[current.Index].A];
                text += "." + CStructWriter.FieldNames(module, declaration)[projection.Value];
                importedArray = declaration.Origin.Kind == OriginKind.CHeader
                    && module.Types[IrTyper.Project(module, current, projection).Index].Kind == TypeKind.Array;
            }
            else if (projection.Kind == ProjectionKind.Payload)
            {
                text += module.Types[current.Index].Kind == TypeKind.Union ? ".payload.m" + projection.Value : ".value";
                importedArray = false;
            }
            else
            {
                string index = OperandText(new OperandId(projection.Value));
                text += module.Types[current.Index].Kind == TypeKind.Array ? (importedArray ? "[" : ".e[") + index + "]" : ".ptr[" + index + "]";
                importedArray = false;
            }

            current = IrTyper.Project(module, current, projection);
        }

        return text;
    }

    private string ImportedArgument(FunctionId callee, int index, OperandId argument)
    {
        FunctionDecl function = module.Functions[callee.Index];
        if (index < function.Params.Count && module.Types[module.Params[function.Params.Start + index].Type.Index].Kind == TypeKind.Fn)
        {
            return "(" + CTypes.Spell(module, names, module.Params[function.Params.Start + index].Type) + ")(" + OperandText(argument) + ")";
        }

        return module.Types[IrTyper.OfOperand(module, _body, argument).Index].Kind switch
        {
            TypeKind.Ptr => "(void*)(" + OperandText(argument) + ")",
            TypeKind.Fn => "(void*)(uintptr_t)(" + OperandText(argument) + ")",
            _ => OperandText(argument),
        };
    }

    private bool IsElementPlace(PlaceId id)
    {
        Place place = _body.Places[id.Index];
        return place.Projections.Count > 1 && _body.Projections[place.Projections.Start + place.Projections.Count - 1].Kind == ProjectionKind.Index;
    }

    private string? AdapterOf(Rvalue rvalue)
    {
        Operand operand = _body.Operands[rvalue.A.Index];
        return operand.Kind == OperandKind.FnRef && module.Types[rvalue.Type.Index].Kind == TypeKind.Fn
            ? CAdapters.Reach(module, names, state, new FunctionId(operand.A), rvalue.Type)
            : null;
    }

    private bool CrossesFunctionAndObject(OperandId source, TypeId target) =>
        (module.Types[IrTyper.OfOperand(module, _body, source).Index].Kind == TypeKind.Fn) != (module.Types[target.Index].Kind == TypeKind.Fn);

    private bool IsImportedArrayGlobal(int global) =>
        module.Globals[global].Origin.Kind == OriginKind.CHeader && module.Types[module.Globals[global].Type.Index].Kind == TypeKind.Array;

    private bool EndsInImportedArray(PlaceId id)
    {
        Place place = _body.Places[id.Index];
        if (place.Projections.Count == 0)
        {
            return place.Base == PlaceBase.Global && IsImportedArrayGlobal(place.Id);
        }

        TypeId current = place.Base switch
        {
            PlaceBase.Local => _body.Locals[place.Id].Type,
            PlaceBase.Global => module.Globals[place.Id].Type,
            _ => IrTyper.Pointee(module, _body.Locals[place.Id].Type),
        };
        for (int i = 0; i < place.Projections.Count - 1; i++)
        {
            current = IrTyper.Project(module, current, _body.Projections[place.Projections.Start + i]);
        }

        Projection last = _body.Projections[place.Projections.Start + place.Projections.Count - 1];
        return last.Kind == ProjectionKind.Field
            && module.Types[current.Index].Kind == TypeKind.Struct
            && module.Structs[module.Types[current.Index].A].Origin.Kind == OriginKind.CHeader;
    }

    private string OperandText(OperandId id)
    {
        Operand operand = _body.Operands[id.Index];
        return operand.Kind switch
        {
            OperandKind.Copy => Place(new PlaceId(operand.A)),
            OperandKind.Const => CConstants.Spell(module, names, state, new ConstId(operand.A)),
            OperandKind.FnRef => names.Function(new FunctionId(operand.A)),
            _ => throw new NotSupportedException("the operand kind " + operand.Kind + " is not supported at this stage"),
        };
    }

    private TypeKind KindOf(TypeId type) => IrTypes.ScalarKind(module, type);

    private bool IsUndefined(RvalueId id)
    {
        Rvalue value = _body.Rvalues[id.Index];
        return value.Kind == RvalueKind.Use && _body.Operands[value.A.Index].Kind == OperandKind.Undef;
    }

    private void WriteStatement(Statement statement)
    {
        Line(statement.Span);
        switch (statement.Kind)
        {
            case StatementKind.Assign when IsUndefined(statement.Rvalue):
                break;
            case StatementKind.Assign:
                WriteAssign(statement);
                break;
            case StatementKind.Call:
                _text.Append(Indent).Append(CallText(_body.Rvalues[statement.Rvalue.Index])).Append(";\n");
                break;
            case StatementKind.Intrinsic when module.Strings[_body.Rvalues[statement.Rvalue.Index].Aux] == IrTyper.TracePrintIntrinsic:
                if (options.LinkLibC)
                {
                    state.UsesTrace = true;
                    state.UsesTracePrint = true;
                    Statement("cd_trace_print();");
                }

                break;
            case StatementKind.Intrinsic when module.Strings[_body.Rvalues[statement.Rvalue.Index].Aux] is IrTyper.AtomicStoreIntrinsic or IrTyper.AtomicFenceIntrinsic:
                WriteIntrinsic(_body.Rvalues[statement.Rvalue.Index], string.Empty);
                break;
            case StatementKind.Intrinsic:
                if (options.LinkLibC)
                {
                    state.UsesReport = true;
                    string reported = OperandText(_body.Args[_body.Rvalues[statement.Rvalue.Index].Args.Start]);
                    Statement("{");
                    Statement(CTypes.Spell(module, names, IrTyper.OfOperand(module, _body, _body.Args[_body.Rvalues[statement.Rvalue.Index].Args.Start])) + " name = " + reported + ";");
                    Statement("cd_report_error(name.ptr, name.len);");
                    Statement("}");
                }

                break;
            case StatementKind.FillUndef:
                string filled = Place(statement.Place);
                Statement("__builtin_memset(&(" + filled + "), " + AllocaFill + ", sizeof(" + filled + "));");
                break;
            case StatementKind.TracePush:
                state.UsesTrace = true;
                state.UsesTracePush = true;
                Statement("cd_trace_push(" + CConstants.StringLiteral(Encoding.UTF8.GetBytes(DisplayPath(statement.Span))) + ", " + statement.Span.Line + ");");
                break;
            case StatementKind.TraceSave:
                state.UsesTrace = true;
                Statement(_locals[statement.Aux] + " = cd_trace_len;");
                break;
            case StatementKind.TraceRestore:
                state.UsesTrace = true;
                Statement("cd_trace_len = " + _locals[statement.Aux] + ";");
                break;
            case StatementKind.Check:
                _text.Append(Indent).Append("if (__builtin_expect(!(").Append(OperandText(statement.Operand)).Append("), 0)) ")
                    .Append(PanicCall(module.Text(statement.Message), statement.Span)).Append('\n');
                break;
        }
    }

    private string ErrorHelper(string direction, TypeId enumType)
    {
        (direction == "from" ? state.ErrorFromEnums : state.ErrorToEnums).Add(module.Types[enumType.Index].A);
        return "cd_err_" + direction + "_" + CNames.MangleSpelling(names.Enum(new EnumId(module.Types[enumType.Index].A)));
    }

    private string DynCallText(Rvalue rvalue)
    {
        OperandId dyn = new(rvalue.CalleeId);
        TypeId contract = new(module.Types[IrTyper.OfOperand(module, _body, dyn).Index].A);
        (List<TypeId> parameters, TypeId result, _) = IrTypes.InterfaceMethodSignature(module, contract, rvalue.Aux)!.Value;
        string pointerType = CTypes.Spell(module, names, result) + " (*)(void*"
            + string.Concat(parameters.Select(parameter => ", " + CTypes.Spell(module, names, parameter))) + ")";
        string value = OperandText(dyn);
        var text = new StringBuilder("((" + pointerType + ")" + value + ".table[" + rvalue.Aux + "].fn)(" + value + ".self");
        for (int i = 0; i < rvalue.Args.Count; i++)
        {
            text.Append(", ").Append(OperandText(_body.Args[rvalue.Args.Start + i]));
        }

        return text.Append(')').ToString();
    }

    private string ContextWords(OperandId context)
    {
        TypeNode node = module.Types[IrTyper.OfOperand(module, _body, context).Index];
        string value = OperandText(context);
        if (node.Kind != TypeKind.Struct)
        {
            return "(void*)" + value + ", 0";
        }

        string[] fields = CStructWriter.FieldNames(module, module.Structs[node.A]);
        return "(void*)" + value + "." + fields[0] + ", " + value + "." + fields[1];
    }

    private string ClosureCallText(Rvalue rvalue)
    {
        OperandId closure = new(rvalue.CalleeId);
        TypeNode type = module.Types[IrTyper.OfOperand(module, _body, closure).Index];
        SigNode sig = module.Sigs[type.A];
        string pointerType = CTypes.Spell(module, names, sig.Return) + " (*)(void*, uint64_t"
            + string.Concat(module.TypeLists[sig.Params.Index].Select(item => ", " + CTypes.Spell(module, names, SigParam.Decode(item).Type))) + ")";
        string value = OperandText(closure);
        var text = new StringBuilder("((" + pointerType + ")" + value + ".fn)(" + value + ".ctx, " + value + ".word");
        for (int i = 0; i < rvalue.Args.Count; i++)
        {
            text.Append(", ").Append(OperandText(_body.Args[rvalue.Args.Start + i]));
        }

        return text.Append(')').ToString();
    }

    private string CallText(Rvalue rvalue)
    {
        if (rvalue.Callee == CalleeKind.Closure)
        {
            return ClosureCallText(rvalue);
        }

        if (rvalue.Callee == CalleeKind.Dyn)
        {
            return DynCallText(rvalue);
        }

        var text = new StringBuilder();
        bool imported = rvalue.Callee == CalleeKind.Direct && module.Functions[rvalue.CalleeId].Origin.Kind == OriginKind.CHeader;
        bool macro = rvalue.Callee == CalleeKind.Direct && module.Functions[rvalue.CalleeId].Linkage == LinkageKind.CMacro;
        if (macro)
        {
            text.Append(MacroCallText(rvalue));
        }
        else if (rvalue.Callee == CalleeKind.Direct)
        {
            text.Append(names.Function(new FunctionId(rvalue.CalleeId)));
        }
        else
        {
            text.Append("(*").Append(OperandText(new OperandId(rvalue.CalleeId))).Append(')');
        }

        if (!macro)
        {
            text.Append('(');
        }

        for (int i = 0; i < rvalue.Args.Count && !macro; i++)
        {
            if (i > 0)
            {
                text.Append(", ");
            }

            OperandId argument = _body.Args[rvalue.Args.Start + i];
            text.Append(imported ? ImportedArgument(new FunctionId(rvalue.CalleeId), i, argument) : OperandText(argument));
        }

        if (!macro)
        {
            text.Append(')');
        }

        if (imported && module.Types[module.Functions[rvalue.CalleeId].Return.Index].Kind == TypeKind.Ptr)
        {
            return "(" + CTypes.Spell(module, names, module.Functions[rvalue.CalleeId].Return) + ")" + text;
        }

        return text.ToString();
    }

    private string MacroCallText(Rvalue rvalue)
    {
        FunctionDecl function = module.Functions[rvalue.CalleeId];
        string macro = module.Text(function.ExportName);
        var arguments = new List<string>();
        for (int i = 0; i < rvalue.Args.Count; i++)
        {
            string argument = OperandText(_body.Args[rvalue.Args.Start + i]);
            bool byReference = i < function.Params.Count && module.Params[function.Params.Start + i].Mode != ParamMode.Value;
            arguments.Add(byReference ? "(*" + argument + ")" : argument);
        }

        if (!function.MacroTemplate)
        {
            return macro + "(" + string.Join(", ", arguments) + ")";
        }

        string expansion = MacroTemplate.Expand(macro, arguments, name => MacroTypeArgument(function, name));
        return arguments.Count == 0 ? "(" + expansion + ")" : expansion;
    }

    private string? MacroTypeArgument(FunctionDecl function, string name)
    {
        for (int i = 0; i < function.Attributes.Count; i++)
        {
            AttributeNode attribute = module.Attributes[function.Attributes.Start + i];
            if (module.Text(attribute.Name) != IrTypes.MacroTypeArgumentsAttribute)
            {
                continue;
            }

            for (int j = 0; j < attribute.Args.Count; j++)
            {
                AttributeArg argument = module.AttributeArgs[attribute.Args.Start + j];
                if (module.Text(argument.Name) == name)
                {
                    return CTypes.Spell(module, names, new TypeId((int)module.Constants[argument.Value.Index].Value));
                }
            }
        }

        return null;
    }

    private void WriteAssign(Statement statement)
    {
        Rvalue rvalue = _body.Rvalues[statement.Rvalue.Index];
        TypeId destinationType = IrTyper.OfPlace(module, _body, statement.Place);
        if (module.Types[destinationType.Index].Kind == TypeKind.Void)
        {
            if (rvalue.Kind == RvalueKind.Call)
            {
                Statement(CallText(rvalue) + ";");
            }

            return;
        }

        string destination = Place(statement.Place);
        string cType = CTypes.Spell(module, names, destinationType);
        TypeKind kind = KindOf(destinationType);
        switch (rvalue.Kind)
        {
            case RvalueKind.Use:
                Statement(destination + " = " + OperandText(rvalue.A) + ";");
                break;
            case RvalueKind.Call:
                Statement(destination + " = " + CallText(rvalue) + ";");
                break;
            case RvalueKind.Addr:
                Statement(destination + " = " + (IsElementPlace(rvalue.Place) ? "(" + cType + ")" : string.Empty) + "&" + Place(rvalue.Place) + ";");
                break;
            case RvalueKind.Aggregate:
                Statement(destination + " = " + AggregateText(rvalue, cType) + ";");
                break;
            case RvalueKind.Len:
                Statement(destination + " = " + LenText(rvalue) + ";");
                break;
            case RvalueKind.Slice:
                WriteSlice(rvalue, destination, cType);
                break;
            case RvalueKind.Alloca:
                WriteAlloca(rvalue, destination);
                break;
            case RvalueKind.HasPayload:
                Statement(destination + " = " + HasPayloadText(rvalue.Place) + ";");
                break;
            case RvalueKind.ResultOk:
                Statement(destination + " = " + (IsVoidResult(rvalue.Type) ? "0" : "(" + cType + "){ .value = " + OperandText(rvalue.A) + ", .err = 0 }") + ";");
                break;
            case RvalueKind.ResultErr:
                Statement(destination + " = " + (IsVoidResult(rvalue.Type) ? OperandText(rvalue.A) : "(" + cType + "){ .err = " + OperandText(rvalue.A) + " }") + ";");
                break;
            case RvalueKind.Err:
                Statement(destination + " = " + Place(rvalue.Place) + (IsVoidResult(IrTyper.OfPlace(module, _body, rvalue.Place)) ? string.Empty : ".err") + ";");
                break;
            case RvalueKind.Errcode:
                Statement(destination + " = " + OperandText(rvalue.A) + ";");
                break;
            case RvalueKind.Intrinsic:
                WriteIntrinsic(rvalue, destination);
                break;
            case RvalueKind.ClosureMake:
                Statement(destination + " = (cd_closure){ (cd_fn)" + names.Function(new FunctionId(rvalue.CalleeId)) + ", " + ContextWords(rvalue.A) + " };");
                break;
            case RvalueKind.UnionMake:
                Statement(destination + " = (" + cType + "){ .tag = " + UnionDecl.TagOf(rvalue.Aux) + ", .payload = { .m" + rvalue.Aux + " = " + OperandText(rvalue.A) + " } };");
                break;
            case RvalueKind.Tag:
                Statement(destination + " = (uint32_t)" + Place(rvalue.Place) + ".tag;");
                break;
            case RvalueKind.DynMake:
                Statement(destination + " = (cd_dyn){ (void*)" + OperandText(rvalue.A) + ", " + CBackend.TableName(rvalue.Aux) + " };");
                break;
            case RvalueKind.OptionalSome:
                Statement(destination + " = (" + cType + "){ " + OperandText(rvalue.A) + ", true };");
                break;
            case RvalueKind.OptionalNone:
                Statement(destination + " = (" + cType + "){ .has = false };");
                break;
            case RvalueKind.SizeOf:
                Statement(destination + " = ((int32_t)sizeof(" + CTypes.Spell(module, names, rvalue.Type) + "));");
                break;
            case RvalueKind.AlignOf:
                Statement(destination + " = ((int32_t)_Alignof(" + CTypes.Spell(module, names, rvalue.Type) + "));");
                break;
            case RvalueKind.OffsetOf:
                StructDecl owner = module.Structs[module.Types[rvalue.Type.Index].A];
                Statement(destination + " = ((int32_t)offsetof(" + CTypes.Spell(module, names, rvalue.Type) + ", "
                    + CStructWriter.FieldNames(module, owner)[rvalue.Aux] + "));");
                break;
            case RvalueKind.Binop:
                WriteBinop(rvalue, destination, cType, statement.Span);
                break;
            case RvalueKind.Unop:
                WriteUnop(rvalue, destination, cType, kind, statement.Span);
                break;
            default:
                WriteCast(rvalue, destination, cType, statement.Span);
                break;
        }
    }

    private void WriteIntrinsic(Rvalue rvalue, string destination)
    {
        string[] arguments = [.. Enumerable.Range(rvalue.Args.Start, rvalue.Args.Count).Select(i => OperandText(_body.Args[i]))];
        switch (module.Strings[rvalue.Aux])
        {
            case IrTyper.TextEqlIntrinsic:
                state.UsesTextEql = true;
                Statement(destination + " = cd_text_eql(" + arguments[0] + ", " + arguments[1] + ");");
                break;
            case IrTyper.StackBuildIdIntrinsic:
                state.UsesBuildId = true;
                Statement(destination + " = cd_build_id;");
                break;
            case IrTyper.StackCaptureIntrinsic:
                state.UsesStackCapture = true;
                Statement(destination + " = " + (options.StackTraces && options.FrameCapture
                    ? "cd_stack_here((uintptr_t*)(" + arguments[0] + ").ptr, (" + arguments[0] + ").len);"
                    : "((void)(" + arguments[0] + "), 0);"));
                break;
            case IrTyper.SpansOverlapIntrinsic:
                Statement(destination + " = (" + arguments[0] + ").len > 0 && (" + arguments[1] + ").len > 0"
                    + " && (uintptr_t)(" + arguments[0] + ").ptr < (uintptr_t)(" + arguments[1] + ").ptr + (uintptr_t)(" + arguments[1] + ").len * sizeof(*(" + arguments[1] + ").ptr)"
                    + " && (uintptr_t)(" + arguments[1] + ").ptr < (uintptr_t)(" + arguments[0] + ").ptr + (uintptr_t)(" + arguments[0] + ").len * sizeof(*(" + arguments[0] + ").ptr);");
                break;
            case IrTyper.PtrAlignedIntrinsic:
                Statement(destination + " = (((uintptr_t)(" + arguments[0] + ") & (" + arguments[1] + " - 1)) == 0);");
                break;
            case IrTyper.DynIsNullIntrinsic:
                TypeNode tested = module.Types[IrTyper.OfOperand(module, _body, _body.Args[rvalue.Args.Start]).Index];
                Statement(destination + " = " + (tested.Kind switch
                {
                    TypeKind.Closure => "(" + arguments[0] + ").fn == 0;",
                    TypeKind.Dyn when !IrTypes.IsThinDyn(module, tested) => "(" + arguments[0] + ").table == 0;",
                    _ => arguments[0] + " == 0;",
                }));
                break;
            case IrTyper.AtomicLoadIntrinsic:
                Atomic("CD_ATOMIC_LOAD", rvalue, arguments[0] + ", &(" + destination + ")");
                break;
            case IrTyper.AtomicStoreIntrinsic:
                Atomic("CD_ATOMIC_STORE", rvalue, string.Join(", ", arguments));
                break;
            case IrTyper.AtomicExchangeIntrinsic:
                Atomic("CD_ATOMIC_EXCHANGE", rvalue, string.Join(", ", arguments) + ", &(" + destination + ")");
                break;
            case IrTyper.AtomicCompareExchangeIntrinsic:
                Atomic("CD_ATOMIC_CAS", rvalue, string.Join(", ", arguments) + ", &(" + destination + ")");
                break;
            case IrTyper.AtomicAddIntrinsic:
                Atomic("CD_ATOMIC_ADD", rvalue, string.Join(", ", arguments) + ", &(" + destination + ")");
                break;
            case IrTyper.AtomicSubtractIntrinsic:
                Atomic("CD_ATOMIC_SUB", rvalue, string.Join(", ", arguments) + ", &(" + destination + ")");
                break;
            case IrTyper.AtomicAndIntrinsic:
                Atomic("CD_ATOMIC_AND", rvalue, string.Join(", ", arguments) + ", &(" + destination + ")");
                break;
            case IrTyper.AtomicOrIntrinsic:
                Atomic("CD_ATOMIC_OR", rvalue, string.Join(", ", arguments) + ", &(" + destination + ")");
                break;
            case IrTyper.AtomicFenceIntrinsic:
                state.UsesAtomics = true;
                Statement("CD_ATOMIC_FENCE();");
                break;
            case IrTyper.Utf8NextIntrinsic:
                state.UsesUtf8Next = true;
                Statement(destination + " = cd_utf8_next(" + arguments[0] + ", " + arguments[1] + ");");
                break;
            default:
                throw new NotSupportedException("the intrinsic " + module.Strings[rvalue.Aux] + " is not supported at this stage");
        }
    }

    private void Atomic(string macro, Rvalue rvalue, string arguments)
    {
        state.UsesAtomics = true;
        TypeId target = IrTyper.OfOperand(module, _body, _body.Args[rvalue.Args.Start]);
        var held = new TypeId(module.Types[target.Index].A);
        Statement(macro + "(" + CTypes.Spell(module, names, held) + ", " + arguments + ");");
    }

    private bool IsVoidResult(TypeId result) => module.Types[module.Types[result.Index].A].Kind == TypeKind.Void;

    private string HasPayloadText(PlaceId place)
    {
        TypeId type = IrTyper.OfPlace(module, _body, place);
        if (module.Types[type.Index].Kind != TypeKind.Result)
        {
            return Place(place) + ".has";
        }

        return "(" + Place(place) + (IsVoidResult(type) ? string.Empty : ".err") + " == 0)";
    }

    private void WriteSlice(Rvalue rvalue, string destination, string cType)
    {
        TypeId container = IrTyper.OfPlace(module, _body, rvalue.Place);
        string baseText = Place(rvalue.Place) + (module.Types[container.Index].Kind == TypeKind.Array ? (EndsInImportedArray(rvalue.Place) ? string.Empty : ".e") : ".ptr");
        string start = OperandText(rvalue.A);
        Statement(destination + " = (" + cType + "){ " + start + " == 0 ? " + baseText + " : " + baseText + " + " + start + ", "
            + "(int32_t)(" + OperandText(rvalue.B) + " - " + start + ") };");
    }

    private void WriteAlloca(Rvalue rvalue, string destination)
    {
        state.UsesAlloca = true;
        string element = CTypes.Spell(module, names, rvalue.Type);
        string bytes = "(size_t)(" + OperandText(rvalue.A) + ") * sizeof(" + element + ")";
        Statement(destination + " = (" + element + "*)cd_alloca(" + bytes + ", _Alignof(" + element + "));");
        var init = (AllocaInit)rvalue.Aux;
        if (init != AllocaInit.Undef)
        {
            Statement("__builtin_memset(" + destination + ", " + (init == AllocaInit.Zero ? "0" : AllocaFill) + ", " + bytes + ");");
        }
    }

    private string AggregateText(Rvalue rvalue, string cType)
    {
        TypeNode node = module.Types[rvalue.Type.Index];
        var text = new StringBuilder("(" + cType + "){ ");
        if (node.Kind == TypeKind.Slice)
        {
            return text.Append(".ptr = ").Append(OperandText(_body.Args[rvalue.Args.Start]))
                .Append(", .len = ").Append(OperandText(_body.Args[rvalue.Args.Start + 1])).Append(" }").ToString();
        }

        if (node.Kind == TypeKind.Array)
        {
            text.Append("{ ");
            for (int i = 0; i < rvalue.Args.Count; i++)
            {
                text.Append(i > 0 ? ", " : string.Empty).Append(OperandText(_body.Args[rvalue.Args.Start + i]));
            }

            return text.Append(" } }").ToString();
        }

        StructDecl declaration = module.Structs[node.A];
        string[] fieldNames = CStructWriter.FieldNames(module, declaration);
        bool first = true;
        for (int i = 0; i < rvalue.Args.Count; i++)
        {
            if (module.Types[module.Fields[declaration.Fields.Start + i].Type.Index].Kind == TypeKind.Void)
            {
                continue;
            }

            text.Append(first ? string.Empty : ", ").Append('.').Append(fieldNames[i]).Append(" = ")
                .Append(OperandText(_body.Args[rvalue.Args.Start + i]));
            first = false;
        }

        return text.Append(first ? "0 }" : " }").ToString();
    }

    private string LenText(Rvalue rvalue)
    {
        TypeId measured = IrTyper.OfPlace(module, _body, rvalue.Place);
        TypeNode node = module.Types[measured.Index];
        return node.Kind == TypeKind.Array ? "((int32_t)" + node.B + ")" : Place(rvalue.Place) + ".len";
    }

    private void Statement(string text) => _text.Append(Indent).Append(text).Append('\n');

    private bool Emulated(TypeKind kind) => module.Target is { NativeInt128: false } && kind is TypeKind.I128 or TypeKind.U128;

    private static string WideName(TypeKind kind) => kind == TypeKind.I128 ? "cd_i128" : "cd_u128";

    private void WriteWideBinop(BinOp op, ArithMode mode, TypeKind kind, string destination, string a, string b, TypeKind countKind, SourceSpan span)
    {
        string type = WideName(kind);
        if (op >= BinOp.Eq)
        {
            Statement(destination + " = (" + type + "_cmp(" + a + ", " + b + ") " + CompareOperator(op) + " 0);");
            return;
        }

        if (op is BinOp.Add or BinOp.Sub or BinOp.Mul && mode == ArithMode.Trap)
        {
            Statement("if (__builtin_expect(" + type + "_" + WideOperation(op) + "_overflow(" + a + ", " + b + ", &" + destination + "), 0)) " + PanicCall(IntegerOverflow, span));
            return;
        }

        if (op is BinOp.Shl or BinOp.Shr)
        {
            string count = Emulated(countKind) ? "(" + b + ").lo" : b;
            Statement(destination + " = " + type + "_" + WideOperation(op) + "(" + a + ", " + ShiftCount(count, IrTypes.BitWidth(kind, module.Target!.Value)) + ");");
            return;
        }

        Statement(destination + " = " + type + "_" + WideOperation(op) + "(" + a + ", " + b + ");");
    }

    private static string WideOperation(BinOp op) => op switch
    {
        BinOp.Add => "add",
        BinOp.Sub => "sub",
        BinOp.Mul => "mul",
        BinOp.Div => "div",
        BinOp.Rem => "rem",
        BinOp.Shl => "shl",
        BinOp.Shr => "shr",
        BinOp.And => "and",
        BinOp.Or => "or",
        _ => "xor",
    };

    private string WideConversion(string value, TypeKind from, TypeKind to, string targetType)
    {
        if (!Emulated(to))
        {
            return "(" + targetType + ")(" + value + ").lo";
        }

        if (Emulated(from))
        {
            return from == to ? value : to == TypeKind.I128 ? "cd_i128_of(" + value + ")" : "cd_i128_bits(" + value + ")";
        }

        return WideName(to) + (IrTypes.IsSigned(from, module.Target) ? "_from_i64((int64_t)" : "_from_u64((uint64_t)") + value + ")";
    }

    private string Negative(string value, TypeKind kind) =>
        !Emulated(kind) ? "(" + value + " < 0)" : kind == TypeKind.I128 ? "cd_i128_negative(" + value + ")" : "false";

    private void WriteWideCast(Rvalue rvalue, string destination, string cType, string a, TypeId sourceType, TypeKind from, TypeKind to, SourceSpan span)
    {
        Statement(destination + " = " + WideConversion(a, from, to, cType) + ";");
        if (rvalue.Mode != ArithMode.Trap || Fits(from, to))
        {
            return;
        }

        string back = Emulated(from)
            ? WideConversion(destination, to, from, CTypes.Spell(module, names, sourceType))
            : "(" + CTypes.Spell(module, names, sourceType) + ")(" + destination + ").lo";
        string changed = Emulated(from) ? "(" + WideName(from) + "_cmp(" + back + ", " + a + ") != 0)" : "(" + back + " != " + a + ")";
        bool fromSigned = IrTypes.IsSigned(from, module.Target);
        bool toSigned = IrTypes.IsSigned(to, module.Target);
        string signCheck = fromSigned == toSigned ? string.Empty : " || " + (fromSigned ? Negative(a, from) : Negative(destination, to));
        Statement("if (__builtin_expect((" + changed + signCheck + "), 0)) " + PanicCall(CastTruncated, span));
    }

    private void WriteBinop(Rvalue rvalue, string destination, string cType, SourceSpan span)
    {
        var op = (BinOp)rvalue.Op;
        string a = OperandText(rvalue.A);
        string b = OperandText(rvalue.B);
        TypeKind operandKind = KindOf(IrTyper.OfOperand(module, _body, rvalue.A));
        if (operandKind == TypeKind.F16)
        {
            WriteHalfBinop(op, destination, HalfToFloat(a), HalfToFloat(b));
            return;
        }

        if (operandKind == TypeKind.Ptr && op < BinOp.Eq)
        {
            Statement(destination + " = (" + cType + ")(" + a + " " + (op == BinOp.Add ? "+" : "-") + " " + b + ");");
            return;
        }

        if (Emulated(operandKind))
        {
            WriteWideBinop(op, rvalue.Mode, operandKind, destination, a, b, KindOf(IrTyper.OfOperand(module, _body, rvalue.B)), span);
            return;
        }

        if (op >= BinOp.Eq)
        {
            Statement(destination + " = (" + a + " " + CompareOperator(op) + " " + b + ");");
            return;
        }

        if (op is >= BinOp.FAdd and <= BinOp.FRem)
        {
            string expression = op == BinOp.FRem
                ? (operandKind == TypeKind.F32 ? "__builtin_fmodf(" : "__builtin_fmod(") + a + ", " + b + ")"
                : a + " " + (op == BinOp.FAdd ? "+" : op == BinOp.FSub ? "-" : op == BinOp.FMul ? "*" : "/") + " " + b;
            Statement(destination + " = (" + cType + ")(" + expression + ");");
            return;
        }

        if (operandKind == TypeKind.Bool)
        {
            Statement(destination + " = (" + cType + ")(" + a + " " + BitwiseOperator(op) + " " + b + ");");
            return;
        }

        string unsignedType = CTypes.Unsigned(operandKind);
        int width = IrTypes.BitWidth(operandKind, module.Target!.Value);
        TypeKind countKind = KindOf(IrTyper.OfOperand(module, _body, rvalue.B));
        if (op is BinOp.Shl or BinOp.Shr && Emulated(countKind))
        {
            b = "(" + b + ").lo";
        }

        switch (op)
        {
            case BinOp.Add or BinOp.Sub or BinOp.Mul:
                WriteArithmetic(op, rvalue.Mode, destination, cType, unsignedType, a, b, span);
                break;
            case BinOp.Div:
                Statement(destination + " = (" + cType + ")(" + a + " / " + b + ");");
                break;
            case BinOp.Rem:
                Statement(destination + " = (" + cType + ")(" + a + " % " + b + ");");
                break;
            case BinOp.Shl:
                Statement(destination + " = (" + cType + ")((" + unsignedType + ")" + a + " << " + ShiftCount(b, width) + ");");
                break;
            case BinOp.Shr:
                Statement(destination + " = (" + cType + ")(" + a + " >> " + ShiftCount(b, width) + ");");
                break;
            default:
                Statement(destination + " = (" + cType + ")(" + a + " " + BitwiseOperator(op) + " " + b + ");");
                break;
        }
    }

    private static string HalfToFloat(string value) => "cd_f16_to_f32(" + value + ")";

    private static string FloatToHalf(string value) => "cd_f16_from_f64((double)" + value + ")";

    private void WriteHalfBinop(BinOp op, string destination, string a, string b)
    {
        if (op >= BinOp.Eq)
        {
            Statement(destination + " = (" + a + " " + CompareOperator(op) + " " + b + ");");
            return;
        }

        string expression = op switch
        {
            BinOp.Rem or BinOp.FRem => "cd_f16_rem(" + a + ", " + b + ")",
            BinOp.Add or BinOp.FAdd => a + " + " + b,
            BinOp.Sub or BinOp.FSub => a + " - " + b,
            BinOp.Mul or BinOp.FMul => a + " * " + b,
            _ => a + " / " + b,
        };
        Statement(destination + " = " + FloatToHalf("(float)(" + expression + ")") + ";");
    }

    private static string ShiftCount(string count, int width) => "((uint32_t)(" + count + ") & " + (width - 1) + "u)";

    private static string CompareOperator(BinOp op) => op switch
    {
        BinOp.Eq or BinOp.FEq => "==",
        BinOp.Ne or BinOp.FNe => "!=",
        BinOp.Lt or BinOp.FLt => "<",
        BinOp.Le or BinOp.FLe => "<=",
        BinOp.Gt or BinOp.FGt => ">",
        _ => ">=",
    };

    private static string BitwiseOperator(BinOp op) => op switch
    {
        BinOp.And => "&",
        BinOp.Or => "|",
        _ => "^",
    };

    private static string ArithmeticOperator(BinOp op) => op switch
    {
        BinOp.Add => "+",
        BinOp.Sub => "-",
        _ => "*",
    };

    private static string OverflowBuiltin(BinOp op) => op switch
    {
        BinOp.Add => "__builtin_add_overflow",
        BinOp.Sub => "__builtin_sub_overflow",
        _ => "__builtin_mul_overflow",
    };

    private void WriteArithmetic(BinOp op, ArithMode mode, string destination, string cType, string unsignedType, string a, string b, SourceSpan span)
    {
        string symbol = ArithmeticOperator(op);
        switch (mode)
        {
            case ArithMode.Trap:
                Statement("if (__builtin_expect(" + OverflowBuiltin(op) + "(" + a + ", " + b + ", &" + destination + "), 0)) " + PanicCall(IntegerOverflow, span));
                break;
            case ArithMode.Wrap:
                Statement(destination + " = (" + cType + ")(" + unsignedType + ")((" + unsignedType + ")" + a + " " + symbol + " (" + unsignedType + ")" + b + ");");
                break;
            default:
                Statement(destination + " = (" + cType + ")(" + a + " " + symbol + " " + b + ");");
                break;
        }
    }

    private void WriteUnop(Rvalue rvalue, string destination, string cType, TypeKind kind, SourceSpan span)
    {
        string a = OperandText(rvalue.A);
        if (kind == TypeKind.F16)
        {
            Statement(destination + " = cd_f16_neg(" + a + ");");
            return;
        }

        if (Emulated(kind) && (UnOp)rvalue.Op is not (UnOp.Not or UnOp.FNeg))
        {
            string type = WideName(kind);
            string zero = type + "_from_u64(0)";
            if ((UnOp)rvalue.Op == UnOp.BitNot)
            {
                Statement(destination + " = " + type + "_not(" + a + ");");
            }
            else if (rvalue.Mode == ArithMode.Trap)
            {
                Statement("if (__builtin_expect(" + type + "_sub_overflow(" + zero + ", " + a + ", &" + destination + "), 0)) " + PanicCall(IntegerOverflow, span));
            }
            else
            {
                Statement(destination + " = " + type + "_sub(" + zero + ", " + a + ");");
            }

            return;
        }

        switch ((UnOp)rvalue.Op)
        {
            case UnOp.Not:
                Statement(destination + " = !" + a + ";");
                break;
            case UnOp.BitNot:
                Statement(destination + " = (" + cType + ")(~" + a + ");");
                break;
            case UnOp.FNeg:
                Statement(destination + " = (" + cType + ")(-" + a + ");");
                break;
            default:
                string unsignedType = CTypes.Unsigned(kind);
                switch (rvalue.Mode)
                {
                    case ArithMode.Trap:
                        Statement("if (__builtin_expect(__builtin_sub_overflow((" + cType + ")0, " + a + ", &" + destination + "), 0)) " + PanicCall(IntegerOverflow, span));
                        break;
                    case ArithMode.Wrap:
                        Statement(destination + " = (" + cType + ")(" + unsignedType + ")(0u - (" + unsignedType + ")" + a + ");");
                        break;
                    default:
                        Statement(destination + " = (" + cType + ")(-" + a + ");");
                        break;
                }

                break;
        }
    }

    private void WriteCast(Rvalue rvalue, string destination, string cType, SourceSpan span)
    {
        var kind = (CastKind)rvalue.Op;
        string a = OperandText(rvalue.A);
        switch (kind)
        {
            case CastKind.PtrPtr when AdapterOf(rvalue) is { } adapter:
                Statement(destination + " = " + adapter + ";");
                return;
            case CastKind.PtrPtr when CrossesFunctionAndObject(rvalue.A, rvalue.Type):
                Statement(destination + " = (" + cType + ")(uintptr_t)" + a + ";");
                return;
            case CastKind.PtrPtr:
            case CastKind.PtrInt:
            case CastKind.IntPtr:
            case CastKind.IntEnum:
            case CastKind.EnumInt:
                Statement(destination + " = (" + cType + ")" + a + ";");
                return;
            case CastKind.SlicePtr:
                Statement(destination + " = " + a + ".ptr;");
                return;
            case CastKind.DynUp:
                TypeId sourceContract = new(module.Types[IrTyper.OfOperand(module, _body, rvalue.A).Index].A);
                TypeId targetContract = new(module.Types[rvalue.Type.Index].A);
                int extendedSlot = IrTypes.FlatMethods(module, sourceContract).Count + IrTypes.ExtendedInterfaces(module, sourceContract).IndexOf(targetContract);
                Statement(destination + " = (cd_dyn){ " + a + ".self, (const cd_slot*)" + a + ".table[" + extendedSlot + "].up };");
                return;
            case CastKind.Bitcast:
                string reinterpreted = CTypes.Spell(module, names, IrTyper.OfOperand(module, _body, rvalue.A));
                if (reinterpreted == cType)
                {
                    Statement(destination + " = " + a + ";");
                }
                else
                {
                    Statement("{ " + reinterpreted + " cd_from = " + a + "; __builtin_memcpy(&(" + destination + "), &cd_from, sizeof(" + destination + ")); }");
                }

                return;
            case CastKind.IntFloat or CastKind.FloatFloat when KindOf(rvalue.Type) == TypeKind.F16:
                TypeKind source = KindOf(IrTyper.OfOperand(module, _body, rvalue.A));
                string widened = Emulated(source) ? WideName(source) + "_to_double(" + a + ")" : a;
                string narrowed = source == TypeKind.F16 ? a : FloatToHalf(widened);
                Statement(destination + " = " + narrowed + ";");
                return;
            case CastKind.FloatFloat
                when KindOf(IrTyper.OfOperand(module, _body, rvalue.A)) == TypeKind.F16:
                Statement(destination + " = (" + cType + ")" + HalfToFloat(a) + ";");
                return;
            case CastKind.IntFloat when Emulated(KindOf(IrTyper.OfOperand(module, _body, rvalue.A))):
                TypeKind wide = KindOf(IrTyper.OfOperand(module, _body, rvalue.A));
                Statement(destination + " = (" + cType + ")" + WideName(wide) + (KindOf(rvalue.Type) == TypeKind.F32 ? "_to_float(" : "_to_double(") + a + ");");
                return;
            case CastKind.IntFloat:
            case CastKind.FloatFloat:
                Statement(destination + " = (" + cType + ")" + a + ";");
                return;
            case CastKind.FloatInt:
                WriteFloatToInt(rvalue, destination, a, span);
                return;
            case CastKind.ErrorError:
                Statement(destination + " = " + a + ";");
                return;
            case CastKind.EnumError:
                Statement(destination + " = " + ErrorHelper("from", IrTyper.OfOperand(module, _body, rvalue.A)) + "(" + a + ");");
                return;
            case CastKind.ErrorEnum:
                Statement(destination + " = " + ErrorHelper("to", rvalue.Type) + "(" + a + ");");
                return;
            case CastKind.IntInt:
                break;
            default:
                throw new NotSupportedException("the cast " + kind + " is not supported at this stage");
        }

        TypeId sourceType = IrTyper.OfOperand(module, _body, rvalue.A);
        TypeKind from = KindOf(sourceType);
        TypeKind to = KindOf(rvalue.Type);
        if (Emulated(from) || Emulated(to))
        {
            WriteWideCast(rvalue, destination, cType, a, sourceType, from, to, span);
            return;
        }

        Statement(destination + " = (" + cType + ")" + a + ";");
        if (rvalue.Mode == ArithMode.Trap && !Fits(from, to))
        {
            string source = CTypes.Spell(module, names, sourceType);
            bool fromSigned = IrTypes.IsSigned(from, module.Target);
            bool toSigned = IrTypes.IsSigned(to, module.Target);
            string signCheck = fromSigned == toSigned ? string.Empty : fromSigned ? " || (" + a + " < 0)" : " || (" + destination + " < 0)";
            Statement("if (__builtin_expect((((" + source + ")" + destination + " != " + a + ")" + signCheck + "), 0)) " + PanicCall(CastTruncated, span));
        }
    }

    private void WriteFloatToInt(Rvalue rvalue, string destination, string a, SourceSpan span)
    {
        TypeId sourceType = IrTyper.OfOperand(module, _body, rvalue.A);
        bool trap = rvalue.Mode == ArithMode.Trap;
        TypeKind source = KindOf(sourceType);
        if (source == TypeKind.F16)
        {
            a = HalfToFloat(a);
            source = TypeKind.F32;
        }

        string from = IrTypes.Name(source);
        string to = IrTypes.Name(KindOf(rvalue.Type));
        state.FloatCasts.Add((from, to, trap));
        string name = "cd_f2i_" + (trap ? "trap" : "wrap") + "_" + from + "_" + to;
        if (trap)
        {
            state.UsesPanic = true;
            Statement(destination + " = " + name + "(" + a + ", " + CConstants.StringLiteral(Encoding.UTF8.GetBytes(DisplayPath(span))) + ", " + span.Line + ");");
        }
        else
        {
            Statement(destination + " = " + name + "(" + a + ");");
        }
    }

    private bool Fits(TypeKind from, TypeKind to)
    {
        Target target = module.Target!.Value;
        bool fromSigned = IrTypes.IsSigned(from, target);
        bool toSigned = IrTypes.IsSigned(to, target);
        int fromBits = IrTypes.BitWidth(from, target);
        int toBits = IrTypes.BitWidth(to, target);
        if (fromSigned == toSigned)
        {
            return toBits >= fromBits;
        }

        return !fromSigned && toBits > fromBits;
    }

    private void WriteTerminator(Terminator terminator)
    {
        Line(terminator.Span);
        switch (terminator.Kind)
        {
            case TermKind.Goto:
                Statement("goto bb" + terminator.Then.Index + ";");
                break;
            case TermKind.Branch:
                Statement("if (" + OperandText(terminator.Operand) + ") goto bb" + terminator.Then.Index + "; else goto bb" + terminator.Else.Index + ";");
                break;
            case TermKind.Switch:
                var cases = new StringBuilder("switch (" + OperandText(terminator.Operand) + ") { ");
                for (int i = 0; i < terminator.Cases.Count; i++)
                {
                    SwitchCase item = _body.SwitchCases[terminator.Cases.Start + i];
                    cases.Append("case ").Append(CConstants.Initializer(module, names, state, item.Value)).Append(": goto bb").Append(item.Target.Index).Append("; ");
                }

                Statement(cases.Append("default: goto bb").Append(terminator.Else.Index).Append("; }").ToString());
                break;
            case TermKind.Return:
                if (IrTypes.InterruptKindOf(module, _function) is not null)
                {
                    Statement(TraceRestoreMarker);
                }

                Statement(terminator.Operand.IsNone ? "return;" : "return " + OperandText(terminator.Operand) + ";");
                break;
            case TermKind.Unreachable:
                Statement(terminator.Mode == UnreachableMode.Assume ? "__builtin_unreachable();" : PanicCall(Unreachable, terminator.Span));
                break;
            case TermKind.Panic:
                state.UsesPanic = true;
                Statement("{");
                Statement(CTypes.Spell(module, names, IrTyper.OfOperand(module, _body, terminator.Operand)) + " message = " + OperandText(terminator.Operand) + ";");
                Line(terminator.Span);
                Statement("cd_panic(message.ptr, message.len, " + CConstants.StringLiteral(Encoding.UTF8.GetBytes(DisplayPath(terminator.Span))) + ", " + terminator.Span.Line + ");");
                Statement("}");
                break;
            default:
                throw new NotSupportedException("the terminator " + terminator.Kind + " is not supported at this stage");
        }
    }
}
