using System.Text;
using System.Text.RegularExpressions;
using CDelta.Ir;
using IrTypeKind = CDelta.Ir.TypeKind;

namespace CDelta.Frontend.C.Tests.Layout;

internal sealed partial class LayoutProbeBuilder
{
    private const int StatementsPerFunction = 200;
    private const int BitsPerByte = 8;
    private const int WindowsLongSize = 4;
    private const int UnixLongSize = 8;
    private const int PointerSize = 8;
    private const string BuiltinVaList = "struct __va_list_tag";

    private readonly Module _module;
    private readonly Target _target;
    private readonly List<LayoutCheck> _checks = [];
    private readonly List<string> _skipped = [];
    private readonly List<string> _statements = [];
    private readonly StringBuilder _aliases = new();
    private readonly Dictionary<int, Access> _access = [];
    private readonly HashSet<string> _labels = [];
    private readonly Dictionary<LayoutGroup, int> _subjects = [];

    private LayoutProbeBuilder(Module module, string triple)
    {
        bool windows = triple.Contains("windows", StringComparison.Ordinal);
        _module = module;
        _target = new Target(triple, PointerSize, windows ? WindowsLongSize : UnixLongSize, IrTypeKind.I32, true, true, false, windows ? BitFieldRules.Microsoft : BitFieldRules.SysV);
    }

    private sealed record Access(string Root, int Base, bool Direct);

    public static LayoutProbe Build(CImportResult import, IReadOnlyList<string> headers, IReadOnlyList<string> defines, string triple)
    {
        var builder = new LayoutProbeBuilder(import.Module, triple);
        builder.ResolveRecords();
        builder.CheckRecords();
        builder.CheckEnums();
        builder.CheckConstants(import.Macros);
        return new LayoutProbe(builder.Source(headers, defines), builder._checks, builder._skipped, builder._subjects);
    }

    private string Source(IReadOnlyList<string> headers, IReadOnlyList<string> defines)
    {
        var text = new StringBuilder();
        foreach (string define in defines)
        {
            int equals = define.IndexOf('=');
            text.Append("#define ").Append(equals < 0 ? define + " 1" : define[..equals] + " " + define[(equals + 1)..]).Append('\n');
        }

        foreach (string header in headers)
        {
            text.Append("#include \"").Append(header).Append("\"\n");
        }

        text.Append("#include <stddef.h>\n#include <stdio.h>\n#include <string.h>\n");
        text.Append("#define CDL_INT(l, e) do { if ((e) < 0) printf(\"%s %lld\\n\", l, (long long)(e)); else printf(\"%s %llu\\n\", l, (unsigned long long)(e)); } while (0)\n");
        text.Append("#define CDL_SIZE(l, e) printf(\"%s %llu\\n\", l, (unsigned long long)(e))\n");
        text.Append("static void cdl_bits(const char *label, const void *memory, size_t size)\n{\n");
        text.Append("    const unsigned char *bytes = memory;\n    long first = -1;\n    long count = 0;\n");
        text.Append("    for (size_t i = 0; i < size * 8; i++) {\n        if ((bytes[i / 8] >> (i % 8)) & 1) {\n            if (first < 0) { first = (long)i; }\n            count++;\n        }\n    }\n");
        text.Append("    printf(\"%s %ld %ld\\n\", label, first, count);\n}\n");
        text.Append(_aliases);
        int functions = (_statements.Count + StatementsPerFunction - 1) / StatementsPerFunction;
        for (int f = 0; f < functions; f++)
        {
            text.Append("static void cdl_run").Append(f).Append("(void)\n{\n");
            foreach (string statement in _statements.Skip(f * StatementsPerFunction).Take(StatementsPerFunction))
            {
                text.Append("    ").Append(statement).Append('\n');
            }

            text.Append("}\n");
        }

        text.Append("int main(void)\n{\n");
        for (int f = 0; f < functions; f++)
        {
            text.Append("    cdl_run").Append(f).Append("();\n");
        }

        text.Append("    return 0;\n}\n");
        return text.ToString();
    }

    private void Count(LayoutGroup group) => _subjects[group] = _subjects.GetValueOrDefault(group) + 1;

    private void Add(LayoutGroup group, string label, string expected, string statement)
    {
        if (_labels.Add(label))
        {
            _checks.Add(new LayoutCheck(label, expected, group));
            _statements.Add(statement);
        }
    }

    private string Text(StringId id) => _module.Text(id);

    private string Alias(string expression)
    {
        string alias = "cdl_t" + _aliasCounter++;
        _aliases.Append("typedef ").Append(expression).Append(' ').Append(alias).Append(";\n");
        return alias;
    }

    private int _aliasCounter;

    private IEnumerable<FieldDecl> FieldsOf(StructDecl decl) =>
        Enumerable.Range(decl.Fields.Start, decl.Fields.Count).Select(i => _module.Fields[i]);

    private static string DereferenceAll(IReadOnlyList<IrTypeKind> wrappers) =>
        string.Concat(wrappers.Select(kind => kind == IrTypeKind.Array ? "[0]" : string.Empty));

    private bool IsUnnamed(StructDecl decl, FieldDecl field) =>
        UnnamedPattern().IsMatch(Text(field.Name)) && Text(field.Name).StartsWith(Text(decl.Key) + "_", StringComparison.Ordinal);

    [GeneratedRegex("^.*_[0-9]+$")]
    private static partial Regex UnnamedPattern();

    private bool IsCompilerBuiltin(StructDecl decl) => Text(decl.Origin.CName) == BuiltinVaList;

    private bool Spelled(StructDecl decl) => Text(decl.Origin.CName).Length > 0;

    private void ResolveRecords()
    {
        var queue = new Queue<int>();
        for (int i = 0; i < _module.Structs.Count; i++)
        {
            StructDecl decl = _module.Structs[i];
            if (decl.Origin.Kind == OriginKind.CHeader && Spelled(decl) && !IsCompilerBuiltin(decl))
            {
                _access[i] = new Access(Alias(Text(decl.Origin.CName)), 0, true);
                queue.Enqueue(i);
            }
        }

        while (queue.Count > 0)
        {
            int parentIndex = queue.Dequeue();
            StructDecl parent = _module.Structs[parentIndex];
            Access parentAccess = _access[parentIndex];
            foreach (FieldDecl field in FieldsOf(parent))
            {
                (int inner, List<IrTypeKind> wrappers) = Unwrap(field.Type);
                if (inner < 0 || _access.ContainsKey(inner) || _module.Structs[inner].Origin.Kind != OriginKind.CHeader)
                {
                    continue;
                }

                bool unnamed = IsUnnamed(parent, field);
                if (!unnamed)
                {
                    string expression = "((" + parentAccess.Root + " *)0)->" + Text(field.Name);
                    string access = wrappers.Aggregate(expression, (current, kind) => kind == IrTypeKind.Ptr ? "*" + current : current + "[0]");
                    _access[inner] = new Access(Alias("__typeof__(" + access + ")"), 0, true);
                }
                else if (wrappers.Count == 0)
                {
                    _access[inner] = new Access(parentAccess.Root, parentAccess.Base + (parent.Layout == StructLayoutKind.Explicit ? 0 : field.Offset), false);
                }
                else
                {
                    continue;
                }

                queue.Enqueue(inner);
            }
        }
    }

    private (int Struct, List<IrTypeKind> Wrappers) Unwrap(TypeId type)
    {
        var wrappers = new List<IrTypeKind>();
        TypeNode node = _module.Types[type.Index];
        while (node.Kind is IrTypeKind.Array or IrTypeKind.Ptr)
        {
            wrappers.Add(node.Kind);
            node = _module.Types[node.A];
        }

        return node.Kind == IrTypeKind.Struct ? (node.A, wrappers) : (-1, wrappers);
    }

    private int? SizeOf(TypeId type)
    {
        TypeNode node = _module.Types[type.Index];
        switch (node.Kind)
        {
            case IrTypeKind.Struct:
                return _module.Structs[node.A].Size >= 0 ? _module.Structs[node.A].Size : null;
            case IrTypeKind.Enum:
                return SizeOf(_module.Enums[node.A].Underlying);
            case IrTypeKind.Array:
                return SizeOf(new TypeId(node.A)) * node.B;
            case IrTypeKind.Ptr or IrTypeKind.Fn:
                return _target.PointerSize;
            case IrTypeKind.Opaque:
                return null;
            default:
                try
                {
                    return PrimitiveLayout.Size(node.Kind, _target);
                }
                catch (ArgumentOutOfRangeException)
                {
                    return null;
                }
        }
    }

    private void CheckRecords()
    {
        for (int i = 0; i < _module.Structs.Count; i++)
        {
            StructDecl decl = _module.Structs[i];
            if (decl.Origin.Kind != OriginKind.CHeader)
            {
                continue;
            }

            string key = Text(decl.Key);
            Count(LayoutGroup.Record);
            if (!_access.TryGetValue(i, out Access? access))
            {
                _skipped.Add("record " + key + (IsCompilerBuiltin(decl) ? ": compiler builtin, incomplete in C source" : ": no C spelling reachable"));
                continue;
            }

            if (access.Direct)
            {
                Add(LayoutGroup.Record, "record|" + key + "|size", decl.Size.ToString(), "CDL_SIZE(\"record|" + key + "|size\", sizeof(" + access.Root + "));");
                Add(LayoutGroup.Record, "record|" + key + "|align", decl.Alignment.ToString(), "CDL_SIZE(\"record|" + key + "|align\", _Alignof(" + access.Root + "));");
            }
            else
            {
                _skipped.Add("record " + key + ": anonymous member, size and alignment are not expressible");
            }

            CheckFields(key, decl, access);
        }
    }

    private void CheckFields(string key, StructDecl decl, Access access)
    {
        foreach (FieldDecl field in FieldsOf(decl))
        {
            string name = Text(field.Name);
            if (IsUnnamed(decl, field))
            {
                _skipped.Add("field " + key + "." + name + ": unnamed in C, covered through its members");
                continue;
            }

            string label = "field|" + key + "|" + name;
            if (field.BitWidth > 0)
            {
                Count(LayoutGroup.BitField);
                int bitBase = access.Base * BitsPerByte;
                string statement = "{ " + access.Root + " v; memset(&v, 0, sizeof v); v." + name + " = -1; cdl_bits(\"" + label + "|bits\", &v, sizeof v); }";
                Add(LayoutGroup.BitField, label + "|bits", (bitBase + field.BitOffset) + " " + field.BitWidth, statement);
                continue;
            }

            Count(LayoutGroup.FieldOffset);
            Add(LayoutGroup.FieldOffset, label + "|offset", (access.Base + field.Offset).ToString(), "CDL_SIZE(\"" + label + "|offset\", offsetof(" + access.Root + ", " + name + "));");
            if (SizeOf(field.Type) is { } size)
            {
                Count(LayoutGroup.FieldSize);
                Add(LayoutGroup.FieldSize, label + "|size", size.ToString(), "CDL_SIZE(\"" + label + "|size\", sizeof(((" + access.Root + " *)0)->" + name + "));");
            }
        }
    }

    private static bool IsSigned(IrTypeKind kind) =>
        kind is IrTypeKind.CChar or IrTypeKind.CSChar or IrTypeKind.CShort or IrTypeKind.CInt or IrTypeKind.CLong or IrTypeKind.CLongLong;

    private void CheckEnums()
    {
        foreach (EnumDecl decl in _module.Enums)
        {
            if (decl.Origin.Kind != OriginKind.CHeader)
            {
                continue;
            }

            string key = Text(decl.Key);
            string spelling = Text(decl.Origin.CName);
            Count(LayoutGroup.Enum);
            if (spelling.Length > 0)
            {
                IrTypeKind underlying = _module.Types[decl.Underlying.Index].Kind;
                string label = "enum|" + key;
                Add(LayoutGroup.Enum, label + "|size", PrimitiveLayout.Size(underlying, _target).ToString(), "CDL_SIZE(\"" + label + "|size\", sizeof(" + spelling + "));");
                Add(LayoutGroup.Enum, label + "|signed", IsSigned(underlying) ? "1" : "0", "CDL_SIZE(\"" + label + "|signed\", (" + spelling + ")-1 < 0);");
            }
            else
            {
                _skipped.Add("enum " + key + ": no C spelling, members only");
            }

            for (int i = decl.Members.Start; i < decl.Members.Start + decl.Members.Count; i++)
            {
                EnumMember member = _module.EnumMembers[i];
                string name = Text(member.Name);
                Add(LayoutGroup.Enum, "enummember|" + name, member.Value.ToString(), "CDL_INT(\"enummember|" + name + "\", " + name + ");");
            }
        }
    }

    private static readonly Dictionary<string, (int Size, bool Signed)> _scalarTypes = new()
    {
        ["char"] = (1, true),
        ["signed char"] = (1, true),
        ["unsigned char"] = (1, false),
        ["short"] = (2, true),
        ["unsigned short"] = (2, false),
        ["int"] = (4, true),
        ["unsigned int"] = (4, false),
        ["long long"] = (8, true),
        ["unsigned long long"] = (8, false),
        ["_Bool"] = (1, false),
    };

    private void CheckConstants(IReadOnlyList<ImportedMacro> macros)
    {
        foreach (ImportedMacro macro in macros.Where(m => m.Kind == MacroKind.Integer))
        {
            Count(LayoutGroup.Constant);
            Add(LayoutGroup.Constant, "macro|" + macro.Name, macro.Integer.ToString(), "CDL_INT(\"macro|" + macro.Name + "\", " + macro.Name + ");");
            (int Size, bool Signed)? scalar = macro.CType switch
            {
                "long" => (_target.CLongSize, true),
                "unsigned long" => (_target.CLongSize, false),
                _ => _scalarTypes.TryGetValue(macro.CType, out (int Size, bool Signed) known) ? known : null,
            };
            if (scalar is { } type)
            {
                Add(LayoutGroup.Constant, "macro|" + macro.Name + "|size", type.Size.ToString(), "CDL_SIZE(\"macro|" + macro.Name + "|size\", sizeof(" + macro.Name + "));");
                Add(LayoutGroup.Constant, "macro|" + macro.Name + "|signed", type.Signed ? "1" : "0", "CDL_SIZE(\"macro|" + macro.Name + "|signed\", (__typeof__(" + macro.Name + "))-1 < 0);");
            }
        }
    }
}
