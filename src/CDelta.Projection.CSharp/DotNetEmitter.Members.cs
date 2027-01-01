using System.Globalization;
using System.Text;
using CDelta.Ir;

namespace CDelta.Projection.CSharp;

internal sealed partial class DotNetEmitter
{
    private const string TrampolinePrefix = "trampoline:";
    private const string OnceSuffix = "Once";
    private const string HandleLocal = "cdHandle";
    private const string ValuesSuffix = "Values";
    private const string ErasedPrefix = "Cd";
    private const string ErasureSuffix = "Erased";

    private sealed record TrampolineShape(
        TypeId Returned,
        string ReturnType,
        List<string> Visible,
        List<string> Parameters,
        List<string> Prelude,
        List<string> Owned,
        List<string> Invoked,
        List<string> After,
        List<string> Emptied);

    protected override string EmitDelegateType(FunctionShape shape, ParamShape item) => EmitDelegate(shape, item);

    private string EmitCallback(FunctionShape shape, ParamShape item)
    {
        string name = EmitDelegate(shape, item);
        string target = "GCHandle.FromIntPtr((nint)" + ContextLocal + ").Target!";
        string held = item.TypedTableCallbackParams > 0 ? ErasedPrefix + name : name;
        EmitTrampoline(shape, item, name + TrampolineSuffix, [Cast(held, target)], []);
        return name;
    }

    private string EmitDelegate(FunctionShape shape, ParamShape item)
    {
        string name = CallbackName(shape, item);
        if (!_helpers.Add(DelegatePrefix + name))
        {
            return name;
        }

        EmitCalls();
        TrampolineShape trampoline = ShapeTrampoline(item);
        bool generic = item.TypedTableCallbackParams > 0;
        var block = new ProjectionTypeBlock("delegate", Spelled(name, item));
        string parameters = string.Join(", ", trampoline.Visible);
        block.Source.Add(
            Indent + Access + " unsafe delegate " + trampoline.ReturnType + " " + Spelled(name, item)
            + "(" + parameters + ")" + (generic ? TypedTableConstraint : string.Empty) + ";");
        _blocks.Add(block);
        if (generic)
        {
            EmitErasure(shape, item, name);
        }

        return name;
    }

    private void EmitErasure(FunctionShape shape, ParamShape item, string name)
    {
        EmitTableValues();
        TrampolineShape erased = ShapeTrampoline(item, erased: true);
        string parameters = string.Join(", ", erased.Visible);
        var block = new ProjectionTypeBlock("delegate", ErasedPrefix + name) { Surfaced = false };
        block.Source.Add(Indent + "internal unsafe delegate " + erased.ReturnType + " " + ErasedPrefix + name + "(" + parameters + ");");
        _blocks.Add(block);
        SigNode sig = _module.Sigs[_module.Types[item.Type.Index].A];
        int[] encoded = _module.TypeLists[sig.Params.Index];
        var arguments = new List<string>();
        for (int i = 0; i < encoded.Length; i++)
        {
            CallbackParamShape role = item.CallbackParams![i];
            if (i == item.ContextIndex || role.Role == CallbackParamRole.Count)
            {
                continue;
            }

            string argument = DeclaredName(role, i);
            arguments.Add(role.Role switch
            {
                CallbackParamRole.TypedTable => TypedTableValue("(void*)" + argument),
                CallbackParamRole.Out => "out " + argument,
                CallbackParamRole.StructRef or CallbackParamRole.Typed => (role.ConstPointee ? "in " : "ref ") + argument,
                _ => argument,
            });
        }

        string held = arguments.Exists(argument => argument.EndsWith(CallbackLocalName, StringComparison.Ordinal)) ? ErasedPrefix + CallbackLocalName : CallbackLocalName;
        string indent = Indent + Indent;
        var text = new StringBuilder();
        text.Append(indent).Append("internal static ").Append(ErasedPrefix).Append(name).Append(' ').Append(name).Append(ErasureSuffix).Append('<').Append(TypeParameter).Append(">(").Append(Spelled(name, item)).Append(' ').Append(held).Append(')').Append(TypedTableConstraint).Append('\n');
        text.Append(indent).Append("{\n");
        text.Append(indent + Indent).Append("return (").Append(parameters).Append(") => ").Append(held).Append('(').Append(string.Join(", ", arguments)).Append(");\n");
        text.Append(indent).Append('}');
        _apiMembers.Add((shape.Key, text.ToString(), string.Empty));
    }

    private string EmitOnceTrampoline(FunctionShape shape, ParamShape item, string delegateName)
    {
        string owner = CallbackOwner(shape).Replace(".", string.Empty, StringComparison.Ordinal);
        string parameter = Analysis.ParameterName(shape.Key, item.Name, item.Index);
        string name = owner + Capitalize(parameter) + OnceSuffix + TrampolineSuffix;
        List<ParamShape> shared = OnceCallbacks(shape, item.Context);
        int position = shared.FindIndex(callback => callback.Index == item.Index);
        string target = shared.Count == 1
            ? HandleLocal + ".Target!"
            : "((object[])" + HandleLocal + ".Target!)["
                + position.ToString(CultureInfo.InvariantCulture) + "]";
        bool last = shape.Params[item.Context].Callback == item.Index;
        EmitTrampoline(
            shape,
            item,
            name,
            [Cast(delegateName, target)],
            last ? [HandleLocal + ".Free();"] : [],
            "GCHandle " + HandleLocal + " = GCHandle.FromIntPtr((nint)" + ContextLocal + ");");
        return name;
    }

    private string EmitCopiedTrampoline(FunctionShape shape, ParamShape item, string delegateName)
    {
        string owner = CallbackOwner(shape).Replace(".", string.Empty, StringComparison.Ordinal);
        string name = owner + Capitalize(Analysis.ParameterName(shape.Key, item.Name, item.Index)) + CopiedSuffix + TrampolineSuffix;
        EmitTrampoline(
            shape,
            item,
            name,
            [Cast(delegateName, HandleLocal + ".Target!")],
            [HandleLocal + ".Free();"],
            "GCHandle " + HandleLocal + " = GCHandle.FromIntPtr(*(nint*)" + ContextLocal + ");");
        return name;
    }

    private static string Cast(string delegateName, string target) =>
        delegateName + " " + CallbackLocalName + " = (" + delegateName + ")" + target + ";";

    private static List<ParamShape> OnceCallbacks(FunctionShape shape, int context) =>
        [.. shape.Params.Where(item =>
            item.Role == ParamRole.Callback && item.Scope == CallbackScope.Once && item.Context == context)];

    private TrampolineShape ShapeTrampoline(ParamShape item, bool erased = false)
    {
        SigNode sig = _module.Sigs[_module.Types[item.Type.Index].A];
        int[] encoded = _module.TypeLists[sig.Params.Index];
        TypeId returned = sig.Return;
        bool voidReturn = _module.Types[returned.Index].Kind is TypeKind.Void or TypeKind.NoReturn;
        bool stops = item.Stop.Length > 0;
        string returnType = stops ? "bool" : IsMappedValue(returned) ? Mapped(returned) : Projected(returned);
        var visible = new List<string>();
        var trampolineParameters = new List<string>();
        var invoked = new List<string>();
        var prelude = new List<string>();
        var owned = new List<string>();
        var after = new List<string>();
        var emptied = new List<string>();
        for (int i = 0; i < encoded.Length; i++)
        {
            TypeId type = SigParam.Decode(encoded[i]).Type;
            string argument = ArgumentPrefix + i.ToString(CultureInfo.InvariantCulture);
            CallbackParamShape role = item.CallbackParams![i];
            if (i == item.ContextIndex)
            {
                trampolineParameters.Add("void* " + ContextLocal);
                continue;
            }

            trampolineParameters.Add(Raw(type) + " " + argument);
            string declared = DeclaredName(role, i);
            switch (role.Role)
            {
                case CallbackParamRole.Count:
                    break;
                case CallbackParamRole.TextSpan:
                    string decoded = argument + TextsSuffix;
                    prelude.Add("string?[] " + decoded + " = new string?[" + argument + " == null ? 0 : " + CallbackLength(sig, role) + "];");
                    prelude.Add("for (int i = 0; i < " + decoded + ".Length; i++)");
                    prelude.Add("{");
                    prelude.Add(Indent + decoded + "[i] = " + ApiName + "." + TextHelper(true) + "((byte*)" + argument + "[i]);");
                    prelude.Add("}");
                    prelude.Add(string.Empty);
                    visible.Add("string?[] " + declared);
                    invoked.Add(decoded);
                    break;
                case CallbackParamRole.Text:
                    visible.Add("string" + (role.Optional ? "?" : string.Empty) + " " + declared);
                    invoked.Add(ApiName + "." + TextHelper(role.Optional) + "((byte*)" + argument + ")");
                    break;
                case CallbackParamRole.StructRef:
                    string modifier = role.ConstPointee ? "in " : "ref ";
                    visible.Add(modifier + Mapped(PointeeOf(type)) + " " + declared);
                    invoked.Add(modifier + (IsProjectedStruct(PointeeOf(type)) ? "Unsafe.AsRef<" + Mapped(PointeeOf(type)) + ">(" + argument + ")" : "*" + ToMapped(type, argument)));
                    break;
                case CallbackParamRole.Sequence when role.Table >= 0:
                    TableShape element = Analysis.Tables[role.Table];
                    string values = argument + ValuesSuffix;
                    prelude.Add(element.InterfaceName + "[] " + values + " = new " + element.InterfaceName + "[" + argument + " == null ? 0 : " + CallbackLength(sig, role) + "];");
                    prelude.Add("for (int i = 0; i < " + values + ".Length; i++)");
                    prelude.Add("{");
                    prelude.Add(Indent + values + "[i] = " + element.BridgeName + ".FromRaw(" + argument + "[i]);");
                    prelude.Add("}");
                    prelude.Add(string.Empty);
                    visible.Add("ReadOnlySpan<" + element.InterfaceName + "> " + declared);
                    invoked.Add(values);
                    break;
                case CallbackParamRole.Sequence:
                    visible.Add(CallbackSpanType(type, role) + " " + declared);
                    invoked.Add(CallbackSpan(sig, type, role, argument));
                    break;
                case CallbackParamRole.Out:
                    string outType = CallbackOutType(type, role);
                    string local = OutPrefix + i.ToString(CultureInfo.InvariantCulture);
                    visible.Add("out " + outType + " " + declared);
                    if (role.Owned)
                    {
                        owned.Add(outType + " " + local + " = default;");
                    }
                    else
                    {
                        prelude.Add(outType + " " + local + " = default!;");
                    }

                    invoked.Add("out " + local);
                    after.AddRange(CallbackStore(type, role, argument, local));
                    emptied.AddRange(CallbackEmptied(type, role, argument, local));
                    break;
                case CallbackParamRole.Handle:
                    visible.Add(OwnerName(role.Owner) + (role.Optional ? "?" : string.Empty) + " " + declared);
                    invoked.Add(CallbackHandle(role, argument));
                    break;
                case CallbackParamRole.Table:
                    TableShape held = Analysis.Tables[role.Table];
                    visible.Add(held.InterfaceName + " " + declared);
                    invoked.Add(held.BridgeName + ".FromRaw(" + argument + ")");
                    break;
                case CallbackParamRole.Typed:
                    string typedModifier = role.ConstPointee ? "in " : "ref ";
                    visible.Add(typedModifier + "byte " + declared);
                    invoked.Add(typedModifier + "Unsafe.AsRef<byte>((void*)" + argument + ")");
                    break;
                case CallbackParamRole.TypedTable:
                    visible.Add((erased ? "nint" : TypeParameter) + " " + declared);
                    invoked.Add("(nint)" + argument);
                    break;
                default:
                    visible.Add((IsMappedValue(type) ? Mapped(type) : Projected(type)) + " " + declared);
                    invoked.Add(IsMappedValue(type) ? ToMapped(type, argument) : IsProjectedEnum(_module.Types[type.Index]) ? "(" + Projected(type) + ")" + argument : argument);
                    break;
            }
        }

        return new TrampolineShape(
            returned, returnType, visible, trampolineParameters, prelude, owned, invoked, after, emptied);
    }

    private void EmitTrampoline(
        FunctionShape shape,
        ParamShape item,
        string name,
        IReadOnlyList<string> target,
        IReadOnlyList<string> release,
        string prologue = "")
    {
        if (!_helpers.Add(TrampolinePrefix + name))
        {
            return;
        }

        _apiMembers.Add((shape.Key, TrampolineText(item, name, target, release, prologue), string.Empty));
    }

    private string TrampolineText(
        ParamShape item,
        string name,
        IReadOnlyList<string> target,
        IReadOnlyList<string> release,
        string prologue)
    {
        TrampolineShape trampoline = ShapeTrampoline(item, erased: true);
        TypeId returned = trampoline.Returned;
        bool voidReturn = _module.Types[returned.Index].Kind is TypeKind.Void or TypeKind.NoReturn;
        string call = CallbackLocalName + "(" + string.Join(", ", trampoline.Invoked) + ")";
        string rawReturn = Raw(returned);
        var body = new List<string>();
        if (trampoline.After.Count > 0)
        {
            body.Add((voidReturn ? string.Empty : trampoline.ReturnType + " " + ResultLocal + " = ") + call + ";");
            if (!voidReturn)
            {
                body.AddRange(FailedStatus(item, trampoline.Emptied, "return " + CallbackResult(returned, ResultLocal) + ";"));
            }

            body.AddRange(trampoline.After);
            call = ResultLocal;
        }

        string fallback;
        if (item.Stop.Length > 0)
        {
            body.Add("return " + (rawReturn == "bool" ? "!" + call : "(" + rawReturn + ")(" + call + " ? 0 : 1)") + ";");
            fallback = "return " + (rawReturn == "bool" ? "true" : "(" + rawReturn + ")1") + ";";
        }
        else if (voidReturn)
        {
            if (trampoline.After.Count == 0)
            {
                body.Add(call + ";");
            }

            fallback = string.Empty;
        }
        else
        {
            if (IsMappedValue(returned) && !IsProjectedStruct(returned) && _module.Types[returned.Index].Kind != TypeKind.Ptr && trampoline.After.Count == 0)
            {
                body.Add(trampoline.ReturnType + " " + ResultLocal + " = " + call + ";");
                call = ResultLocal;
            }

            body.Add("return " + CallbackResult(returned, call) + ";");
            fallback = item.Status is { } status ? StatusReturn(rawReturn, status.FirstError) : DefaultReturn(returned);
        }

        var text = new StringBuilder();
        string indent = Indent + Indent;
        text.Append(indent).Append(Unmanaged).Append('\n');
        text.Append(indent).Append("internal static ").Append(rawReturn).Append(' ').Append(name).Append('(').Append(string.Join(", ", trampoline.Parameters)).Append(")\n");
        text.Append(indent).Append("{\n");
        if (prologue.Length > 0)
        {
            text.Append(indent + Indent).Append(prologue).Append('\n');
        }

        foreach (string line in trampoline.Owned)
        {
            text.Append(indent + Indent).Append(line).Append('\n');
        }

        List<string> failed = fallback.Length > 0 ? [.. trampoline.Emptied, fallback] : trampoline.Emptied;
        AppendGuarded(text, indent + Indent, [.. target, .. trampoline.Prelude, .. body], failed, release);
        text.Append(indent).Append('}');
        return text.ToString();
    }

    protected override string CallbackProjection(ParamShape item)
    {
        TrampolineShape declared = ShapeTrampoline(item);
        return string.Join("\n", [declared.ReturnType, .. declared.Visible, TrampolineText(item, string.Empty, [], [], string.Empty)]);
    }

    private string CallbackResult(TypeId type, string call)
    {
        if (IsMappedValue(type))
        {
            return _module.Types[type.Index].Kind == TypeKind.Ptr ? "(" + Raw(type) + ")" + call : Sized(type, ToRaw(type, call));
        }

        return (IsProjectedEnum(_module.Types[type.Index]) ? "(" + Raw(type) + ")" : string.Empty) + call;
    }

    private void AppendGuarded(
        StringBuilder text,
        string indent,
        IEnumerable<string> body,
        IReadOnlyList<string> failed,
        IReadOnlyList<string> release)
    {
        text.Append(indent).Append("try\n").Append(indent).Append("{\n");
        foreach (string line in body)
        {
            text.Append(line.Length == 0 ? string.Empty : indent + Indent + line).Append('\n');
        }

        text.Append(indent).Append("}\n").Append(indent).Append("catch (Exception exception)\n").Append(indent).Append("{\n");
        text.Append(indent).Append(Indent).Append(CallsName).Append(".Caught(exception);\n");
        foreach (string line in failed)
        {
            text.Append(indent).Append(Indent).Append(line).Append('\n');
        }

        text.Append(indent).Append("}\n");
        if (release.Count == 0)
        {
            return;
        }

        text.Append(indent).Append("finally\n").Append(indent).Append("{\n");
        foreach (string line in release)
        {
            text.Append(indent).Append(Indent).Append(line).Append('\n');
        }

        text.Append(indent).Append("}\n");
    }

    protected override string StructField(StructShape shape, StructFieldShape field, List<string> lines)
    {
        string member = Indent + Indent;
        string privateName = PrivatePrefix + field.Name;
        TypeNode node = _module.Types[field.Type.Index];
        switch (field.Role)
        {
            case StructFieldRole.Text:
                bool optional = field.Optional;
                string helper = TextHelper(optional);
                lines.Add(member + "private byte* " + privateName + ";");
                lines.Add(string.Empty);
                lines.Add(member + "public readonly string" + (optional ? "?" : string.Empty) + " " + field.Member + "()");
                lines.Add(member + "{");
                lines.Add(member + Indent + "return " + ApiName + "." + helper + "(" + privateName + ");");
                lines.Add(member + "}");
                return field.Member + "() -> string";
            case StructFieldRole.Table:
                TableShape table = Analysis.Tables[field.Table];
                string pointer = Raw(field.Type);
                lines.Add(member + "private " + pointer + " " + privateName + ";");
                lines.Add(string.Empty);
                lines.Add(member + "public readonly " + table.InterfaceName + " " + field.Member + "()");
                lines.Add(member + "{");
                lines.Add(member + Indent + "return " + table.BridgeName + ".FromRaw(" + privateName + ");");
                lines.Add(member + "}");
                lines.Add(string.Empty);
                lines.Add(member + "public readonly " + shape.Name + " " + WithPrefix + field.Member + "(" + table.InterfaceName + " " + ValueParameterName + ")");
                lines.Add(member + "{");
                lines.Add(member + Indent + shape.Name + " " + CopyLocal + " = this;");
                lines.Add(member + Indent + CopyLocal + "." + privateName + " = (" + pointer + ")" + table.BridgeName + ".RawSelf(" + ValueParameterName + ");");
                lines.Add(member + Indent + "return " + CopyLocal + ";");
                lines.Add(member + "}");
                return field.Member;
            case StructFieldRole.TextSequence:
                return TextArrayReader(shape, field, lines);
            case StructFieldRole.ArraySequence:
                return ArraySequenceProperty(shape, field, node, lines);
            case StructFieldRole.Array:
                return InlineArray(node, ArrayElementName(field), field.Member, field.Name, "public ", lines);
            case StructFieldRole.Hidden when node.Kind == TypeKind.Array:
                InlineArray(node, Mapped(new TypeId(node.A)), privateName, field.Name, "private ", lines);
                return string.Empty;
            default:
                return base.StructField(shape, field, lines);
        }
    }

    private string TextArrayReader(StructShape shape, StructFieldShape field, List<string> lines)
    {
        string member = Indent + Indent;
        string body = member + Indent;
        string storage = PrivatePrefix + field.Name;
        string count = PrivatePrefix + shape.Fields[field.Count].Name;
        string helper = TextHelper(true);
        lines.Add(member + "private byte** " + storage + ";");
        lines.Add(string.Empty);
        lines.Add(member + "public readonly string?[] " + field.Member + "()");
        lines.Add(member + "{");
        lines.Add(body + "string?[] texts = new string?[" + storage + " == null ? 0 : " + FromCount(Raw(shape.Fields[field.Count].Type), count) + "];");
        lines.Add(body + "for (int i = 0; i < texts.Length; i++)");
        lines.Add(body + "{");
        lines.Add(body + Indent + "texts[i] = " + ApiName + "." + helper + "(" + storage + "[i]);");
        lines.Add(body + "}");
        lines.Add(string.Empty);
        lines.Add(body + "return texts;");
        lines.Add(member + "}");
        return field.Member + "() -> string?[]";
    }

    protected override string ArraySequenceProperty(StructShape shape, StructFieldShape field, TypeNode array, List<string> lines)
    {
        string element = ArrayElementName(field);
        string storage = PrivatePrefix + field.Name;
        string view = (field.ConstPointee ? SequenceReadOnlyView : SequenceView) + "<" + element + ">";
        InlineArray(array, element, storage, field.Name, "private ", lines);
        lines.Add(string.Empty);
        string read = "return ((" + view + ")" + storage + ").Slice(0, " + FromCount(Raw(shape.Fields[field.Count].Type), PrivatePrefix + shape.Fields[field.Count].Name) + ");";
        return ArraySequenceMembers(shape, field, element, view, array.B, "[System.Diagnostics.CodeAnalysis.UnscopedRef]", read, lines);
    }

    private static string InlineArray(TypeNode array, string element, string member, string name, string access, List<string> lines)
    {
        string indent = Indent + Indent;
        string buffer = name + BufferSuffix;
        lines.Add(indent + access + buffer + " " + member + ";");
        lines.Add(string.Empty);
        lines.Add(indent + "[InlineArray(" + array.B.ToString(CultureInfo.InvariantCulture) + ")]");
        lines.Add(indent + "public struct " + buffer);
        lines.Add(indent + "{");
        lines.Add(indent + Indent + "private " + element + " _element0;");
        lines.Add(indent + "}");
        return member;
    }

    protected override string ContextWith(StructShape shape, List<string> lines)
    {
        TableShape table = Analysis.ContextTables[shape.ContextTable];
        string raw = Raw(shape.Key);
        string indent = Indent + Indent;
        string method = WithPrefix + shape.Fields.Single(field => field.Role == StructFieldRole.ContextPointer).Member;
        string tableLocal = "table";
        lines.Add(string.Empty);
        lines.Add(indent + "public readonly " + shape.Name + " " + method + "(" + BaseName(table) + " " + ValueParameterName + ")");
        lines.Add(indent + "{");
        lines.Add(indent + Indent + shape.Name + " " + CopyLocal + " = this;");
        lines.Add(indent + Indent + raw + "* " + tableLocal + " = " + ValueParameterName + "." + TableProperty + ";");
        foreach (StructFieldShape field in shape.Fields)
        {
            if (field.Role == StructFieldRole.ContextSlot)
            {
                lines.Add(indent + Indent + CopyLocal + "." + PrivatePrefix + field.Name + " = " + tableLocal + "->" + Identifier(field.Name) + ";");
            }
            else if (field.Role == StructFieldRole.ContextPointer)
            {
                lines.Add(indent + Indent + CopyLocal + "." + PrivatePrefix + field.Name + " = " + ValueParameterName + "." + SelfProperty + ";");
            }
        }

        lines.Add(indent + Indent + "return " + CopyLocal + ";");
        lines.Add(indent + "}");
        return method;
    }

    protected override void EmitStructMethods()
    {
        foreach (StructMethods set in Analysis.StructMethods)
        {
            string raw = Raw(set.Key);
            string receiver = StructTypeName(set.Key);
            foreach (SlotShape slot in set.Methods)
            {
                string field = Identifier(slot.Field);
                var call = new SlotCall(
                    args => StructLocal + "->" + field + "(" + string.Join(", ", args) + ")",
                    item => "(" + Raw(item.Type) + ")" + StructLocal);
                ProjectionMember member = Build(slot.Shape, slot.Method, EnumerateMode.None, call);
                string parameters = "this ref " + receiver + " " + StructParameter + (member.Parameters.Length > 0 ? ", " + member.Parameters : string.Empty);
                var text = new StringBuilder();
                string indent = Indent + Indent;
                text.Append(indent).Append("public static ").Append(member.Return).Append(' ').Append(Declared(member)).Append('(').Append(parameters).Append(')').Append(member.Constraint).Append('\n');
                text.Append(indent).Append("{\n");
                text.Append(indent).Append(Indent).Append("fixed (").Append(receiver).Append("* ").Append(StructLocal).Append(PinSuffix).Append(" = &").Append(StructParameter).Append(")\n");
                text.Append(indent).Append(Indent).Append("{\n");
                text.Append(indent).Append(Indent).Append(Indent).Append(raw).Append("* ").Append(StructLocal).Append(" = (").Append(raw).Append("*)").Append(StructLocal).Append(PinSuffix).Append(";\n");
                foreach (string line in member.Body)
                {
                    text.Append(line.Length == 0 ? string.Empty : indent + Indent + Indent + line).Append('\n');
                }

                text.Append(indent).Append(Indent).Append("}\n");
                text.Append(indent).Append('}');
                _apiMembers.Add((set.Key + "." + slot.Field, text.ToString(), string.Empty));
            }
        }
    }
}
