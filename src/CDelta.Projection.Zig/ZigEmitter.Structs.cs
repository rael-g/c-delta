using System.Globalization;
using CDelta.Ir;
using CDelta.Projection;

namespace CDelta.Projection.Zig;

internal sealed partial class ZigEmitter
{
    private const string RequiredAnnotation = "ann.required";
    private const string ValueName = "value";
    private const string SlotSuffix = "_slot";
    private const string RawSuffix = "_raw";
    private const string WithPrefix = "with";
    private const string ElementSuffix = "Of";
    private const string ItemsName = "items";

    private void EmitStruct(StructShape shape)
    {
        StructDecl declaration = _module.Structs[_module.StructsByKey[shape.Key].Index];
        List<SlotShape> methods = _analysis.StructMethods.FirstOrDefault(set => set.Key == shape.Key)?.Methods ?? [];
        var reserved = new HashSet<string>(StringComparer.Ordinal);
        var accessors = new List<(StructFieldShape Field, string Method)>();
        foreach (SlotShape slot in methods)
        {
            string method = ZigNames.Bare(slot.Method);
            if (!reserved.Add(method))
            {
                Refuse(shape.Key + "." + slot.Field, DuplicateReason);
            }
        }

        foreach (StructFieldShape field in shape.Fields.Where(item => item.Role is StructFieldRole.Sequence or StructFieldRole.TextSequence or StructFieldRole.Bool or StructFieldRole.Table or StructFieldRole.TypedPointer or StructFieldRole.ArraySequence))
        {
            string method = ZigNames.Bare(_analysis.SlotName(shape.Key, field.Name));
            string with = WithPrefix + Capitalize(method);
            if (reserved.Contains(method) || reserved.Contains(with))
            {
                Refuse(shape.Key + "." + field.Name, DuplicateReason);
                continue;
            }

            reserved.Add(method);
            reserved.Add(with);
            accessors.Add((field, method));
        }

        if (shape.ContextTable >= 0)
        {
            reserved.Add(WithPrefix + Capitalize(ContextMethod(shape)));
        }

        var fieldNames = new Dictionary<string, string>(StringComparer.Ordinal);
        var fields = new List<string>();
        for (int i = 0; i < shape.Fields.Count; i++)
        {
            StructFieldShape field = shape.Fields[i];
            string stored = ZigNames.Bare(_analysis.FieldName(shape.Key, field.Name));
            if (reserved.Contains(stored))
            {
                stored += field.Role == StructFieldRole.Function ? SlotSuffix : RawSuffix;
            }

            while (!reserved.Add(stored))
            {
                stored += "_";
            }

            fieldNames[field.Name] = ZigNames.Of(stored);
            fields.Add(Indent + ZigNames.Of(stored) + ": " + FieldType(declaration, i, field) + ",");
        }

        string name = ZigNames.Of(shape.Name);
        var members = new List<List<string>>();
        foreach ((StructFieldShape field, string method) in accessors)
        {
            string stored = fieldNames[field.Name];
            switch (field.Role)
            {
                case StructFieldRole.Sequence:
                    members.AddRange(SequenceMembers(shape, field, ElementOf(field.Type), name, method, stored, fieldNames, reserved));
                    break;
                case StructFieldRole.ArraySequence:
                    members.AddRange(ArraySequenceMembers(shape, field, name, method, stored, fieldNames, reserved));
                    break;
                case StructFieldRole.TextSequence:
                    members.AddRange(SequenceMembers(shape, field, TextPointer, name, method, stored, fieldNames, reserved));
                    break;
                case StructFieldRole.TypedPointer:
                    members.AddRange(TypedMembers(field, name, method, stored, reserved));
                    break;
                case StructFieldRole.Bool:
                    members.AddRange(BoolMembers(field, name, method, stored, reserved));
                    break;
                default:
                    members.AddRange(TableMembers(field, name, method, stored, reserved));
                    break;
            }
        }

        foreach (SlotShape slot in methods)
        {
            if (!_refused.Contains(shape.Key + "." + slot.Field))
            {
                members.Add(StructMethod(shape, slot, name, fieldNames[slot.Field], reserved));
            }
        }

        if (shape.ContextTable >= 0)
        {
            members.Add(ContextWith(shape, name, fieldNames, reserved));
        }

        List<string> lines = DocLines(shape.Key);
        lines.Add("pub const " + name + " = extern struct {");
        lines.AddRange(fields);
        foreach (List<string> member in members)
        {
            lines.Add(string.Empty);
            lines.AddRange(member.Select(line => line.Length == 0 ? line : Indent + line));
        }

        lines.Add("};");
        _types.Add((name, Block(lines, 0)));
        if (shape.ElementTable >= 0)
        {
            EmitElementOf(shape, name, fields, fieldNames);
        }
    }

    private void EmitElementOf(StructShape shape, string name, List<string> fields, Dictionary<string, string> fieldNames)
    {
        TableShape table = _analysis.ElementTables[shape.ElementTable];
        string typed = name + ElementSuffix;
        string parameter = Unique(TypedName, []);
        var lines = new List<string>
        {
            "pub fn " + typed + "(comptime " + parameter + ": type) type {",
            Indent + "return extern struct {",
        };
        for (int i = 0; i < shape.Fields.Count; i++)
        {
            StructFieldShape field = shape.Fields[i];
            string line = field.Role == StructFieldRole.ElementCallback
                ? Indent + fieldNames[field.Name] + ": " + ReceivingType(field.Type, table.Slots.Single(slot => slot.Field == field.Name).ObjectIndex, parameter) + ","
                : fields[i];
            lines.Add(Indent + line);
        }

        lines.Add(Indent + "};");
        lines.Add("}");
        _types.Add((typed, Block(lines, 0)));
    }

    private string ReceivingType(TypeId function, int context, string receiver)
    {
        SigNode sig = _module.Sigs[_module.Types[function.Index].A];
        IEnumerable<string> parameters = _module.TypeLists[sig.Params.Index]
            .Select((encoded, i) => i == context ? "*" + receiver : Raw(SigParam.Decode(encoded).Type));
        return "?*const fn (" + string.Join(", ", parameters) + ") callconv(.c) " + Raw(sig.Return);
    }

    private static string Capitalize(string name) => name.Length == 0 ? name : char.ToUpperInvariant(name[0]) + name[1..];

    private string ContextMethod(StructShape shape) =>
        ZigNames.Bare(_analysis.SlotName(shape.Key, shape.Fields.Single(field => field.Role == StructFieldRole.ContextPointer).Name));

    private string FieldType(StructDecl declaration, int index, StructFieldShape field)
    {
        FieldDecl raw = _module.Fields[declaration.Fields.Start + index];
        TypeNode node = Node(field.Type);
        switch (field.Role)
        {
            case StructFieldRole.Text:
                return (field.Optional ? "?" : string.Empty) + "[*:0]const u8";
            case StructFieldRole.Owner:
                return OwnerName(field.Owner);
            case StructFieldRole.Enum when field.EnumKey.Length > 0:
                return EnumName(field.EnumKey);
            case StructFieldRole.Function:
                string type = Raw(field.Type);
                return new AnnotationSet(_module, raw.Attributes).Has(RequiredAnnotation) ? type.TrimStart('?') : type;
            case StructFieldRole.Plain:
                return Projected(field.Type);
            case StructFieldRole.StructPointer:
                return (field.Optional ? "?" : string.Empty) + "*" + (field.ConstPointee ? "const " : string.Empty) + Projected(PointeeOf(field.Type));
            case StructFieldRole.Array:
                return "[" + node.B.ToString(CultureInfo.InvariantCulture) + "]" + (field.Owner >= 0 ? OwnerName(field.Owner) : Projected(new TypeId(node.A)));
            default:
                return Raw(field.Type);
        }
    }

    private List<List<string>> SequenceMembers(StructShape shape, StructFieldShape field, string element, string name, string method, string stored, Dictionary<string, string> fieldNames, HashSet<string> reserved)
    {
        StructFieldShape counter = shape.Fields[field.Count];
        string count = fieldNames[counter.Name];
        string slice = (field.ConstPointee ? "[]const " : "[]") + element;
        string many = (field.ConstPointee ? "[*]const " : "[*]") + element;
        var scope = new HashSet<string>(reserved, StringComparer.Ordinal);
        string value = Unique(ValueName, scope);
        List<string> read = Function(
            "pub fn " + ZigNames.Of(method) + "(" + SelfName + ": " + name + ") " + slice,
            [
                "if (" + SelfName + "." + stored + " == null) {",
                Indent + "return &.{};",
                "}",
                "return @as(" + many + ", @ptrCast(" + SelfName + "." + stored + "))[0..@intCast(" + SelfName + "." + count + ")];",
            ]);
        List<string> write = Function(
            "pub fn " + WithPrefix + Capitalize(method) + "(" + SelfName + ": " + name + ", " + value + ": " + slice + ") " + name,
            [
                "var " + LocalPrefix + "copy = " + SelfName + ";",
                LocalPrefix + "copy." + stored + " = @ptrCast(" + Mutable(value + ".ptr", field.ConstPointee, field.Type) + ");",
                LocalPrefix + "copy." + count + " = @intCast(" + value + ".len);",
                "return " + LocalPrefix + "copy;",
            ]);
        return [read, write];
    }

    private List<List<string>> ArraySequenceMembers(StructShape shape, StructFieldShape field, string name, string method, string stored, Dictionary<string, string> fieldNames, HashSet<string> reserved)
    {
        string count = fieldNames[shape.Fields[field.Count].Name];
        TypeNode array = Node(field.Type);
        string element = field.Owner >= 0 ? OwnerName(field.Owner) : Projected(new TypeId(array.A));
        string whole = "*[" + array.B.ToString(CultureInfo.InvariantCulture) + "]" + element;
        var scope = new HashSet<string>(reserved, StringComparer.Ordinal);
        string value = Unique(ValueName, scope);
        string constness = field.ConstPointee ? "const " : string.Empty;
        List<string> read = Function(
            "pub fn " + ZigNames.Of(method) + "(" + SelfName + ": *" + constness + name + ") []" + constness + element,
            ["return @as(" + (field.ConstPointee ? "*const " + whole[1..] : whole) + ", @ptrCast(&" + SelfName + "." + stored + "))[0..@intCast(" + SelfName + "." + count + ")];"]);
        List<string> write = Function(
            "pub fn " + WithPrefix + Capitalize(method) + "(" + SelfName + ": " + name + ", " + value + ": []const " + element + ") " + name,
            [
                "var " + LocalPrefix + "copy = " + SelfName + ";",
                "@memcpy(@as(" + whole + ", @ptrCast(&" + LocalPrefix + "copy." + stored + "))[0.." + value + ".len], " + value + ");",
                LocalPrefix + "copy." + count + " = @intCast(" + value + ".len);",
                "return " + LocalPrefix + "copy;",
            ]);
        return [read, write];
    }

    private List<List<string>> TypedMembers(StructFieldShape field, string name, string method, string stored, HashSet<string> reserved)
    {
        var scope = new HashSet<string>(reserved, StringComparer.Ordinal);
        string type = Unique(TypedName, scope);
        string value = Unique(ValueName, scope);
        string held = SelfName + "." + stored + (field.Optional ? string.Empty : ".?");
        string returned = (field.Optional ? "?" : string.Empty) + "*" + (field.ConstPointee ? "const " : string.Empty) + type;
        List<string> read = Function(
            "pub fn " + ZigNames.Of(method) + "(" + SelfName + ": " + name + ", comptime " + type + ": type) " + returned,
            ["return @ptrCast(@alignCast(" + held + "));"]);
        List<string> write = Function(
            "pub fn " + WithPrefix + Capitalize(method) + "(" + SelfName + ": " + name + ", " + value + ": anytype) " + name,
            [
                "var " + LocalPrefix + "copy = " + SelfName + ";",
                LocalPrefix + "copy." + stored + " = @ptrCast(" + value + ");",
                "return " + LocalPrefix + "copy;",
            ]);
        return [read, write];
    }

    private List<List<string>> BoolMembers(StructFieldShape field, string name, string method, string stored, HashSet<string> reserved)
    {
        bool native = Node(field.Type).Kind == TypeKind.Bool;
        var scope = new HashSet<string>(reserved, StringComparer.Ordinal);
        string value = Unique(ValueName, scope);
        List<string> read = Function(
            "pub fn " + ZigNames.Of(method) + "(" + SelfName + ": " + name + ") bool",
            ["return " + SelfName + "." + stored + (native ? string.Empty : " != 0") + ";"]);
        List<string> write = Function(
            "pub fn " + WithPrefix + Capitalize(method) + "(" + SelfName + ": " + name + ", " + value + ": bool) " + name,
            [
                "var " + LocalPrefix + "copy = " + SelfName + ";",
                LocalPrefix + "copy." + stored + " = " + (native ? value : "@intFromBool(" + value + ")") + ";",
                "return " + LocalPrefix + "copy;",
            ]);
        return [read, write];
    }

    private List<List<string>> TableMembers(StructFieldShape field, string name, string method, string stored, HashSet<string> reserved)
    {
        TableShape table = _analysis.Tables[field.Table];
        string tableName = ZigNames.Of(table.Name);
        var scope = new HashSet<string>(reserved, StringComparer.Ordinal);
        string value = Unique(ValueName, scope);
        string pointer = SelfName + "." + stored;
        List<string> read = Function(
            "pub fn " + ZigNames.Of(method) + "(" + SelfName + ": " + name + ") " + tableName,
            ["return " + TableValue(table, pointer, PointeeOf(field.Type), string.Empty) + ";"]);
        List<string> write = Function(
            "pub fn " + WithPrefix + Capitalize(method) + "(" + SelfName + ": " + name + ", " + value + ": " + tableName + ") " + name,
            [
                "var " + LocalPrefix + "copy = " + SelfName + ";",
                LocalPrefix + "copy." + stored + " = @ptrCast(@alignCast(" + value + ".ptr));",
                "return " + LocalPrefix + "copy;",
            ]);
        return [read, write];
    }

    private List<string> StructMethod(StructShape shape, SlotShape slot, string name, string stored, HashSet<string> reserved)
    {
        var call = new SlotCall(args => SelfName + "." + stored + ".?(" + string.Join(", ", args) + ")", "@ptrCast(" + SelfName + ")");
        Member member = Build(slot.Shape, EnumerateMode.None, reserved, call, name);
        var parameters = new List<string> { SelfName + ": *" + name };
        parameters.AddRange(member.Parameters);
        return Function("pub fn " + ZigNames.Of(ZigNames.Bare(slot.Method)) + "(" + string.Join(", ", parameters) + ") " + member.Return, member.Body);
    }

    private List<string> ContextWith(StructShape shape, string name, Dictionary<string, string> fieldNames, HashSet<string> reserved)
    {
        TableShape table = _analysis.ContextTables[shape.ContextTable];
        var scope = new HashSet<string>(reserved, StringComparer.Ordinal);
        string type = Unique(TypedName, scope);
        string value = Unique(ValueName, scope);
        List<string> body = table.Slots.Count > 0 ? Trampolines(table, type, false) : [];
        body.Add("var " + LocalPrefix + "copy = " + SelfName + ";");
        foreach (StructFieldShape field in shape.Fields)
        {
            SlotShape? slot = table.Slots.FirstOrDefault(item => item.Field == field.Name);
            if (field.Role == StructFieldRole.ContextSlot && slot is not null)
            {
                body.Add(LocalPrefix + "copy." + fieldNames[field.Name] + " = " + SlotPointer(slot, type, "CdTrampolines") + ";");
            }
            else if (field.Role == StructFieldRole.ContextSlot)
            {
                body.Add(LocalPrefix + "copy." + fieldNames[field.Name] + " = null;");
            }
            else if (field.Role == StructFieldRole.ContextPointer)
            {
                body.Add(LocalPrefix + "copy." + fieldNames[field.Name] + " = @ptrCast(" + value + ");");
            }
        }

        var items = new List<string>();
        foreach (ElementList list in table.Elements)
        {
            StructFieldShape held = shape.Fields.Single(field => field.Name == list.ListField);
            string item = Unique(ItemsName, scope);
            items.Add(", " + item + ": []const " + ZigNames.Of(_analysis.TypeName(list.ElementKey)) + ElementSuffix + "(" + type + ")");
            body.Add(LocalPrefix + "copy." + fieldNames[held.Name] + " = @ptrCast(" + item + ".ptr);");
            body.Add(LocalPrefix + "copy." + fieldNames[shape.Fields[held.Count].Name] + " = @intCast(" + item + ".len);");
        }

        body.Add("return " + LocalPrefix + "copy;");
        return Function(
            "pub fn " + WithPrefix + Capitalize(ContextMethod(shape)) + "(" + SelfName + ": " + name + ", comptime " + type + ": type, " + value + ": *" + type + string.Concat(items) + ") " + name,
            body);
    }
}
