using System.Globalization;
using System.Text;
using CDelta.Ir;

namespace CDelta.Projection.CSharp;

internal partial class ProjectionEmitter
{
    protected const string BitsName = "TableBits";
    protected const string BridgeSelf = "cdSelf";
    protected const string TableLocal = "cdTable";
    protected const string StructLocal = "cdStruct";
    protected const string StructParameter = "self";
    protected const string ValueParameter = "cdValue";
    protected const string ImplementedParameter = "cdImplemented";
    protected const string ThisLocal = "cdThis";
    protected const string ResultLocal = "cdResult";
    protected const string ErrorMember = "Error";
    protected const string AttributeTable = "CTable";

    protected sealed record SlotCall(Func<List<string>, string> Call, Func<ParamShape, string> ObjectArgument);

    protected string TableFormName(TableShape table) => table.Form switch
    {
        TableForm.Self => "CTableForm.Self",
        TableForm.Context => "CTableForm.Context",
        TableForm.ContextField => "CTableForm.ContextField",
        _ => "CTableForm.Object",
    };

    protected virtual void EmitTables()
    {
        List<TableShape> tables = Analysis.Tables;
        if (tables.Count == 0)
        {
            return;
        }

        EmitTableFields();

        if (tables.Exists(table => table.Form == TableForm.Context))
        {
            EmitBits();
        }

        foreach (TableShape table in tables)
        {
            EmitTable(table);
        }
    }

    private void EmitBits()
    {
        if (!_helpers.Add(BitsName))
        {
            return;
        }

        var bits = new ProjectionTypeBlock("struct", BitsName) { Surfaced = false };
        bits.Source.Add(Indent + "internal unsafe struct " + BitsName);
        bits.Source.Add(Indent + "{");
        bits.Source.Add(Indent + Indent + "public void* Self;");
        bits.Source.Add(Indent + Indent + "public void* Table;");
        bits.Source.Add(Indent + "}");
        _blocks.Add(bits);
    }

    protected virtual void EmitTableFields()
    {
        foreach (IGrouping<string, TableField> group in Analysis.TableFields.GroupBy(field => field.StructKey))
        {
            if (Analysis.StructOf(group.Key) >= 0)
            {
                continue;
            }

            string raw = Raw(group.Key);
            var text = new StringBuilder();
            var surface = new List<string>();
            text.Append(Indent).Append(Indent).Append("extension(ref ").Append(raw).Append(" self)\n").Append(Indent).Append(Indent).Append("{\n");
            bool first = true;
            foreach (TableField field in group)
            {
                TableShape table = Analysis.Tables[field.Table];
                string name = Capitalize(Analysis.SlotName(group.Key, field.Field));
                string member = Identifier(field.Field);
                string pointer = Raw(FieldType(group.Key, field.Field));
                if (!first)
                {
                    text.Append('\n');
                }

                first = false;
                var property = new List<string>
                {
                    "public " + table.InterfaceName + " " + name,
                    "{",
                    Indent + "get",
                    Indent + "{",
                    Indent + Indent + "return " + table.BridgeName + ".FromRaw(self." + member + ");",
                    Indent + "}",
                    string.Empty,
                    Indent + "set",
                    Indent + "{",
                    Indent + Indent + "self." + member + " = (" + pointer + ")" + table.BridgeName + ".RawSelf(value);",
                    Indent + "}",
                    "}",
                };
                foreach (string line in property)
                {
                    text.Append(line.Length == 0 ? string.Empty : Indent + Indent + Indent + line).Append('\n');
                }

                surface.Add(name + "(ref " + raw + ") -> " + table.InterfaceName);
            }

            text.Append(Indent).Append(Indent).Append("}");
            _apiMembers.Add((group.Key, text.ToString(), string.Join("\n  ", surface)));
        }
    }

    protected TypeId FieldType(string structKey, string field)
    {
        StructDecl declaration = _module.Structs[_module.StructsByKey[structKey].Index];
        for (int i = 0; i < declaration.Fields.Count; i++)
        {
            FieldDecl item = _module.Fields[declaration.Fields.Start + i];
            if (_module.Text(item.Name) == field)
            {
                return item.Type;
            }
        }

        throw new InvalidOperationException("the field " + field + " is not in the struct " + structKey);
    }

    protected virtual void EmitStructMethods()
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
                string attribute = member.Allocates ? Indent + Indent + AllocationAttribute + "\n" : string.Empty;
                string parameters = "this ref " + receiver + " " + StructParameter + (member.Parameters.Length > 0 ? ", " + member.Parameters : string.Empty);
                var text = new StringBuilder();
                text.Append(attribute);
                text.Append(Indent).Append(Indent).Append("public static ").Append(member.Return).Append(' ').Append(Declared(member)).Append('(').Append(parameters).Append(')').Append(member.Constraint).Append('\n');
                text.Append(Indent).Append(Indent).Append("{\n");
                text.Append(Indent).Append(Indent).Append(Indent).Append(raw).Append("* ").Append(StructLocal).Append(" = (").Append(raw).Append("*)Unsafe.AsPointer(ref ").Append(StructParameter).Append(");\n\n");
                foreach (string line in member.Body)
                {
                    text.Append(line.Length == 0 ? string.Empty : Indent + Indent + Indent + line).Append('\n');
                }

                text.Append(Indent).Append(Indent).Append('}');
                _apiMembers.Add((set.Key + "." + slot.Field, text.ToString(), member.Name + "(" + SurfaceParameters(parameters) + ") -> " + member.Return));
            }
        }
    }

    protected void EmitTable(TableShape table)
    {
        string raw = Raw(table.Key);
        var forwards = new List<ProjectionMember>();
        foreach (SlotShape slot in table.Slots)
        {
            string field = Identifier(slot.Field);
            var call = new SlotCall(
                args => TableLocal + "->" + field + "(" + string.Join(", ", args) + ")",
                item => "(" + Raw(item.Type) + ")" + ObjectOf(table));
            SourceValue = BridgeSelf;
            if (!Keeps(slot.Shape))
            {
                forwards.Add(Build(slot.Shape, slot.Method, EnumerateMode.None, call));
                continue;
            }

            EmitKeepingSlot(table, slot, Build(slot.Shape, slot.Method, EnumerateMode.None, call));
            _signatureOnly = true;
            ProjectionMember signature = Build(slot.Shape, slot.Method, EnumerateMode.None, call);
            _signatureOnly = false;
            forwards.Add(signature with { Body = ["throw Intrinsics.Panic(\"" + slot.Method + " of " + table.InterfaceName + " is called with an allocator\"u8);"] });
        }

        SourceValue = string.Empty;
        EmitInterface(table, forwards);
        EmitBridge(table, forwards);
        if (!Answers(table))
        {
            return;
        }

        EmitSlots(table, forwards);
        if (table.Form is TableForm.Context or TableForm.Object)
        {
            EmitStaticTable(table);
        }
    }

    private static bool Keeps(FunctionShape shape) => shape.Params.Exists(item => item.KeptPastCall);

    private void EmitKeepingSlot(TableShape table, SlotShape slot, ProjectionMember member)
    {
        var lines = new List<string>
        {
            Indent + Indent + "extension(" + table.InterfaceName + " " + StructParameter + ")",
            Indent + Indent + "{",
        };
        string body = Indent + Indent + Indent + Indent;
        if (member.Allocates)
        {
            lines.Add(Indent + Indent + Indent + AllocationAttribute);
        }

        lines.Add(Indent + Indent + Indent + "public " + member.Return + " " + Declared(member) + "(" + member.Parameters + ")" + member.Constraint);
        lines.Add(Indent + Indent + Indent + "{");
        lines.Add(body + Raw(table.Key) + "* " + TableLocal + " = " + table.BridgeName + ".RawTable(" + StructParameter + ");");
        if (slot.Optional)
        {
            lines.Add(body + "if (" + AbsentCondition(table, slot) + ")");
            lines.Add(body + "{");
            foreach (string line in DefaultBody(slot.Shape, member, true))
            {
                lines.Add(body + Indent + line);
            }

            lines.Add(body + "}");
            lines.Add(string.Empty);
        }

        foreach (string line in member.Body)
        {
            lines.Add(line.Length == 0 ? string.Empty : body + line.Replace(BridgeSelf, StructParameter, StringComparison.Ordinal));
        }

        lines.Add(Indent + Indent + Indent + "}");
        lines.Add(Indent + Indent + "}");
        _apiMembers.Add((table.Key + "." + slot.Field, string.Join("\n", lines), member.Name + "(this " + table.InterfaceName + " " + StructParameter + ", " + SurfaceParameters(member.Parameters) + ") -> " + member.Return));
    }

    private bool Answers(TableShape table) => table.Implementable || Analysis.ContextTables.Contains(table);

    protected static bool IsAnswered(SlotShape slot) => slot.ReverseRefusal.Length == 0;

    protected static string ObjectOf(TableShape table, string self = BridgeSelf) => table.Form switch
    {
        TableForm.Self => TableLocal,
        TableForm.ContextField => TableLocal + "->" + Identifier(table.ContextField),
        _ => table.BridgeName + ".RawSelf(" + self + ")",
    };

    protected static bool CarriesTable(TableShape table) => table.Form is TableForm.Self or TableForm.ContextField;

    protected void EmitStaticTable(TableShape table)
    {
        string raw = Raw(table.Key);
        var tables = new ProjectionTypeBlock("class", table.TablesName) { Surfaced = false };
        List<string> lines = tables.Source;
        lines.Add(Indent + "internal static unsafe class " + table.TablesName + "<T> where T : struct, " + table.InterfaceName);
        lines.Add(Indent + "{");
        lines.Add(Indent + Indent + "internal static " + raw + " Table = Build();");
        lines.Add(string.Empty);
        lines.Add(Indent + Indent + "private static " + raw + " Build()");
        lines.Add(Indent + Indent + "{");
        lines.Add(Indent + Indent + Indent + raw + " " + TableLocal + " = default;");
        lines.Add(Indent + Indent + Indent + "ulong " + ImplementedParameter + " = CTableMask.Of<T, " + table.InterfaceName + ">();");
        lines.AddRange(FillSlots(table, Indent + Indent + Indent, TableLocal + ".", ".", "&" + table.SlotsName + "<T>."));
        lines.Add(Indent + Indent + Indent + "return " + TableLocal + ";");
        lines.Add(Indent + Indent + "}");
        lines.Add(Indent + "}");
        _blocks.Add(tables);
    }

    protected List<string> FillSlots(TableShape table, string indent, string target, string member, string source)
    {
        var lines = new List<string>();
        for (int i = 0; i < table.Slots.Count; i++)
        {
            SlotShape slot = table.Slots[i];
            if (!IsAnswered(slot))
            {
                continue;
            }

            string assign = target + Identifier(slot.Field) + " = " + source + Identifier(slot.Field) + ";";
            if (slot.Optional)
            {
                lines.Add(indent + "if ((" + ImplementedParameter + " & " + (1UL << i).ToString(CultureInfo.InvariantCulture) + "UL) != 0)");
                lines.Add(indent + "{");
                lines.Add(indent + Indent + assign);
                lines.Add(indent + "}");
            }
            else
            {
                lines.Add(indent + assign);
            }
        }

        if (table.SizeField.Length > 0)
        {
            lines.Add(indent + target + Identifier(table.SizeField) + " = " + ToCount(SizeFieldType(table), "sizeof(" + Raw(table.Key) + ")") + ";");
        }

        return lines;
    }

    protected void EmitInterface(TableShape table, List<ProjectionMember> forwards)
    {
        var block = new ProjectionTypeBlock("interface", table.InterfaceName);
        string[] leftNull = [.. table.Slots.Index().Where(item => item.Item.LeftNull).Select(item => "\"" + forwards[item.Index].Name + "\"")];
        string named = leftNull.Length > 0 ? ", LeftNull = [" + string.Join(", ", leftNull) + "]" : string.Empty;
        block.Source.Add(Indent + "[" + AttributeTable + "(typeof(" + Raw(table.Key) + "), " + TableFormName(table) + ", typeof(" + table.BridgeName + ")" + named + ")]");
        string pointers = table.Slots.Exists(slot => slot.Shape.Params.Exists(item => item.PointerOut)) ? " unsafe" : string.Empty;
        block.Source.Add(Indent + Access + pointers + " interface " + table.InterfaceName);
        block.Source.Add(Indent + "{");
        for (int i = 0; i < table.Slots.Count; i++)
        {
            ProjectionMember forward = forwards[i];
            string signature = Indent + Indent + forward.Return + " " + Declared(forward) + "(" + forward.Parameters + ")" + forward.Constraint;
            if (!table.Slots[i].Optional)
            {
                block.Source.Add(signature + ";");
            }
            else
            {
                block.Source.Add(signature);
                block.Source.Add(Indent + Indent + "{");
                foreach (string line in DefaultBody(table.Slots[i].Shape, forward, false))
                {
                    block.Source.Add(Indent + Indent + Indent + line);
                }

                block.Source.Add(Indent + Indent + "}");
            }

            block.SurfaceLines.Add(forward.Name + "(" + SurfaceParameters(forward.Parameters) + ") -> " + forward.Return);
        }

        block.Source.Add(Indent + "}");
        _blocks.Add(block);
    }

    protected List<string> DefaultBody(FunctionShape shape, ProjectionMember forward, bool leaving)
    {
        var lines = new List<string>();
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
            lines.Add("return default;");
        }
        else if (leaving)
        {
            lines.Add("return;");
        }

        return lines;
    }

    protected static string Emptied(ParamShape item) => item.Text && !item.Optional ? "\"\"" : "default";

    protected static int FoldedOut(FunctionShape shape)
    {
        if (shape.Return != ReturnRole.Status || shape.Successes.Count != 1 || shape.StatusNonNegative)
        {
            return -1;
        }

        int count = 0;
        int index = -1;
        foreach (ParamShape item in shape.Params)
        {
            if (item.Role == ParamRole.Out && !item.PointerOut)
            {
                count++;
                index = item.Index;
            }
        }

        return count == 1 ? index : -1;
    }

    protected void EmitBridge(TableShape table, List<ProjectionMember> forwards)
    {
        string raw = Raw(table.Key);
        string bits = BitsName;
        var block = new ProjectionTypeBlock("class", table.BridgeName) { Surfaced = false };
        List<string> lines = block.Source;
        lines.Add(Indent + "internal static unsafe class " + table.BridgeName);
        lines.Add(Indent + "{");
        if (table.Form == TableForm.Context)
        {
            lines.Add(Indent + Indent + "public static " + table.InterfaceName + " FromRaw(" + raw + "* table, void* context)");
            lines.Add(Indent + Indent + "{");
            lines.Add(Indent + Indent + Indent + "return Unsafe.BitCast<" + bits + ", " + table.InterfaceName + ">(new " + bits + " { Self = context, Table = table });");
        }
        else
        {
            lines.Add(Indent + Indent + "public static " + table.InterfaceName + " FromRaw(void* self)");
            lines.Add(Indent + Indent + "{");
            lines.Add(Indent + Indent + Indent + "return Unsafe.BitCast<nint, " + table.InterfaceName + ">((nint)self);");
        }

        lines.Add(Indent + Indent + "}");
        lines.Add(string.Empty);
        lines.Add(Indent + Indent + "public static void* RawSelf(" + table.InterfaceName + " value)");
        lines.Add(Indent + Indent + "{");
        lines.Add(table.Form == TableForm.Context
            ? Indent + Indent + Indent + "return Unsafe.BitCast<" + table.InterfaceName + ", " + bits + ">(value).Self;"
            : Indent + Indent + Indent + "return (void*)Unsafe.BitCast<" + table.InterfaceName + ", nint>(value);");
        lines.Add(Indent + Indent + "}");
        lines.Add(string.Empty);
        lines.Add(Indent + Indent + "public static " + raw + "* RawTable(" + table.InterfaceName + " value)");
        lines.Add(Indent + Indent + "{");
        switch (table.Form)
        {
            case TableForm.Self or TableForm.ContextField:
                lines.Add(Indent + Indent + Indent + "return (" + raw + "*)RawSelf(value);");
                break;
            case TableForm.Context:
                lines.Add(Indent + Indent + Indent + "return (" + raw + "*)Unsafe.BitCast<" + table.InterfaceName + ", " + bits + ">(value).Table;");
                break;
            default:
                lines.Add(Indent + Indent + Indent + "void* owner = RawSelf(value);");
                lines.Add(Indent + Indent + Indent + "return owner == null ? null : *(" + raw + "**)owner;");
                break;
        }

        lines.Add(Indent + Indent + "}");
        for (int i = 0; i < table.Slots.Count; i++)
        {
            lines.Add(string.Empty);
            lines.AddRange(ForwardMethod(table, table.Slots[i], forwards[i]));
        }

        if (Answers(table))
        {
            lines.Add(string.Empty);
            lines.AddRange(OfMethod(table));
        }

        lines.Add(Indent + "}");
        _blocks.Add(block);
    }

    protected List<string> ForwardMethod(TableShape table, SlotShape slot, ProjectionMember forward)
    {
        string raw = Raw(table.Key);
        var lines = new List<string>
        {
            Indent + Indent + "public static " + forward.Return + " " + Declared(forward) + "(" + table.InterfaceName + " " + BridgeSelf + (forward.Parameters.Length > 0 ? ", " + forward.Parameters : string.Empty) + ")" + forward.Constraint,
            Indent + Indent + "{",
            Indent + Indent + Indent + raw + "* " + TableLocal + " = RawTable(" + BridgeSelf + ");",
        };
        if (slot.Optional)
        {
            lines.Add(Indent + Indent + Indent + "if (" + AbsentCondition(table, slot) + ")");
            lines.Add(Indent + Indent + Indent + "{");
            foreach (string line in DefaultBody(slot.Shape, forward, true))
            {
                lines.Add(Indent + Indent + Indent + Indent + line);
            }

            lines.Add(Indent + Indent + Indent + "}");
            lines.Add(string.Empty);
        }

        foreach (string line in forward.Body)
        {
            lines.Add(line.Length == 0 ? string.Empty : Indent + Indent + Indent + line);
        }

        lines.Add(Indent + Indent + "}");
        return lines;
    }

    protected string AbsentCondition(TableShape table, SlotShape slot)
    {
        string field = Identifier(slot.Field);
        string absent = TableLocal + "->" + field + " == null";
        if (table.SizeField.Length == 0)
        {
            return absent;
        }

        return absent + " || (nuint)((byte*)&" + TableLocal + "->" + field + " - (byte*)" + TableLocal + ") + (nuint)sizeof(void*) > " + SizeValue(table);
    }

    protected string SizeValue(TableShape table)
    {
        string type = SizeFieldType(table);
        string access = TableLocal + "->" + Identifier(table.SizeField);
        return type is "CLong" or "CULong" ? "(nuint)" + access + ".Value" : "(nuint)" + access;
    }

    protected string SizeFieldType(TableShape table)
    {
        StructDecl declaration = _module.Structs[_module.StructsByKey[table.Key].Index];
        for (int i = 0; i < declaration.Fields.Count; i++)
        {
            FieldDecl field = _module.Fields[declaration.Fields.Start + i];
            if (_module.Text(field.Name) == table.SizeField)
            {
                return Raw(field.Type);
            }
        }

        throw new InvalidOperationException("the size field " + table.SizeField + " is not in the table " + table.Key);
    }

    protected List<string> OfMethod(TableShape table)
    {
        string raw = Raw(table.Key);
        string slots = table.SlotsName + "<T>";
        var lines = new List<string>
        {
            Indent + Indent + "public static " + table.InterfaceName + " Of<T>(ref T " + ValueParameter + ", ulong " + ImplementedParameter + ") where T : struct, " + table.InterfaceName,
            Indent + Indent + "{",
        };
        string indent = Indent + Indent + Indent;
        if (CarriesTable(table))
        {
            lines.Add(indent + raw + "* " + TableLocal + " = (" + raw + "*)Unsafe.AsPointer(ref " + ValueParameter + ");");
            lines.Add(indent + "*" + TableLocal + " = default;");
            lines.AddRange(FillSlots(table, indent, TableLocal + "->", "->", "&" + slots + "."));
            if (table.Form == TableForm.ContextField)
            {
                lines.Add(indent + TableLocal + "->" + Identifier(table.ContextField) + " = Unsafe.AsPointer(ref " + ValueParameter + ");");
            }

            lines.Add(indent + "return FromRaw(" + TableLocal + ");");
        }
        else
        {
            lines.Add(indent + raw + "* " + TableLocal + " = (" + raw + "*)Unsafe.AsPointer(ref " + table.TablesName + "<T>.Table);");
            lines.Add(table.Form == TableForm.Context
                ? indent + "return FromRaw(" + TableLocal + ", Unsafe.AsPointer(ref " + ValueParameter + "));"
                : indent + "*(" + raw + "**)Unsafe.AsPointer(ref " + ValueParameter + ") = " + TableLocal + ";");
            if (table.Form == TableForm.Object)
            {
                lines.Add(indent + "return FromRaw(Unsafe.AsPointer(ref " + ValueParameter + "));");
            }
        }

        lines.Add(Indent + Indent + "}");
        return lines;
    }

    protected void EmitSlots(TableShape table, List<ProjectionMember> forwards)
    {
        var block = new ProjectionTypeBlock("class", table.SlotsName) { Surfaced = false };
        List<string> lines = block.Source;
        lines.Add(Indent + "internal static unsafe class " + table.SlotsName + "<T> where T : struct, " + table.InterfaceName);
        lines.Add(Indent + "{");
        bool written = false;
        for (int i = 0; i < table.Slots.Count; i++)
        {
            if (!IsAnswered(table.Slots[i]))
            {
                continue;
            }

            if (written)
            {
                lines.Add(string.Empty);
            }

            lines.AddRange(SlotFunction(table, table.Slots[i], forwards[i]));
            written = true;
        }

        lines.Add(Indent + "}");
        _blocks.Add(block);
    }

    protected List<string> SlotFunction(TableShape table, SlotShape slot, ProjectionMember forward, string? named = null, Func<string, string>? receiving = null, string? invoked = null) =>
        Trampoline(
            slot.Shape,
            forward,
            named ?? Identifier(slot.Field),
            objectParameter => receiving?.Invoke(objectParameter) ?? "ref T " + ThisLocal + " = ref Unsafe.AsRef<T>(" + objectParameter + ");",
            invoked ?? ThisLocal + "." + slot.Method,
            slot.Field + " of " + table.InterfaceName + " cannot be implemented by a CΔ type").Lines;

    /// <summary>The function C calls, which converts what C passes, calls <paramref name="invoked"/> and converts back.</summary>
    protected (List<string> Lines, bool Supported) Trampoline(FunctionShape shape, ProjectionMember forward, string named, Func<string, string> receiving, string invoked, string unsupportedMessage)
    {
        int folded = FoldedOut(shape);
        var parameters = new List<string>();
        var arguments = new List<string>();
        var before = new List<string>();
        var after = new List<string>();
        var ended = new List<string>();
        List<string> emptied = EmptiedOutputs(shape);
        string objectParameter = string.Empty;
        string foldedStore = string.Empty;
        bool unsupported = shape.EnumerateCount >= 0 || shape.Return == ReturnRole.Text;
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
                    arguments.Add(item.Optional ? name + " == null ? null : (CString?)" + CStringValue(name) : CStringValue(name));
                    break;
                case ParamRole.Out:
                    string local = ResultLocal + item.Index.ToString(CultureInfo.InvariantCulture);
                    TypeId pointee = PointeeOf(item.Type);
                    if (item.Index == folded)
                    {
                        foldedStore = Written(item, name, OutToRaw(item, ResultLocal + ".Value"));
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
                        ended.Add(local + ".Dispose();");
                    }

                    before.Add(OutType(item) + " " + local + " = default;");
                    arguments.Add("out " + local);
                    after.AddRange(Stored(item, name, OutToRaw(item, local)));
                    after.AddRange(EndedWhenUnasked(item, local));
                    break;
                case ParamRole.TextInOut:
                    arguments.Add("ref *(CString*)" + name);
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
                case ParamRole.Callback when CanPassBack(item):
                    arguments.Add(ApiName + "." + EmitOver(shape, item) + "(" + name + ", " + Identifier(shape.Params[item.Context].Name) + ")");
                    break;
                case ParamRole.TableContext or ParamRole.Context or ParamRole.ContextSize or ParamRole.Dropped:
                    break;
                case ParamRole.Sequence when item.Count >= 0 && item.Written < 0 && _module.Types[shape.Params[item.Count].Type.Index].Kind != TypeKind.Ptr:
                    string element = ElementOf(item.Type);
                    arguments.Add("new " + (item.ConstPointee ? "ReadOnlySpan<" : "Span<") + element + ">(" + ElementPointer(item.Type, name) + ", checked((int)" + Identifier(shape.Params[item.Count].Name) + "))");
                    break;
                case ParamRole.TableSequence:
                    arguments.Add("new " + SequenceType(item) + "((void*)" + name + ", checked((int)" + Identifier(shape.Params[item.Count].Name) + "))");
                    break;
                case ParamRole.Count when item.Index != shape.EnumerateCount:
                    break;
                case ParamRole.ReturnCount:
                    after.AddRange(Guarded(item, name, CountStore(item, name)));
                    break;
                case ParamRole.Plain:
                    arguments.Add(RawToVisible(item, name));
                    break;
                default:
                    unsupported = true;
                    break;
            }
        }

        string rawReturn = Raw(shape.RawReturn);
        var lines = new List<string>
        {
            Indent + Indent + "internal static " + rawReturn + " " + named + "(" + string.Join(", ", parameters) + ")",
            Indent + Indent + "{",
        };
        if (unsupported)
        {
            lines.Add(Indent + Indent + Indent + "throw Intrinsics.Panic(\"" + unsupportedMessage + "\"u8);");
            lines.Add(Indent + Indent + "}");
            return (lines, false);
        }

        foreach (ParamShape receiver in shape.Params.Where(item => item.Role == ParamRole.Object && item.Optional || item.FailsWhenNull))
        {
            string fallback = _module.Types[shape.RawReturn.Index].Kind is TypeKind.Void or TypeKind.NoReturn
                ? "return;"
                : shape.Return == ReturnRole.Status ? StatusReturn(rawReturn, Analysis.StatusTypes[shape.Status].FirstError(shape.StatusNonNegative)) : DefaultReturn(shape.RawReturn);
            lines.AddRange(WrittenWhenAbsent(Identifier(receiver.Name), [.. emptied, fallback]).Select(line => Indent + Indent + Indent + line));
        }

        string received = receiving(objectParameter);
        if (received.Length > 0)
        {
            lines.Add(Indent + Indent + Indent + received);
        }

        foreach (string line in before)
        {
            lines.Add(Indent + Indent + Indent + line);
        }

        string call = invoked + "(" + string.Join(", ", arguments) + ")";
        var body = new List<string>();
        if (shape.Return == ReturnRole.Status)
        {
            body.Add(forward.Return + " " + ResultLocal + " = " + call + ";");
            body.Add("if (" + ResultLocal + ".IsError)");
            body.Add("{");
            body.AddRange(ended.Concat(emptied).Select(line => Indent + line));
            body.Add(Indent + "return (" + rawReturn + ")(long)" + ResultLocal + "." + ErrorMember + ";");
            body.Add("}");
            body.Add(string.Empty);
            body.AddRange(after);
            if (foldedStore.Length > 0)
            {
                body.AddRange(Guarded(shape.Params[folded], Identifier(shape.Params[folded].Name), foldedStore));
                body.AddRange(EndedWhenUnasked(shape.Params[folded], ResultLocal + ".Value"));
            }

            Int128 success = shape.Successes.Count > 0 ? shape.Successes[0] : 0;
            bool several = shape.Successes.Count > 1 || shape.StatusNonNegative;
            body.Add("return (" + rawReturn + ")" + (several && folded < 0 ? "(long)" + ResultLocal + ".Value" : success.ToString(CultureInfo.InvariantCulture) + "L") + ";");
        }
        else if (shape.Return == ReturnRole.Void)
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

        foreach (string line in body)
        {
            lines.Add(line.Length == 0 ? string.Empty : Indent + Indent + Indent + line);
        }

        lines.Add(Indent + Indent + "}");
        return (lines, true);
    }

    protected static IEnumerable<string> Guarded(ParamShape item, string pointer, string store) =>
        item.Optional ? WrittenWhenPresent(pointer, store) : [store];

    protected static IEnumerable<string> EndedWhenUnasked(ParamShape item, string value) =>
        item.OwnedOut && item.Optional ? ["else", "{", Indent + value + ".Dispose();", "}"] : [];

    protected IEnumerable<string> Stored(ParamShape item, string pointer, string value) =>
        Guarded(item, pointer, Written(item, pointer, value));

    protected string Written(ParamShape item, string pointer, string value) => Written(PointeeOf(item.Type), pointer, value);

    protected string Written(TypeId pointee, string pointer, string value) =>
        SizedWriter(pointee) is { } writer
            ? ApiName + "." + writer + "(" + pointer + ", " + value + ", sizeof(" + Raw(pointee) + "));"
            : "*" + pointer + " = " + value + ";";

    private string? SizedWriter(TypeId type)
    {
        TypeNode node = _module.Types[type.Index];
        if (node.Kind != TypeKind.Struct || !Analysis.WritesWithinSize(type))
        {
            return null;
        }

        StructDecl declaration = _module.Structs[node.A];
        string key = _module.Text(declaration.Key);
        string name = SizedWriterPrefix + Analysis.TypeName(key);
        if (!_helpers.Add(name))
        {
            return name;
        }

        string raw = Raw(type);
        var lines = new List<string> { "int length = limit < sizeof(" + raw + ") ? limit : sizeof(" + raw + ");" };
        if (Analysis.SizeFields.TryGetValue(key, out int size) && size >= 0)
        {
            FieldDecl field = _module.Fields[declaration.Fields.Start + size];
            string held = Identifier(_module.Text(field.Name));
            string declared = "target->" + held + (Raw(field.Type) is "CLong" or "CULong" ? ".Value" : string.Empty);
            lines.Add("if (length < (int)((byte*)&target->" + held + " - (byte*)target) + sizeof(" + Raw(field.Type) + "))");
            lines.Add("{");
            lines.Add(Indent + "return;");
            lines.Add("}");
            lines.Add(string.Empty);
            lines.Add("value." + held + " = target->" + held + ";");
            lines.Add("ulong declared = " + declared + " <= 0 ? 0UL : (ulong)" + declared + ";");
            lines.Add("if (declared < (ulong)length)");
            lines.Add("{");
            lines.Add(Indent + "length = (int)declared;");
            lines.Add("}");
            lines.Add(string.Empty);
        }

        for (int i = 0; i < declaration.Fields.Count; i++)
        {
            FieldDecl field = _module.Fields[declaration.Fields.Start + i];
            if (Analysis.WritesWithinSize(field.Type))
            {
                string member = Identifier(_module.Text(field.Name));
                lines.AddRange(HeldWrites(field.Type, "target->" + member, "value." + member, 0));
            }
        }

        lines.Add("for (int cdByte = 0; cdByte < length; cdByte++)");
        lines.Add("{");
        lines.Add(Indent + "((byte*)target)[cdByte] = ((byte*)&value)[cdByte];");
        lines.Add("}");
        string indent = Indent + Indent;
        _apiMembers.Add((key, string.Join(
            "\n",
            [
                indent + "internal static void " + name + "(" + raw + "* target, " + raw + " value, int limit)",
                indent + "{",
                .. lines.Select(line => line.Length == 0 ? line : indent + Indent + line),
                indent + "}",
            ]), string.Empty));
        return name;
    }

    private List<string> HeldWrites(TypeId type, string target, string value, int depth)
    {
        TypeNode node = _module.Types[type.Index];
        if (node.Kind != TypeKind.Array)
        {
            return HeldWrite(type, depth == 0 ? "&" + target : "(" + Raw(type) + "*)Unsafe.AsPointer(ref " + target + ")", value);
        }

        string index = "cdIndex" + depth.ToString(CultureInfo.InvariantCulture);
        return
        [
            "for (int " + index + " = 0; " + index + " < " + node.B.ToString(CultureInfo.InvariantCulture) + "; " + index + "++)",
            "{",
            .. HeldWrites(new TypeId(node.A), target + "[" + index + "]", value + "[" + index + "]", depth + 1).Select(line => line.Length == 0 ? line : Indent + line),
            "}",
            string.Empty,
        ];
    }

    private List<string> HeldWrite(TypeId type, string pointer, string value)
    {
        string writer = SizedWriter(type)!;
        string raw = Raw(type);
        return
        [
            "{",
            Indent + "int cdOffset = (int)((byte*)(" + pointer + ") - (byte*)target);",
            Indent + "if (cdOffset < length)",
            Indent + "{",
            Indent + Indent + writer + "(" + pointer + ", " + value + ", length - cdOffset);",
            Indent + Indent + "int cdEnd = cdOffset + sizeof(" + raw + ") < length ? cdOffset + sizeof(" + raw + ") : length;",
            Indent + Indent + "for (int cdKept = cdOffset; cdKept < cdEnd; cdKept++)",
            Indent + Indent + "{",
            Indent + Indent + Indent + "((byte*)&value)[cdKept] = ((byte*)target)[cdKept];",
            Indent + Indent + "}",
            Indent + "}",
            "}",
            string.Empty,
        ];
    }

    protected string DefaultReturn(TypeId type) =>
        SizedReturn(type) is { } filler ? "return " + ApiName + "." + filler + "(default);" : "return default;";

    protected string Sized(TypeId type, string expression) =>
        SizedReturn(type) is { } filler ? ApiName + "." + filler + "(" + expression + ")" : expression;

    private string? SizedReturn(TypeId type)
    {
        TypeNode node = _module.Types[type.Index];
        if (node.Kind != TypeKind.Struct || !Analysis.ReturnsSize(type))
        {
            return null;
        }

        string key = _module.Text(_module.Structs[node.A].Key);
        string name = SizedReturnPrefix + Analysis.TypeName(key);
        if (!_helpers.Add(name))
        {
            return name;
        }

        string raw = Raw(type);
        string indent = Indent + Indent;
        _apiMembers.Add((key, string.Join(
            "\n",
            [
                indent + "internal static " + raw + " " + name + "(" + raw + " value)",
                indent + "{",
                .. SizeLines(type, "value", 0).Select(line => indent + Indent + line),
                indent + Indent + "return value;",
                indent + "}",
            ]), string.Empty));
        return name;
    }

    protected List<string> EmptiedOutputs(FunctionShape shape) =>
        [.. shape.Outputs.SelectMany(item => Stored(item, Identifier(item.Name), "default"))];

    protected static List<string> WrittenWhenAbsent(string pointer, IEnumerable<string> lines) =>
        ["if (" + pointer + " == null)", "{", .. lines.Select(line => Indent + line), "}", string.Empty];

    protected static string StatusReturn(string rawType, Int128 value)
    {
        string cast = "(" + rawType + ")(" + value.ToString(CultureInfo.InvariantCulture) + "L)";
        return "return " + (value < 0 ? "unchecked(" + cast + ")" : cast) + ";";
    }

    protected static string ResultDeclaration(FunctionShape shape, ProjectionMember forward, string call) =>
        forward.Return + " " + ResultLocal + " = " + (shape.Return is ReturnRole.Ref or ReturnRole.Typed ? "ref " : string.Empty) + call + ";";

    protected string ElementPointer(TypeId pointer, string name) =>
        ElementOf(pointer) == Raw(PointeeOf(pointer)) ? name : "(" + ElementOf(pointer) + "*)" + name;

    protected string OutToRaw(ParamShape item, string expression)
    {
        if (item.StructOut)
        {
            return "(" + Raw(PointeeOf(item.Type)) + ")" + expression;
        }

        if (item.Table >= 0)
        {
            TableShape held = Analysis.Tables[item.Table];
            return "(" + Raw(PointeeOf(item.Type)) + ")" + held.BridgeName + ".RawSelf(" + expression + ")";
        }

        if (item.Owner >= 0)
        {
            return expression + "." + HandleName;
        }

        return VisibleToRaw(PointeeOf(item.Type), expression);
    }

    protected string ReturnToRaw(FunctionShape shape, string expression)
    {
        switch (shape.Return)
        {
            case ReturnRole.Owned:
                return shape.ReturnOptional ? expression + " is { } owned ? owned." + HandleName + " : null" : expression + "." + HandleName;
            case ReturnRole.Bool:
                return "(" + Raw(shape.RawReturn) + ")(" + expression + " ? 1 : 0)";
            case ReturnRole.Enum:
                return "(" + Raw(shape.RawReturn) + ")" + expression;
            case ReturnRole.Table:
                return "(" + Raw(shape.RawReturn) + ")" + Analysis.Tables[shape.ReturnTable].BridgeName + ".RawSelf(" + expression + ")";
            case ReturnRole.Typed or ReturnRole.Ref:
                return "(" + Raw(shape.RawReturn) + ")Unsafe.AsPointer(ref Unsafe.AsRef(in " + expression + "))";
            case ReturnRole.Sequence:
                return "(" + Raw(shape.RawReturn) + ")Unsafe.AsPointer(ref Unsafe.AsRef(in " + expression + ".GetPinnableReference()))";
            default:
                return Sized(shape.RawReturn, VisibleToRaw(shape.RawReturn, expression));
        }
    }

    protected string RawToVisible(ParamShape item, string name)
    {
        TypeNode node = _module.Types[item.Type.Index];
        if (item.Owner >= 0)
        {
            string owner = OwnerName(item.Owner);
            return item.Optional ? name + " == null ? null : (" + owner + "?)" + OwnerValue(item.Owner, name) : OwnerValue(item.Owner, name);
        }

        if (item.Bool)
        {
            return name + " != 0";
        }

        if (item.EnumKey.Length > 0)
        {
            return "(" + EnumName(item.EnumKey) + ")" + name;
        }

        if (node.Kind == TypeKind.Enum && IsProjectedEnum(node))
        {
            return "(" + Projected(item.Type) + ")" + name;
        }

        return ToMapped(item.Type, name);
    }

    protected string VisibleToRaw(TypeId type, string expression)
    {
        TypeNode node = _module.Types[type.Index];
        if (node.Kind == TypeKind.Enum && IsProjectedEnum(node))
        {
            return "(" + Raw(type) + ")" + expression;
        }

        return ToRaw(type, expression);
    }
}
