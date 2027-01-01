using System.Globalization;
using CDelta.Ir;

namespace CDelta.Projection.CSharp;

internal partial class ProjectionEmitter
{
    protected const string PrivatePrefix = "_";
    protected const string SequenceView = "Span";
    protected const string SequenceReadOnlyView = "ReadOnlySpan";
    protected const string ValueParameterName = "value";
    protected const string PinLocal = "pin";
    protected const string SetPrefix = "Set";

    protected void EmitStructs()
    {
        foreach (StructShape shape in Analysis.Structs)
        {
            EmitStruct(shape);
        }
    }

    protected virtual void EmitStruct(StructShape shape)
    {
        var block = new ProjectionTypeBlock("struct", shape.Name);
        List<string> lines = block.Source;
        lines.AddRange(DocLines(shape.Key).Select(line => Indent + line));
        lines.Add(Indent + Access + " unsafe struct " + shape.Name + (HasCallbackCell(shape) ? " : IDisposable" : string.Empty));
        lines.Add(Indent + "{");
        var surface = new List<(string Key, string Line)>();
        bool previousBlock = false;
        bool first = true;
        foreach (StructFieldShape field in shape.Fields)
        {
            var member = new List<string>();
            string line = StructField(shape, field, member);
            foreach (string text in line.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                surface.Add((shape.Key + "." + field.Name, text));
            }

            if (member.Count == 0)
            {
                continue;
            }

            bool multiline = member.Count > 1;
            if (!first && (multiline || previousBlock))
            {
                lines.Add(string.Empty);
            }

            lines.AddRange(member);
            previousBlock = multiline;
            first = false;
        }

        if (HasCallbackCell(shape))
        {
            surface.AddRange(CallbackProperties(shape, lines));
        }

        surface.AddRange(ElementProperties(shape, lines));

        surface.Sort((a, b) => string.CompareOrdinal(a.Key, b.Key));
        foreach ((string _, string line) in surface)
        {
            block.SurfaceLines.Add(line);
        }

        lines.Add(Indent + "}");
        _blocks.Add(block);
    }

    protected virtual string StructField(StructShape shape, StructFieldShape field, List<string> lines)
    {
        string member = Indent + Indent;
        string privateName = PrivatePrefix + field.Name;
        TypeNode node = _module.Types[field.Type.Index];
        switch (field.Role)
        {
            case StructFieldRole.Hidden:
                lines.Add(node.Kind == TypeKind.Array ? member + "private " + ArrayField(node, Mapped(new TypeId(node.A)), privateName) : member + "private " + FieldTypeName(field) + " " + privateName + ";");
                return string.Empty;
            case StructFieldRole.ContextSlot when !IsCallbackField(shape, field):
                lines.Add(member + "public " + Raw(field.Type) + " " + field.Member + ";");
                return field.Member + " -> " + Raw(field.Type);
            case StructFieldRole.ContextSlot:
                lines.Add(member + "private " + Raw(field.Type) + " " + privateName + ";");
                return string.Empty;
            case StructFieldRole.ContextPointer:
                lines.Add(member + "private void* " + privateName + ";");
                return string.Empty;
            case StructFieldRole.Count:
                lines.Add(member + "private " + Mapped(field.Type) + " " + privateName + ";");
                return string.Empty;
            case StructFieldRole.ElementCallback:
                lines.Add(member + "private " + Raw(field.Type) + " " + privateName + ";");
                return string.Empty;
            case StructFieldRole.Function:
                lines.Add(member + "public " + Raw(field.Type) + " " + field.Member + ";");
                return field.Member + " -> " + Raw(field.Type);
            case StructFieldRole.Array:
                string element = ArrayElementName(field);
                lines.Add(member + "public " + ArrayField(node, element, field.Member));
                return field.Member + " -> " + element + "[" + node.B.ToString(CultureInfo.InvariantCulture) + "]";
            case StructFieldRole.ArraySequence:
                return ArraySequenceProperty(shape, field, node, lines);
            case StructFieldRole.Sequence:
                return SequenceProperty(shape, field, ElementOf(field.Type), lines);
            case StructFieldRole.TextSequence:
                return SequenceProperty(shape, field, "CString", lines);
            case StructFieldRole.StructPointer:
                return StructPointerProperty(shape, field, lines);
            case StructFieldRole.TypedPointer:
                return TypedPointerProperty(shape, field, lines);
            case StructFieldRole.Bool:
                return BoolProperty(shape, field, lines);
            case StructFieldRole.Address:
                lines.Add(member + "public " + AddressType + " " + field.Member + ";");
                return field.Member + " -> " + AddressType;
            default:
                string type = FieldTypeName(field);
                lines.Add(member + "public " + type + " " + field.Member + ";");
                return field.Member + " -> " + type;
        }
    }

    protected virtual string ArraySequenceProperty(StructShape shape, StructFieldShape field, TypeNode array, List<string> lines)
    {
        string element = ArrayElementName(field);
        string storage = PrivatePrefix + field.Name;
        string view = (field.ConstPointee ? SequenceReadOnlyView : SequenceView) + "<" + element + ">";
        string read = "return new " + view + "((" + element + "*)Unsafe.AsPointer(ref " + storage + "[0]), " + FromCount(Raw(shape.Fields[field.Count].Type), PrivatePrefix + shape.Fields[field.Count].Name) + ");";
        lines.Add(Indent + Indent + "private " + ArrayField(array, element, storage));
        lines.Add(string.Empty);
        return ArraySequenceMembers(shape, field, element, view, array.B, string.Empty, read, lines);
    }

    protected string ArraySequenceMembers(StructShape shape, StructFieldShape field, string element, string view, int length, string attribute, string read, List<string> lines)
    {
        StructFieldShape counter = shape.Fields[field.Count];
        string index = "index";
        return Property(lines, view, field.Member, attribute, [read],
        [
            SequenceView + "<" + element + "> " + PinLocal + " = new " + SequenceView + "<" + element + ">((" + element + "*)Unsafe.AsPointer(ref " + PrivatePrefix + field.Name + "[0]), " + length.ToString(CultureInfo.InvariantCulture) + ");",
            "for (int " + index + " = 0; " + index + " < " + ValueParameterName + ".Length; " + index + "++)",
            "{",
            Indent + PinLocal + "[" + index + "] = " + ValueParameterName + "[" + index + "];",
            "}",
            string.Empty,
            PrivatePrefix + counter.Name + " = " + ToCount(Raw(counter.Type), ValueParameterName + ".Length") + ";",
        ]);
    }

    protected static string ArrayField(TypeNode array, string element, string name)
    {
        return element + "[] " + name + " = new " + element + "[" + array.B.ToString(CultureInfo.InvariantCulture) + "];";
    }

    protected string ArrayElementName(StructFieldShape field)
    {
        if (field.Owner >= 0)
        {
            return OwnerName(field.Owner);
        }

        TypeId element = new(_module.Types[field.Type.Index].A);
        TypeNode node = _module.Types[element.Index];
        return node.Kind == TypeKind.Enum && IsProjectedEnum(node) ? EnumName(_module.Text(_module.Enums[node.A].Key)) : Mapped(element);
    }

    protected virtual string FieldTypeName(StructFieldShape field)
    {
        switch (field.Role)
        {
            case StructFieldRole.Text:
                return "CString";
            case StructFieldRole.Owner:
                return OwnerName(field.Owner);
            case StructFieldRole.Table:
                return Analysis.Tables[field.Table].InterfaceName;
            case StructFieldRole.Enum when field.EnumKey.Length > 0:
                return EnumName(field.EnumKey);
            default:
                return IsMappedValue(field.Type) ? Mapped(field.Type) : Projected(field.Type);
        }
    }

    protected string SequenceProperty(StructShape shape, StructFieldShape field, string element, List<string> lines)
    {
        StructFieldShape counter = shape.Fields[field.Count];
        string pointer = PrivatePrefix + field.Name;
        string count = PrivatePrefix + counter.Name;
        string view = (field.ConstPointee ? SequenceReadOnlyView : SequenceView) + "<" + element + ">";
        string countType = Raw(counter.Type);
        lines.Add(Indent + Indent + "private " + element + "* " + pointer + ";");
        lines.Add(string.Empty);
        return Property(lines, view, field.Member, string.Empty,
            ["return new " + view + "(" + pointer + ", " + FromCount(countType, count) + ");"],
            [
                "fixed (" + element + "* " + PinLocal + " = " + ValueParameterName + ")",
                "{",
                Indent + pointer + " = " + PinLocal + ";",
                "}",
                string.Empty,
                count + " = " + ToCount(countType, ValueParameterName + ".Length") + ";",
            ]);
    }

    protected string StructPointerProperty(StructShape shape, StructFieldShape field, List<string> lines)
    {
        string storage = PrivatePrefix + field.Name;
        string pointee = Mapped(PointeeOf(field.Type));
        string view = (field.ConstPointee ? "ref readonly " : "ref ") + pointee;
        string indent = Indent + Indent;
        string set = SetPrefix + field.Member;
        lines.Add(indent + "private " + pointee + "* " + storage + ";");
        lines.Add(string.Empty);
        string read = Property(lines, view, field.Member, string.Empty, ["return ref Unsafe.AsRef<" + pointee + ">(" + storage + ");"], null);
        lines.Add(string.Empty);
        lines.Add(indent + "public void " + set + "(ref " + pointee + " " + ValueParameterName + ")");
        lines.Add(indent + "{");
        lines.Add(indent + Indent + storage + " = (" + pointee + "*)Unsafe.AsPointer(ref " + ValueParameterName + ");");
        lines.Add(indent + "}");
        return read + "\n" + set + "(ref " + pointee + " " + ValueParameterName + ") -> void";
    }

    protected string TypedPointerProperty(StructShape shape, StructFieldShape field, List<string> lines)
    {
        string storage = PrivatePrefix + field.Name;
        string indent = Indent + Indent;
        string set = SetPrefix + field.Member + "<" + TypeParameter + ">";
        string read = field.Member + "<" + TypeParameter + ">";
        lines.Add(indent + "private void* " + storage + ";");
        lines.Add(string.Empty);
        lines.Add(indent + "public ref " + TypeParameter + " " + read + "()" + TypedConstraint);
        lines.Add(indent + "{");
        lines.Add(indent + Indent + "return ref Unsafe.AsRef<" + TypeParameter + ">(" + storage + ");");
        lines.Add(indent + "}");
        lines.Add(string.Empty);
        lines.Add(indent + "public void " + set + "(ref " + TypeParameter + " " + ValueParameterName + ")" + TypedConstraint);
        lines.Add(indent + "{");
        lines.Add(indent + Indent + storage + " = Unsafe.AsPointer(ref " + ValueParameterName + ");");
        lines.Add(indent + "}");
        return read + "() -> ref " + TypeParameter + "\n" + set + "(ref " + TypeParameter + " " + ValueParameterName + ") -> void";
    }

    protected string BoolProperty(StructShape shape, StructFieldShape field, List<string> lines)
    {
        string storage = PrivatePrefix + field.Name;
        string rawType = Raw(field.Type);
        bool wide = rawType is "CLong" or "CULong";
        lines.Add(Indent + Indent + "private " + rawType + " " + storage + ";");
        lines.Add(string.Empty);
        return Property(lines, "bool", field.Member, string.Empty,
            ["return " + storage + (wide ? ".Value" : string.Empty) + " != 0;"],
            [storage + " = " + ToCount(rawType, "(" + ValueParameterName + " ? 1 : 0)") + ";"]);
    }

    protected static string Property(List<string> lines, string type, string name, string attribute, List<string> get, List<string>? set)
    {
        string member = Indent + Indent;
        string body = member + Indent;
        lines.Add(member + "public " + type + " " + name);
        lines.Add(member + "{");
        if (attribute.Length > 0)
        {
            lines.Add(body + attribute);
        }

        lines.Add(body + "get");
        lines.Add(body + "{");
        lines.AddRange(get.Select(line => body + Indent + line));
        lines.Add(body + "}");
        if (set is not null)
        {
            lines.Add(string.Empty);
            lines.Add(body + "set");
            lines.Add(body + "{");
            lines.AddRange(set.Select(line => line.Length == 0 ? line : body + Indent + line));
            lines.Add(body + "}");
        }

        lines.Add(member + "}");
        return name + " -> " + type;
    }
}
