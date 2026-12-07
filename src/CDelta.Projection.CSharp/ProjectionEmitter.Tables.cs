using System.Globalization;
using System.Text;
using CDelta.Ir;

namespace CDelta.Projection.CSharp;

internal sealed partial class ProjectionEmitter
{
    private const string BitsName = "TableBits";
    private const string BridgeSelf = "self";
    private const string TableLocal = "table";
    private const string ValueParameter = "value";
    private const string ImplementedParameter = "implemented";
    private const string ThisLocal = "self";
    private const string ResultLocal = "result";
    private const string ErrorMember = "Error";
    private const string AttributeTable = "CTable";

    private sealed record SlotCall(Func<List<string>, string> Call, Func<ParamShape, string> ObjectArgument);

    private string TableFormName(TableShape table) => table.Form switch
    {
        TableForm.Self => "CTableForm.Self",
        TableForm.Context => "CTableForm.Context",
        _ => "CTableForm.Object",
    };

    private void EmitTables()
    {
        if (analysis.Tables.Count == 0)
        {
            return;
        }

        if (analysis.Tables.Any(table => table.Form == TableForm.Context))
        {
            var bits = new ProjectionTypeBlock("struct", BitsName) { Surfaced = false };
            bits.Source.Add(Indent + "internal unsafe struct " + BitsName);
            bits.Source.Add(Indent + "{");
            bits.Source.Add(Indent + Indent + "public void* Self;");
            bits.Source.Add(Indent + Indent + "public void* Table;");
            bits.Source.Add(Indent + "}");
            _blocks.Add(bits);
        }

        foreach (TableShape table in analysis.Tables)
        {
            EmitTable(table);
        }
    }

    private void EmitTable(TableShape table)
    {
        string raw = Raw(table.Key);
        var forwards = new List<ProjectionMember>();
        foreach (SlotShape slot in table.Slots)
        {
            string field = Identifier(slot.Field);
            var call = new SlotCall(
                args => TableLocal + "->" + field + "(" + string.Join(", ", args) + ")",
                item => "(" + Raw(item.Type) + ")" + (table.Form == TableForm.Self ? TableLocal : table.BridgeName + ".RawSelf(" + BridgeSelf + ")"));
            forwards.Add(Build(slot.Shape, slot.Method, EnumerateMode.None, call));
        }

        EmitInterface(table, forwards);
        EmitBridge(table, forwards);
        EmitSlots(table, forwards);
        if (table.Form != TableForm.Self)
        {
            var tables = new ProjectionTypeBlock("class", table.TablesName) { Surfaced = false };
            tables.Source.Add(Indent + "internal static unsafe class " + table.TablesName + "<T> where T : struct, " + table.InterfaceName);
            tables.Source.Add(Indent + "{");
            tables.Source.Add(Indent + Indent + "internal static " + raw + " Table;");
            tables.Source.Add(Indent + "}");
            _blocks.Add(tables);
        }
    }

    private void EmitInterface(TableShape table, List<ProjectionMember> forwards)
    {
        var block = new ProjectionTypeBlock("interface", table.InterfaceName);
        block.Source.Add(Indent + "[" + AttributeTable + "(typeof(" + Raw(table.Key) + "), " + TableFormName(table) + ", typeof(" + table.BridgeName + "))]");
        block.Source.Add(Indent + Access + " interface " + table.InterfaceName);
        block.Source.Add(Indent + "{");
        for (int i = 0; i < table.Slots.Count; i++)
        {
            ProjectionMember forward = forwards[i];
            string signature = Indent + Indent + forward.Return + " " + forward.Name + "(" + forward.Parameters + ")";
            if (!table.Slots[i].Optional)
            {
                block.Source.Add(signature + ";");
            }
            else
            {
                block.Source.Add(signature);
                block.Source.Add(Indent + Indent + "{");
                foreach (string line in DefaultBody(table.Slots[i].Shape, false))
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

    private List<string> DefaultBody(FunctionShape shape, bool leaving)
    {
        var lines = new List<string>();
        int folded = FoldedOut(shape);
        foreach (ParamShape item in shape.Params)
        {
            if (item.Role == ParamRole.Out && item.Index != folded)
            {
                lines.Add(Local(shape, item) + " = default;");
            }
        }

        if (shape.Return != ReturnRole.Void)
        {
            lines.Add("return default;");
        }
        else if (leaving)
        {
            lines.Add("return;");
        }

        return lines;
    }

    private static int FoldedOut(FunctionShape shape)
    {
        if (shape.Return != ReturnRole.Status || shape.Successes.Count != 1 || shape.StatusNonNegative)
        {
            return -1;
        }

        int count = 0;
        int index = -1;
        foreach (ParamShape item in shape.Params)
        {
            if (item.Role == ParamRole.Out)
            {
                count++;
                index = item.Index;
            }
        }

        return count == 1 ? index : -1;
    }

    private void EmitBridge(TableShape table, List<ProjectionMember> forwards)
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
            case TableForm.Self:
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

        lines.Add(string.Empty);
        lines.AddRange(OfMethod(table));
        lines.Add(Indent + "}");
        _blocks.Add(block);
    }

    private List<string> ForwardMethod(TableShape table, SlotShape slot, ProjectionMember forward)
    {
        string raw = Raw(table.Key);
        var lines = new List<string>
        {
            Indent + Indent + "public static " + forward.Return + " " + forward.Name + "(" + table.InterfaceName + " " + BridgeSelf + (forward.Parameters.Length > 0 ? ", " + forward.Parameters : string.Empty) + ")",
            Indent + Indent + "{",
            Indent + Indent + Indent + raw + "* " + TableLocal + " = RawTable(" + BridgeSelf + ");",
        };
        if (slot.Optional)
        {
            string field = Identifier(slot.Field);
            string absent = TableLocal + "->" + field + " == null";
            if (table.SizeField.Length > 0)
            {
                absent += " || (nuint)((byte*)&" + TableLocal + "->" + field + " - (byte*)" + TableLocal + ") + (nuint)sizeof(void*) > " + SizeValue(table);
            }

            lines.Add(Indent + Indent + Indent + "if (" + absent + ")");
            lines.Add(Indent + Indent + Indent + "{");
            foreach (string line in DefaultBody(slot.Shape, true))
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

    private string SizeValue(TableShape table)
    {
        string type = SizeFieldType(table);
        string access = TableLocal + "->" + Identifier(table.SizeField);
        return type is "CLong" or "CULong" ? "(nuint)" + access + ".Value" : "(nuint)" + access;
    }

    private string SizeFieldType(TableShape table)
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

    private List<string> OfMethod(TableShape table)
    {
        string raw = Raw(table.Key);
        string slots = table.SlotsName + "<T>";
        var lines = new List<string>
        {
            Indent + Indent + "public static " + table.InterfaceName + " Of<T>(ref T " + ValueParameter + ", ulong " + ImplementedParameter + ") where T : struct, " + table.InterfaceName,
            Indent + Indent + "{",
        };
        string selected = table.Form == TableForm.Self
            ? "(" + raw + "*)Unsafe.AsPointer(ref " + ValueParameter + ")"
            : "(" + raw + "*)Unsafe.AsPointer(ref " + table.TablesName + "<T>.Table)";
        lines.Add(Indent + Indent + Indent + raw + "* " + TableLocal + " = " + selected + ";");
        if (table.Form == TableForm.Self)
        {
            lines.Add(Indent + Indent + Indent + "*" + TableLocal + " = default;");
        }

        for (int i = 0; i < table.Slots.Count; i++)
        {
            SlotShape slot = table.Slots[i];
            string assign = TableLocal + "->" + Identifier(slot.Field) + " = &" + slots + "." + Identifier(slot.Field) + ";";
            if (slot.Optional)
            {
                lines.Add(Indent + Indent + Indent + "if ((" + ImplementedParameter + " & " + (1UL << i).ToString(CultureInfo.InvariantCulture) + "UL) != 0)");
                lines.Add(Indent + Indent + Indent + "{");
                lines.Add(Indent + Indent + Indent + Indent + assign);
                lines.Add(Indent + Indent + Indent + "}");
            }
            else
            {
                lines.Add(Indent + Indent + Indent + assign);
            }
        }

        if (table.SizeField.Length > 0)
        {
            lines.Add(Indent + Indent + Indent + TableLocal + "->" + Identifier(table.SizeField) + " = " + ToCount(SizeFieldType(table), "sizeof(" + raw + ")") + ";");
        }

        switch (table.Form)
        {
            case TableForm.Self:
                lines.Add(Indent + Indent + Indent + "return FromRaw(" + TableLocal + ");");
                break;
            case TableForm.Context:
                lines.Add(Indent + Indent + Indent + "return FromRaw(" + TableLocal + ", Unsafe.AsPointer(ref " + ValueParameter + "));");
                break;
            default:
                lines.Add(Indent + Indent + Indent + "*(" + raw + "**)Unsafe.AsPointer(ref " + ValueParameter + ") = " + TableLocal + ";");
                lines.Add(Indent + Indent + Indent + "return FromRaw(Unsafe.AsPointer(ref " + ValueParameter + "));");
                break;
        }

        lines.Add(Indent + Indent + "}");
        return lines;
    }

    private void EmitSlots(TableShape table, List<ProjectionMember> forwards)
    {
        var block = new ProjectionTypeBlock("class", table.SlotsName) { Surfaced = false };
        List<string> lines = block.Source;
        lines.Add(Indent + "internal static unsafe class " + table.SlotsName + "<T> where T : struct, " + table.InterfaceName);
        lines.Add(Indent + "{");
        for (int i = 0; i < table.Slots.Count; i++)
        {
            if (i > 0)
            {
                lines.Add(string.Empty);
            }

            lines.AddRange(SlotFunction(table, table.Slots[i], forwards[i]));
        }

        lines.Add(Indent + "}");
        _blocks.Add(block);
    }

    private List<string> SlotFunction(TableShape table, SlotShape slot, ProjectionMember forward)
    {
        FunctionShape shape = slot.Shape;
        int folded = FoldedOut(shape);
        var parameters = new List<string>();
        var arguments = new List<string>();
        var before = new List<string>();
        var after = new List<string>();
        string objectParameter = string.Empty;
        string foldedStore = string.Empty;
        foreach (ParamShape item in shape.Params)
        {
            string name = item.Name;
            parameters.Add(Raw(item.Type) + " " + name);
            switch (item.Role)
            {
                case ParamRole.Object:
                    objectParameter = name;
                    break;
                case ParamRole.Text:
                    arguments.Add(item.Optional ? name + " == null ? null : (CString?)new CString { Pointer = " + name + " }" : "new CString { Pointer = " + name + " }");
                    break;
                case ParamRole.Out:
                    TypeId pointee = PointeeOf(item.Type);
                    string visible = IsMappedValue(pointee) ? Mapped(pointee) : Projected(pointee);
                    string store = "*" + name + " = " + VisibleToRaw(pointee, ResultLocal + item.Index.ToString(CultureInfo.InvariantCulture)) + ";";
                    if (item.Index == folded)
                    {
                        foldedStore = "*" + name + " = " + VisibleToRaw(pointee, ResultLocal + ".Value") + ";";
                        break;
                    }

                    string local = ResultLocal + item.Index.ToString(CultureInfo.InvariantCulture);
                    before.Add(visible + " " + local + " = default;");
                    arguments.Add("out " + local);
                    after.Add(store);
                    break;
                default:
                    arguments.Add(RawToVisible(item, name));
                    break;
            }
        }

        string rawReturn = Raw(shape.RawReturn);
        var lines = new List<string>
        {
            Indent + Indent + "internal static " + rawReturn + " " + Identifier(slot.Field) + "(" + string.Join(", ", parameters) + ")",
            Indent + Indent + "{",
            Indent + Indent + Indent + "ref T " + ThisLocal + " = ref Unsafe.AsRef<T>(" + objectParameter + ");",
        };
        foreach (string line in before)
        {
            lines.Add(Indent + Indent + Indent + line);
        }

        string call = ThisLocal + "." + slot.Method + "(" + string.Join(", ", arguments) + ")";
        var body = new List<string>();
        if (shape.Return == ReturnRole.Status)
        {
            body.Add(forward.Return + " " + ResultLocal + " = " + call + ";");
            body.AddRange(after);
            body.Add("if (" + ResultLocal + ".IsError)");
            body.Add("{");
            body.Add(Indent + "return (" + rawReturn + ")(long)" + ResultLocal + "." + ErrorMember + ";");
            body.Add("}");
            body.Add(string.Empty);
            if (foldedStore.Length > 0)
            {
                body.Add(foldedStore);
            }

            Int128 success = shape.Successes.Count > 0 ? shape.Successes[0] : 0;
            body.Add("return (" + rawReturn + ")" + success.ToString(CultureInfo.InvariantCulture) + "L;");
        }
        else if (shape.Return == ReturnRole.Void)
        {
            body.Add(call + ";");
            body.AddRange(after);
        }
        else
        {
            string returned = IsMappedValue(shape.RawReturn) ? Mapped(shape.RawReturn) : Projected(shape.RawReturn);
            body.Add(returned + " " + ResultLocal + " = " + call + ";");
            body.AddRange(after);
            body.Add("return " + VisibleToRaw(shape.RawReturn, ResultLocal) + ";");
        }

        foreach (string line in body)
        {
            lines.Add(line.Length == 0 ? string.Empty : Indent + Indent + Indent + line);
        }

        lines.Add(Indent + Indent + "}");
        return lines;
    }

    private string RawToVisible(ParamShape item, string name)
    {
        TypeNode node = _module.Types[item.Type.Index];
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

    private string VisibleToRaw(TypeId type, string expression)
    {
        TypeNode node = _module.Types[type.Index];
        if (node.Kind == TypeKind.Enum && IsProjectedEnum(node))
        {
            return "(" + Raw(type) + ")" + expression;
        }

        return ToRaw(type, expression);
    }
}
