using System.Globalization;
using System.Text;
using System.Xml;
using CDelta.Ir;

namespace CDelta.Backend.C;

internal sealed class DebugFormatterWriter
{
    private const string StructPrefix = "struct ";
    private const string DataMarker = "@@DATA@@";
    private const string NatvisNamespace = "http://schemas.microsoft.com/vstudio/debugger/natvis/2010";

    private readonly SortedDictionary<string, bool> _slices = new(StringComparer.Ordinal);
    private readonly SortedSet<string> _optionals = new(StringComparer.Ordinal);
    private readonly SortedSet<string> _results = new(StringComparer.Ordinal);
    private readonly SortedDictionary<string, List<string>> _unions = new(StringComparer.Ordinal);
    private readonly SortedDictionary<string, (string Name, List<(Int128 Value, string Member)> Members)> _enums = new(StringComparer.Ordinal);
    private readonly SortedDictionary<int, string> _errors = [];

    public DebugFormatterWriter(Module module, CNames names)
    {
        foreach ((string name, int code) in module.ErrorNames)
        {
            _errors[code] = name;
        }

        foreach (TypeNode node in module.Types)
        {
            try
            {
                Collect(module, names, node);
            }
            catch (NotSupportedException)
            {
            }
        }
    }

    private void Collect(Module module, CNames names, TypeNode node)
    {
        switch (node.Kind)
        {
            case TypeKind.Slice:
                _slices[CTypes.SliceName(module, names, node)] = node.Flags.HasFlag(TypeFlags.Const) && module.Types[node.A].Kind == TypeKind.U8;
                break;
            case TypeKind.Optional:
                _optionals.Add(CTypes.OptionalName(module, names, node));
                break;
            case TypeKind.Result when module.Types[node.A].Kind != TypeKind.Void:
                _results.Add(CTypes.ResultName(module, names, node));
                break;
            case TypeKind.Union:
                UnionDecl union = module.Unions[node.A];
                _unions[names.Union(new UnionId(node.A))] = [.. Enumerable.Range(0, union.Members.Count).Select(i => MemberName(IrPrinter.TypeText(module, module.UnionMembers[union.Members.Start + i])))];
                break;
            case TypeKind.Enum when !CNames.IsImported(module, module.Enums[node.A].Origin):
                EnumDecl declaration = module.Enums[node.A];
                _enums[names.Enum(new EnumId(node.A))] = (
                    module.Text(declaration.Name),
                    [.. Enumerable.Range(0, declaration.Members.Count).Select(i => module.EnumMembers[declaration.Members.Start + i]).Select(member => (member.Value, module.Text(member.Name)))]);
                break;
        }
    }

    public DebugFormatters Write() => new(
        Gdb.Replace(DataMarker, PythonData()),
        Lldb.Replace(DataMarker, PythonData()),
        Natvis());

    private static string MemberName(string typeText) =>
        typeText.StartsWith(StructPrefix, StringComparison.Ordinal) ? typeText[StructPrefix.Length..] : typeText;

    private string PythonData()
    {
        var text = new StringBuilder();
        text.Append("ERRORS = {").AppendJoin(", ", _errors.Select(error => error.Key.ToString(CultureInfo.InvariantCulture) + ": " + Quote(error.Value))).Append("}\n");
        text.Append("STRINGS = {").AppendJoin(", ", _slices.Where(slice => slice.Value).Select(slice => Quote(slice.Key))).Append("}\n");
        text.Append("SLICES = {").AppendJoin(", ", _slices.Where(slice => !slice.Value).Select(slice => Quote(slice.Key))).Append("}\n");
        text.Append("OPTIONALS = {").AppendJoin(", ", _optionals.Select(Quote)).Append("}\n");
        text.Append("RESULTS = {").AppendJoin(", ", _results.Select(Quote)).Append("}\n");
        text.Append("UNIONS = {").AppendJoin(", ", _unions.Select(union => Quote(union.Key) + ": [" + string.Join(", ", union.Value.Select(Quote)) + "]")).Append("}\n");
        text.Append("ENUMS = {").AppendJoin(
            ", ",
            _enums.Select(item => Quote(item.Key) + ": (" + Quote(item.Value.Name) + ", {" + string.Join(", ", item.Value.Members.Select(member => member.Value.ToString(CultureInfo.InvariantCulture) + ": " + Quote(member.Member))) + "})")).Append("}\n");
        return text.ToString();
    }

    private static string Quote(string value)
    {
        var text = new StringBuilder("\"");
        foreach (char c in value)
        {
            text.Append(c switch
            {
                '\\' => "\\\\",
                '"' => "\\\"",
                '\n' => "\\n",
                '\r' => "\\r",
                < ' ' => "\\x" + ((int)c).ToString("x2", CultureInfo.InvariantCulture),
                _ => c.ToString(),
            });
        }

        return text.Append('"').ToString();
    }

    private string Natvis()
    {
        using var stream = new MemoryStream();
        var settings = new XmlWriterSettings { Indent = true, IndentChars = "  ", Encoding = new UTF8Encoding(false), OmitXmlDeclaration = false };
        using (var writer = XmlWriter.Create(stream, settings))
        {
            writer.WriteStartDocument();
            writer.WriteStartElement("AutoVisualizer", NatvisNamespace);
            foreach ((string name, bool isString) in _slices)
            {
                writer.WriteStartElement("Type");
                writer.WriteAttributeString("Name", name);
                if (isString)
                {
                    writer.WriteElementString("DisplayString", "{ptr,[len]s8}");
                    writer.WriteElementString("StringView", "ptr,[len]s8");
                }
                else
                {
                    writer.WriteElementString("DisplayString", "len = {len}");
                    writer.WriteStartElement("Expand");
                    writer.WriteStartElement("ArrayItems");
                    writer.WriteElementString("Size", "len");
                    writer.WriteElementString("ValuePointer", "ptr");
                    writer.WriteEndElement();
                    writer.WriteEndElement();
                }

                writer.WriteEndElement();
            }

            foreach (string name in _optionals)
            {
                writer.WriteStartElement("Type");
                writer.WriteAttributeString("Name", name);
                DisplayString(writer, "!has", "None");
                DisplayString(writer, null, "{value}");
                writer.WriteEndElement();
            }

            foreach (string name in _results)
            {
                writer.WriteStartElement("Type");
                writer.WriteAttributeString("Name", name);
                DisplayString(writer, "err == 0", "Ok({value})");
                foreach ((int code, string error) in _errors)
                {
                    DisplayString(writer, "err == " + code.ToString(CultureInfo.InvariantCulture), "Err(" + error + ")");
                }

                DisplayString(writer, null, "Err({err})");
                writer.WriteEndElement();
            }

            foreach ((string name, List<string> members) in _unions)
            {
                writer.WriteStartElement("Type");
                writer.WriteAttributeString("Name", name);
                for (int i = 0; i < members.Count; i++)
                {
                    DisplayString(writer, "tag == " + UnionDecl.TagOf(i).ToString(CultureInfo.InvariantCulture), members[i] + "({payload.m" + i.ToString(CultureInfo.InvariantCulture) + "})");
                }

                writer.WriteEndElement();
            }

            writer.WriteEndElement();
            writer.WriteEndDocument();
        }

        return settings.Encoding.GetString(stream.ToArray());
    }

    private static void DisplayString(XmlWriter writer, string? condition, string value)
    {
        writer.WriteStartElement("DisplayString");
        if (condition is not null)
        {
            writer.WriteAttributeString("Condition", condition);
        }

        writer.WriteString(value);
        writer.WriteEndElement();
    }

    private const string Gdb = """
        import gdb

        MAX_ELEMENTS = 1000
        MAX_TEXT = 4096
        @@DATA@@

        def _text(value):
            length = int(value['len'])
            if length <= 0:
                return ''
            shown = min(length, MAX_TEXT)
            raw = bytes(gdb.selected_inferior().read_memory(int(value['ptr']), shown))
            text = raw.decode('utf-8', errors='replace')
            return text + '...' if length > shown else text


        class Printer:
            def __init__(self, value):
                self.value = value

            def to_string(self):
                try:
                    return self.render()
                except gdb.error:
                    return '<unreadable>'


        class StringPrinter(Printer):
            def render(self):
                return _text(self.value)

            def display_hint(self):
                return 'string'


        class SlicePrinter(Printer):
            def render(self):
                return 'len %d' % int(self.value['len'])

            def children(self):
                try:
                    count = min(int(self.value['len']), MAX_ELEMENTS)
                    pointer = self.value['ptr']
                    if count > 0:
                        gdb.selected_inferior().read_memory(int(pointer), count * pointer.type.target().sizeof)
                except gdb.error:
                    return
                for index in range(count):
                    yield '[%d]' % index, pointer[index]

            def display_hint(self):
                return 'array'


        class OptionalPrinter(Printer):
            def render(self):
                if not self.value['has']:
                    return 'None'
                return str(self.value['value'])


        class ResultPrinter(Printer):
            def render(self):
                code = int(self.value['err'])
                if code == 0:
                    return 'Ok(%s)' % self.value['value']
                return 'Err(%s)' % ERRORS.get(code, code)


        class UnionPrinter(Printer):
            def render(self):
                tag = int(self.value['tag'])
                members = UNIONS[self.value.type.unqualified().name]
                if not 0 < tag <= len(members):
                    return 'tag %d' % tag
                return '%s(%s)' % (members[tag - 1], self.value['payload']['m%d' % (tag - 1)])


        class EnumPrinter(Printer):
            def render(self):
                name, cases = ENUMS[self.value.type.unqualified().name]
                number = int(self.value)
                return cases.get(number, '%s(%d)' % (name, number))


        def _printers():
            table = {}
            for name in STRINGS:
                table[name] = StringPrinter
            for name in SLICES:
                table[name] = SlicePrinter
            for name in OPTIONALS:
                table[name] = OptionalPrinter
            for name in RESULTS:
                table[name] = ResultPrinter
            for name in UNIONS:
                table[name] = UnionPrinter
            for name in ENUMS:
                table[name] = EnumPrinter
            return table


        _PRINTERS = _printers()


        def cdelta_lookup(value):
            printer = _PRINTERS.get(value.type.unqualified().name)
            return printer(value) if printer else None


        gdb.pretty_printers.append(cdelta_lookup)
        """;

    private const string Lldb = """
        import json
        import sys
        import lldb

        MAX_ELEMENTS = 1000
        MAX_TEXT = 4096
        @@DATA@@

        def _text(valobj):
            valobj = valobj.GetNonSyntheticValue()
            address = valobj.GetChildMemberWithName('ptr').GetValueAsUnsigned(0)
            length = valobj.GetChildMemberWithName('len').GetValueAsSigned(0)
            if length <= 0 or address == 0:
                return ''
            shown = min(length, MAX_TEXT)
            error = lldb.SBError()
            raw = valobj.GetProcess().ReadMemory(address, shown, error)
            if not error.Success():
                return '<unreadable>'
            text = raw.decode('utf-8', errors='replace')
            return text + '...' if length > shown else text


        def _show(valobj):
            summary = valobj.GetSummary()
            if summary is not None:
                return summary
            value = valobj.GetValue()
            if value is not None:
                return value
            fields = ['%s = %s' % (child.GetName(), _show(child)) for child in valobj]
            return '{' + ', '.join(fields) + '}'


        def string_summary(valobj, internal_dict):
            return json.dumps(_text(valobj), ensure_ascii=False)


        def slice_summary(valobj, internal_dict):
            return 'len = %d' % valobj.GetNonSyntheticValue().GetChildMemberWithName('len').GetValueAsSigned(0)


        class SliceChildren:
            def __init__(self, valobj, internal_dict):
                self.valobj = valobj

            def update(self):
                raw = self.valobj.GetNonSyntheticValue()
                self.address = raw.GetChildMemberWithName('ptr').GetValueAsUnsigned(0)
                self.length = min(raw.GetChildMemberWithName('len').GetValueAsSigned(0), MAX_ELEMENTS)
                self.element = raw.GetChildMemberWithName('ptr').GetType().GetPointeeType()
                self.size = self.element.GetByteSize()
                return False

            def num_children(self):
                return max(self.length, 0)

            def has_children(self):
                return self.length > 0

            def get_child_index(self, name):
                return int(name.strip('[]'))

            def get_child_at_index(self, index):
                if index < 0 or index >= self.length:
                    return None
                return self.valobj.CreateValueFromAddress('[%d]' % index, self.address + index * self.size, self.element)


        def optional_summary(valobj, internal_dict):
            raw = valobj.GetNonSyntheticValue()
            if raw.GetChildMemberWithName('has').GetValueAsUnsigned(0) == 0:
                return 'None'
            return _show(raw.GetChildMemberWithName('value'))


        def result_summary(valobj, internal_dict):
            raw = valobj.GetNonSyntheticValue()
            code = raw.GetChildMemberWithName('err').GetValueAsUnsigned(0)
            if code == 0:
                return 'Ok(%s)' % _show(raw.GetChildMemberWithName('value'))
            return 'Err(%s)' % ERRORS.get(code, code)


        def union_summary(valobj, internal_dict):
            raw = valobj.GetNonSyntheticValue()
            tag = raw.GetChildMemberWithName('tag').GetValueAsUnsigned(0)
            members = UNIONS[raw.GetType().GetName()]
            if not 0 < tag <= len(members):
                return 'tag %d' % tag
            payload = raw.GetChildMemberWithName('payload').GetChildMemberWithName('m%d' % (tag - 1))
            return '%s(%s)' % (members[tag - 1], _show(payload))


        def enum_summary(valobj, internal_dict):
            raw = valobj.GetNonSyntheticValue()
            name, cases = ENUMS[raw.GetType().GetName()]
            number = raw.GetValueAsSigned(0)
            if number in cases:
                return cases[number]
            number = raw.GetValueAsUnsigned(0)
            return cases.get(number, '%s(%d)' % (name, number))


        def _summary(debugger, function, name, options=''):
            debugger.HandleCommand('type summary add -w cdelta %s -F %s.%s %s' % (options, __name__, function, name))


        def __lldb_init_module(debugger, internal_dict):
            internal_dict[__name__] = sys.modules[__name__]
            for name in STRINGS:
                _summary(debugger, 'string_summary', name)
            for name in SLICES:
                _summary(debugger, 'slice_summary', name, '-e')
                debugger.HandleCommand('type synthetic add -w cdelta -l %s.SliceChildren %s' % (__name__, name))
            for name in OPTIONALS:
                _summary(debugger, 'optional_summary', name)
            for name in RESULTS:
                _summary(debugger, 'result_summary', name)
            for name in UNIONS:
                _summary(debugger, 'union_summary', name)
            for name in ENUMS:
                _summary(debugger, 'enum_summary', name)
            debugger.HandleCommand('type category enable cdelta')
        """;
}
