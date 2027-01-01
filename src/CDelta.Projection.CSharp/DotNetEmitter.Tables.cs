using System.Globalization;
using System.Text;
using CDelta.Ir;

namespace CDelta.Projection.CSharp;

internal sealed partial class DotNetEmitter
{
    private const string BaseSuffix = "Base";
    private const string WrapperSuffix = "Table";
    private const string TableProperty = "CdTable";
    private const string SelfProperty = "CdSelf";
    private const string ContextFieldName = "cdContext";
    private const string SelfField = "cdSelf";
    private const string BlockField = "cdBlock";
    private const string HandleField = "cdHandle";
    private const string ObjectLocal = "cdObject";
    private const string HandleSlot = "cdSlot";

    private static string BaseName(TableShape table) => table.Name + BaseSuffix;

    private static string WrapperName(TableShape table) => table.Name + WrapperSuffix;

    protected override void EmitTables()
    {
        if (Analysis.Tables.Count == 0)
        {
            return;
        }

        EmitTableFields();
        foreach (TableShape table in Analysis.Tables)
        {
            List<ProjectionMember> forwards = Forwards(table);
            EmitDotNetInterface(table, forwards);
            EmitWrapper(table, forwards);
            EmitDotNetBridge(table);
            if (table.Implementable)
            {
                EmitBase(table, forwards);
            }
        }
    }

    private List<ProjectionMember> Forwards(TableShape table)
    {
        var forwards = new List<ProjectionMember>();
        foreach (SlotShape slot in table.Slots)
        {
            string field = Identifier(slot.Field);
            var call = new SlotCall(
                args => TableLocal + "->" + field + "(" + string.Join(", ", args) + ")",
                item => "(" + Raw(item.Type) + ")" + WrapperObject(table));
            SourceValue = "this";
            forwards.Add(Build(slot.Shape, slot.Method, EnumerateMode.None, call));
        }

        SourceValue = string.Empty;
        return forwards;
    }

    private string WrapperObject(TableShape table) => table.Form switch
    {
        TableForm.Self => TableLocal,
        TableForm.ContextField => TableLocal + "->" + Identifier(table.ContextField),
        TableForm.Context => ContextFieldName,
        _ => SelfField,
    };

    private List<string> AbsentBody(SlotShape slot, ProjectionMember forward, bool leaving)
    {
        var lines = new List<string>();
        FunctionShape shape = slot.Shape;
        int folded = FoldedOut(shape);
        foreach (ParamShape item in shape.Params)
        {
            if (item.Role == ParamRole.Out && item.Index != folded)
            {
                lines.Add(Local(shape, item) + " = " + Emptied(item) + ";");
            }
        }

        if (shape.Return == ReturnRole.Typed)
        {
            lines.Add("return ref Unsafe.NullRef<" + ReturnedType(shape) + ">();");
        }
        else if (shape.Return == ReturnRole.Ref)
        {
            lines.Add("return ref Unsafe.NullRef<" + Mapped(PointeeOf(shape.RawReturn)) + ">();");
        }
        else if (forward.Return != "void")
        {
            lines.Add("return default!;");
        }
        else if (leaving)
        {
            lines.Add("return;");
        }

        return lines;
    }

    private string Signature(ProjectionMember forward) => forward.Return + " " + Declared(forward) + "(" + forward.Parameters + ")";

    private void EmitDotNetInterface(TableShape table, List<ProjectionMember> forwards)
    {
        var block = new ProjectionTypeBlock("interface", table.InterfaceName);
        block.Source.AddRange(DocLines(table.Key).Select(line => Indent + line));
        block.Source.Add(Indent + Access + " unsafe interface " + table.InterfaceName);
        block.Source.Add(Indent + "{");
        for (int i = 0; i < table.Slots.Count; i++)
        {
            string signature = Indent + Indent + Signature(forwards[i]) + forwards[i].Constraint;
            if (!table.Slots[i].Optional)
            {
                block.Source.Add(signature + ";");
                continue;
            }

            block.Source.Add(signature);
            block.Source.Add(Indent + Indent + "{");
            block.Source.AddRange(AbsentBody(table.Slots[i], forwards[i], false).Select(line => Indent + Indent + Indent + line));
            block.Source.Add(Indent + Indent + "}");
        }

        block.Source.Add(Indent + "}");
        _blocks.Add(block);
    }

    private void EmitWrapper(TableShape table, List<ProjectionMember> forwards)
    {
        string raw = Raw(table.Key);
        string name = WrapperName(table);
        var block = new ProjectionTypeBlock("class", name);
        List<string> lines = block.Source;
        string member = Indent + Indent;
        string body = member + Indent;
        bool holds = table.Slots.Exists(KeepsInTable);
        lines.Add(Indent + Access + " sealed unsafe class " + name + " : " + table.InterfaceName + (holds ? ", IDisposable" : string.Empty));
        lines.Add(Indent + "{");
        if (table.Form is TableForm.Self or TableForm.ContextField or TableForm.Context)
        {
            lines.Add(member + "internal readonly " + raw + "* " + TableProperty + ";");
        }

        if (table.Form == TableForm.Context)
        {
            lines.Add(member + "internal readonly void* " + ContextFieldName + ";");
        }

        if (table.Form == TableForm.Object)
        {
            lines.Add(member + "internal readonly void* " + SelfField + ";");
        }

        if (holds)
        {
            lines.Add(member + "private readonly System.Collections.Generic.List<nint> " + TableHeldField + " = new();");
        }

        lines.Add(string.Empty);
        string parameters = table.Form switch
        {
            TableForm.Context => raw + "* table, void* context",
            TableForm.Object => "void* self",
            _ => raw + "* table",
        };
        lines.Add(member + "internal " + name + "(" + parameters + ")");
        lines.Add(member + "{");
        switch (table.Form)
        {
            case TableForm.Context:
                lines.Add(body + TableProperty + " = table;");
                lines.Add(body + ContextFieldName + " = context;");
                break;
            case TableForm.Object:
                lines.Add(body + SelfField + " = self;");
                break;
            default:
                lines.Add(body + TableProperty + " = table;");
                break;
        }

        lines.Add(member + "}");
        for (int i = 0; i < table.Slots.Count; i++)
        {
            SlotShape slot = table.Slots[i];
            ProjectionMember forward = forwards[i];
            lines.Add(string.Empty);
            lines.Add(member + "public " + Signature(forward) + forward.Constraint);
            lines.Add(member + "{");
            lines.Add(body + raw + "* " + TableLocal + " = " + (table.Form == TableForm.Object ? "*(" + raw + "**)" + SelfField : TableProperty) + ";");
            if (slot.Optional)
            {
                string field = Identifier(slot.Field);
                string absent = TableLocal + "->" + field + " == null";
                if (table.SizeField.Length > 0)
                {
                    absent += " || (nuint)((byte*)&" + TableLocal + "->" + field + " - (byte*)" + TableLocal + ") + (nuint)sizeof(void*) > " + SizeValue(table);
                }

                lines.Add(body + "if (" + absent + ")");
                lines.Add(body + "{");
                lines.AddRange(AbsentBody(slot, forward, true).Select(line => body + Indent + line));
                lines.Add(body + "}");
                lines.Add(string.Empty);
            }

            lines.AddRange(forward.Body.Select(line => line.Length == 0 ? string.Empty : body + line));
            lines.Add(member + "}");
        }

        if (holds)
        {
            lines.Add(string.Empty);
            lines.Add(member + "public void Dispose()");
            lines.Add(member + "{");
            lines.Add(body + "lock (" + TableHeldField + ")");
            lines.Add(body + "{");
            lines.Add(body + Indent + "foreach (nint handle in " + TableHeldField + ")");
            lines.Add(body + Indent + "{");
            lines.Add(body + Indent + Indent + KeptName + ".Free(handle);");
            lines.Add(body + Indent + "}");
            lines.Add(string.Empty);
            lines.Add(body + Indent + TableHeldField + ".Clear();");
            lines.Add(body + "}");
            lines.Add(member + "}");
        }

        lines.Add(Indent + "}");
        _blocks.Add(block);
    }

    private void EmitDotNetBridge(TableShape table)
    {
        string raw = Raw(table.Key);
        string wrapper = WrapperName(table);
        var block = new ProjectionTypeBlock("class", table.BridgeName) { Surfaced = false };
        List<string> lines = block.Source;
        string member = Indent + Indent;
        string body = member + Indent;
        lines.Add(Indent + "internal static unsafe class " + table.BridgeName);
        lines.Add(Indent + "{");
        if (table.Form == TableForm.Context)
        {
            lines.Add(member + "public static " + table.InterfaceName + " FromRaw(" + raw + "* table, void* context)");
            lines.Add(member + "{");
            lines.Add(body + "return table == null ? null! : new " + wrapper + "(table, context);");
        }
        else
        {
            lines.Add(member + "public static " + table.InterfaceName + " FromRaw(void* self)");
            lines.Add(member + "{");
            lines.Add(body + "return self == null ? null! : new " + wrapper + "(" + (table.Form == TableForm.Object ? "self" : "(" + raw + "*)self") + ");");
        }

        lines.Add(member + "}");
        lines.Add(string.Empty);
        BridgeAccessor(table, lines, "void*", "RawSelf", table.Form switch
        {
            TableForm.Context => ContextFieldName,
            TableForm.Object => SelfField,
            _ => TableProperty,
        }, SelfProperty);
        lines.Add(string.Empty);
        if (table.Form == TableForm.Object)
        {
            lines.Add(member + "public static " + raw + "* RawTable(" + table.InterfaceName + " value)");
            lines.Add(member + "{");
            lines.Add(body + "void* owner = RawSelf(value);");
            lines.Add(body + "return owner == null ? null : *(" + raw + "**)owner;");
            lines.Add(member + "}");
        }
        else
        {
            BridgeAccessor(table, lines, raw + "*", "RawTable", TableProperty, TableProperty);
        }

        lines.Add(Indent + "}");
        _blocks.Add(block);
    }

    private void BridgeAccessor(TableShape table, List<string> lines, string type, string name, string wrapped, string implemented)
    {
        string member = Indent + Indent;
        string body = member + Indent;
        lines.Add(member + "public static " + type + " " + name + "(" + table.InterfaceName + " value)");
        lines.Add(member + "{");
        lines.Add(body + "return value switch");
        lines.Add(body + "{");
        lines.Add(body + Indent + WrapperName(table) + " wrapped => wrapped." + wrapped + ",");
        if (table.Implementable)
        {
            lines.Add(body + Indent + BaseName(table) + " implemented => implemented." + implemented + ",");
        }

        lines.Add(body + Indent + "null => null,");
        lines.Add(body + Indent + "_ => throw new ArgumentException(\"not a " + table.InterfaceName + " that C can hold\", nameof(value)),");
        lines.Add(body + "};");
        lines.Add(member + "}");
    }

    private void EmitBase(TableShape table, List<ProjectionMember> forwards)
    {
        string raw = Raw(table.Key);
        string name = BaseName(table);
        var block = new ProjectionTypeBlock("class", name);
        List<string> lines = block.Source;
        string member = Indent + Indent;
        string body = member + Indent;
        lines.Add(Indent + Access + " abstract unsafe class " + name + " : " + table.InterfaceName + ", IDisposable");
        lines.Add(Indent + "{");
        lines.Add(member + "private void* " + BlockField + ";");
        lines.Add(member + "private GCHandle " + HandleField + ";");
        lines.Add(member + "internal " + raw + "* " + TableProperty + ";");
        lines.Add(member + "internal void* " + SelfProperty + ";");
        lines.Add(string.Empty);
        lines.Add(member + "protected " + name + "()");
        lines.Add(member + "{");
        lines.Add(body + HandleField + " = GCHandle.Alloc(this);");
        AllocateTable(table, raw, lines, body);
        for (int i = 0; i < table.Slots.Count; i++)
        {
            SlotShape slot = table.Slots[i];
            if (!IsAnswered(slot))
            {
                continue;
            }

            string assign = TableProperty + "->" + Identifier(slot.Field) + " = &" + Identifier(slot.Field) + "Slot;";
            if (slot.Optional)
            {
                lines.Add(body + "if (CdOverrides(\"" + forwards[i].Name + "\"))");
                lines.Add(body + "{");
                lines.Add(body + Indent + assign);
                lines.Add(body + "}");
            }
            else
            {
                lines.Add(body + assign);
            }
        }

        if (table.SizeField.Length > 0)
        {
            lines.Add(body + TableProperty + "->" + Identifier(table.SizeField) + " = " + ToCount(SizeFieldType(table), "sizeof(" + raw + ")") + ";");
        }

        lines.Add(member + "}");
        for (int i = 0; i < table.Slots.Count; i++)
        {
            ProjectionMember forward = forwards[i];
            lines.Add(string.Empty);
            if (table.Slots[i].Optional || !IsAnswered(table.Slots[i]))
            {
                string overridable = table.Slots[i].LeftNull ? string.Empty : "virtual ";
                lines.Add(member + "public " + overridable + Signature(forward) + forward.Constraint);
                lines.Add(member + "{");
                lines.AddRange(AbsentBody(table.Slots[i], forward, false).Select(line => body + line));
                lines.Add(member + "}");
            }
            else
            {
                lines.Add(member + "public abstract " + Signature(forward) + forward.Constraint + ";");
            }
        }

        lines.Add(string.Empty);
        lines.Add(member + "public void Dispose()");
        lines.Add(member + "{");
        lines.Add(body + "if (" + BlockField + " != null)");
        lines.Add(body + "{");
        lines.Add(body + Indent + "NativeMemory.Free(" + BlockField + ");");
        lines.Add(body + Indent + BlockField + " = null;");
        lines.Add(body + Indent + HandleField + ".Free();");
        lines.Add(body + "}");
        lines.Add(member + "}");
        if (table.Slots.Exists(slot => slot.Optional && IsAnswered(slot)))
        {
            lines.Add(string.Empty);
            lines.Add(member + "private bool CdOverrides(string name) =>");
            lines.Add(body + "Array.Exists(GetType().GetMethods(), method => method.Name == name && method.DeclaringType != typeof(" + name + ")");
            lines.Add(body + Indent + "&& method.GetBaseDefinition().DeclaringType == typeof(" + name + "));");
        }

        for (int i = 0; i < table.Slots.Count; i++)
        {
            if (!IsAnswered(table.Slots[i]))
            {
                continue;
            }

            lines.Add(string.Empty);
            lines.AddRange(Trampoline(table, table.Slots[i], forwards[i]));
        }

        lines.Add(Indent + "}");
        _blocks.Add(block);
    }

    private void AllocateTable(TableShape table, string raw, List<string> lines, string body)
    {
        string handle = "(nint)GCHandle.ToIntPtr(" + HandleField + ")";
        switch (table.Form)
        {
            case TableForm.Self or TableForm.ContextField:
                lines.Add(body + BlockField + " = NativeMemory.AllocZeroed((nuint)(sizeof(" + raw + ") + sizeof(nint)));");
                lines.Add(body + TableProperty + " = (" + raw + "*)" + BlockField + ";");
                lines.Add(body + "*(nint*)((byte*)" + BlockField + " + sizeof(" + raw + ")) = " + handle + ";");
                lines.Add(body + SelfProperty + " = " + TableProperty + ";");
                if (table.Form == TableForm.ContextField)
                {
                    lines.Add(body + TableProperty + "->" + Identifier(table.ContextField) + " = " + TableProperty + ";");
                }

                break;
            case TableForm.Context:
                lines.Add(body + BlockField + " = NativeMemory.AllocZeroed((nuint)sizeof(" + raw + "));");
                lines.Add(body + TableProperty + " = (" + raw + "*)" + BlockField + ";");
                lines.Add(body + SelfProperty + " = (void*)" + handle + ";");
                break;
            default:
                lines.Add(body + BlockField + " = NativeMemory.AllocZeroed((nuint)(sizeof(" + raw + ") + 2 * sizeof(nint)));");
                lines.Add(body + TableProperty + " = (" + raw + "*)((byte*)" + BlockField + " + 2 * sizeof(nint));");
                lines.Add(body + "*(" + raw + "**)" + BlockField + " = " + TableProperty + ";");
                lines.Add(body + "*(nint*)((byte*)" + BlockField + " + sizeof(nint)) = " + handle + ";");
                lines.Add(body + SelfProperty + " = " + BlockField + ";");
                break;
        }
    }

    private string HandleOf(TableShape table, string parameter) => table.Form switch
    {
        TableForm.Self or TableForm.ContextField => "*(nint*)((byte*)" + parameter + " + sizeof(" + Raw(table.Key) + "))",
        TableForm.Context => "(nint)" + parameter,
        _ => "*(nint*)((byte*)" + parameter + " + sizeof(nint))",
    };

    private List<string> Trampoline(TableShape table, SlotShape slot, ProjectionMember forward, string? named = null, Func<string, string>? receiving = null, string? invoked = null)
    {
        FunctionShape shape = slot.Shape;
        int folded = FoldedOut(shape);
        var parameters = new List<string>();
        var arguments = new List<string>();
        var before = new List<string>();
        var after = new List<string>();
        var owned = new List<string>();
        var ended = new List<string>();
        string objectParameter = string.Empty;
        string foldedStore = string.Empty;
        foreach (ParamShape item in shape.Params)
        {
            string name = Identifier(item.Name);
            parameters.Add(Raw(item.Type) + " " + name);
            switch (item.Role)
            {
                case ParamRole.Object:
                    objectParameter = name;
                    break;
                case ParamRole.Text:
                    arguments.Add(ApiName + "." + TextHelper(item.Optional) + "((byte*)" + name + ")");
                    break;
                case ParamRole.Out:
                    string local = ResultLocal + item.Index.ToString(CultureInfo.InvariantCulture);
                    if (item.Index == folded)
                    {
                        foldedStore = Written(item, name, OutToRaw(item, ResultLocal));
                        break;
                    }

                    if (item.StructOut)
                    {
                        before.Add(OutType(item) + " " + local + " = default;");
                        arguments.Add("out " + local);
                        after.AddRange(Stored(item, name, OutToRaw(item, local)));
                        break;
                    }

                    if (item.TypedOut)
                    {
                        before.Add("byte* " + local + " = default;");
                        arguments.Add("out " + local);
                        after.AddRange(Stored(item, name, local));
                        break;
                    }

                    if (item.OwnedOut)
                    {
                        owned.Add(OutType(item) + " " + local + " = default;");
                        ended.Add(local + ".Dispose();");
                    }
                    else
                    {
                        before.Add(OutType(item) + " " + local + " = default!;");
                    }

                    arguments.Add("out " + local);
                    after.AddRange(Stored(item, name, OutToRaw(item, local)));
                    after.AddRange(EndedWhenUnasked(item, local));
                    break;
                case ParamRole.InOut:
                    arguments.Add(IsProjectedStruct(PointeeOf(item.Type)) ? "ref Unsafe.AsRef<" + Mapped(PointeeOf(item.Type)) + ">(" + name + ")" : "ref *" + ToMapped(item.Type, name));
                    break;
                case ParamRole.Tagged or ParamRole.ConstRef:
                    arguments.Add(IsProjectedStruct(PointeeOf(item.Type)) ? "in Unsafe.AsRef<" + Mapped(PointeeOf(item.Type)) + ">(" + name + ")" : "in *" + name);
                    break;
                case ParamRole.OptionalRef:
                    arguments.Add(OptionalValue(item, name));
                    break;
                case ParamRole.Typed:
                    arguments.Add((item.ConstPointee ? "in " : "ref ") + "Unsafe.AsRef<byte>((void*)" + name + ")");
                    break;
                case ParamRole.Table:
                    TableShape held = Analysis.Tables[item.Table];
                    arguments.Add(item.Context >= 0
                        ? held.BridgeName + ".FromRaw((" + Raw(held.Key) + "*)" + name + ", " + Identifier(shape.Params[item.Context].Name) + ")"
                        : held.BridgeName + ".FromRaw(" + name + ")");
                    break;
                case ParamRole.Sequence:
                    arguments.Add("new " + (item.ConstPointee ? "ReadOnlySpan<" : "Span<") + ElementOf(item.Type) + ">(" + ElementPointer(item.Type, name) + ", checked((int)" + Identifier(shape.Params[item.Count].Name) + "))");
                    break;
                case ParamRole.ReturnCount:
                    before.AddRange(Stored(item, name, "default"));
                    after.AddRange(Guarded(item, name, CountStore(item, name)));
                    break;
                case ParamRole.TableSequence:
                    TableShape element = Analysis.Tables[item.Table];
                    string values = ResultLocal + item.Index.ToString(CultureInfo.InvariantCulture);
                    before.Add(element.InterfaceName + "[] " + values + " = new " + element.InterfaceName + "[checked((int)" + Identifier(shape.Params[item.Count].Name) + ")];");
                    before.Add("for (int cdIndex = 0; cdIndex < " + values + ".Length; cdIndex++)");
                    before.Add("{");
                    before.Add(Indent + values + "[cdIndex] = " + element.BridgeName + ".FromRaw(" + name + "[cdIndex]);");
                    before.Add("}");
                    before.Add(string.Empty);
                    arguments.Add(values);
                    break;
                case ParamRole.Callback:
                    arguments.Add(ApiName + "." + EmitDotNetOver(shape, item) + "(" + name + ", " + Identifier(shape.Params[item.Context].Name) + ")" + (item.Optional ? string.Empty : "!"));
                    break;
                case ParamRole.Plain:
                    arguments.Add(RawToVisible(item, name));
                    break;
            }
        }

        string rawReturn = Raw(shape.RawReturn);
        bool voidRaw = _module.Types[shape.RawReturn.Index].Kind is TypeKind.Void or TypeKind.NoReturn;
        string member = Indent + Indent;
        var lines = new List<string>
        {
            member + Unmanaged,
            member + (named is null ? "private static " : "internal static ") + rawReturn + " " + (named ?? Identifier(slot.Field) + "Slot") + "(" + string.Join(", ", parameters) + ")",
            member + "{",
        };
        List<string> emptied = EmptiedOutputs(shape);
        string fallback = voidRaw ? string.Empty
            : shape.Return == ReturnRole.Status ? StatusReturn(rawReturn, Analysis.StatusTypes[shape.Status].FirstError(shape.StatusNonNegative))
            : DefaultReturn(shape.RawReturn);
        if (shape.OptionalReceiver is { } receiver)
        {
            lines.AddRange(WrittenWhenAbsent(Identifier(receiver.Name), [.. emptied, voidRaw ? "return;" : fallback]).Select(line => line.Length == 0 ? line : member + Indent + line));
        }

        var body = new List<string> { receiving?.Invoke(objectParameter) ?? BaseName(table) + " " + ThisLocal + " = (" + BaseName(table) + ")GCHandle.FromIntPtr(" + HandleOf(table, objectParameter) + ").Target!;" };
        body.AddRange(before);
        string call = (invoked ?? ThisLocal + "." + slot.Method) + "(" + string.Join(", ", arguments) + ")";
        if (shape.Return == ReturnRole.Status)
        {
            Int128 success = shape.Successes.Count > 0 ? shape.Successes[0] : 0;
            bool hasValue = forward.Return != "void";
            body.Add((hasValue ? forward.Return + " " + ResultLocal + " = " : string.Empty) + call + ";");
            body.AddRange(after);
            if (foldedStore.Length > 0)
            {
                body.AddRange(Guarded(shape.Params[folded], Identifier(shape.Params[folded].Name), foldedStore));
                body.AddRange(EndedWhenUnasked(shape.Params[folded], ResultLocal));
            }

            bool several = shape.Successes.Count > 1 || shape.StatusNonNegative;
            body.Add("return (" + rawReturn + ")" + (several && hasValue ? ResultLocal : success.ToString(CultureInfo.InvariantCulture) + "L") + ";");
        }
        else if (voidRaw)
        {
            body.Add(call + ";");
            body.AddRange(after);
        }
        else
        {
            body.Add(ResultDeclaration(shape, forward, call));
            body.AddRange(after);
            body.Add("return " + ReturnToRaw(shape, ResultLocal) + ";");
        }

        var text = new StringBuilder();
        foreach (string line in owned)
        {
            text.Append(member).Append(Indent).Append(line).Append('\n');
        }

        text.Append(member).Append(Indent).Append("try\n").Append(member).Append(Indent).Append("{\n");
        foreach (string line in body)
        {
            text.Append(member).Append(Indent).Append(Indent).Append(line).Append('\n');
        }

        text.Append(member).Append(Indent).Append("}\n");
        if (shape.Return == ReturnRole.Status)
        {
            StatusType status = Analysis.StatusTypes[shape.Status];
            text.Append(member).Append(Indent).Append("catch (").Append(status.Name).Append(ExceptionSuffix).Append(" exception)\n").Append(member).Append(Indent).Append("{\n");
            foreach (string line in ended.Concat(emptied))
            {
                text.Append(member).Append(Indent).Append(Indent).Append(line).Append('\n');
            }

            text.Append(member).Append(Indent).Append(Indent).Append("return (").Append(rawReturn).Append(")(long)exception.Error;\n");
            text.Append(member).Append(Indent).Append("}\n");
        }

        text.Append(member).Append(Indent).Append("catch (Exception exception)\n").Append(member).Append(Indent).Append("{\n");
        text.Append(member).Append(Indent).Append(Indent).Append(CallsName).Append(".Caught(exception);\n");
        foreach (string line in ended.Concat(emptied))
        {
            text.Append(member).Append(Indent).Append(Indent).Append(line).Append('\n');
        }

        if (fallback.Length > 0)
        {
            text.Append(member).Append(Indent).Append(Indent).Append(fallback).Append('\n');
        }

        text.Append(member).Append(Indent).Append('}');
        lines.AddRange(text.ToString().Split('\n'));
        lines.Add(member + "}");
        EmitCalls();
        return lines;
    }
}
