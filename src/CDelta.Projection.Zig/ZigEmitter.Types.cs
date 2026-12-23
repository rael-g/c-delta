using System.Globalization;
using CDelta.Ir;
using CDelta.Projection;

namespace CDelta.Projection.Zig;

internal sealed partial class ZigEmitter
{
    private void EmitEnum(string key)
    {
        EnumDecl declaration = _module.Enums[_module.EnumsByKey[key].Index];
        var members = new List<(string CName, string Name, Int128 Value)>();
        for (int i = 0; i < declaration.Members.Count; i++)
        {
            EnumMember member = _module.EnumMembers[declaration.Members.Start + i];
            string cName = _module.Text(member.Name);
            members.Add((cName, ZigNames.Bare(_analysis.MemberName(key, cName)), member.Value));
        }

        List<string> lines = DocLines(key);
        string name = ZigNames.Of(_analysis.TypeName(key));
        if (_flagsEnums.Contains(key))
        {
            EmitFlags(lines, key, name, members);
        }
        else
        {
            EmitEnumType(lines, name, Raw(declaration.Underlying), members);
        }

        _types.Add((name, Block(lines, 0)));
    }

    private void EmitEnumType(List<string> lines, string name, string tag, List<(string CName, string Name, Int128 Value)> members)
    {
        lines.Add("pub const " + name + " = enum(" + tag + ") {");
        var names = new HashSet<string>(StringComparer.Ordinal);
        var values = new Dictionary<Int128, string>();
        var aliases = new List<string>();
        foreach ((string cName, string member, Int128 value) in members)
        {
            if (!names.Add(member))
            {
                Refuse(cName, DuplicateReason);
            }
            else if (values.TryGetValue(value, out string? first))
            {
                aliases.Add(Indent + "pub const " + ZigNames.Of(member) + ": " + name + " = ." + first + ";");
            }
            else
            {
                values[value] = ZigNames.Of(member);
                lines.Add(Indent + ZigNames.Of(member) + " = " + Number(value) + ",");
            }
        }

        lines.Add(Indent + "_,");
        if (aliases.Count > 0)
        {
            lines.Add(string.Empty);
            lines.AddRange(aliases);
        }

        lines.Add("};");
    }

    private void EmitFlags(List<string> lines, string key, string name, List<(string CName, string Name, Int128 Value)> members)
    {
        int bits = FlagBits(key);
        Int128 mask = (Int128.One << bits) - 1;
        var single = new SortedDictionary<int, string>();
        var constants = new List<string>();
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach ((string cName, string member, Int128 value) in members)
        {
            Int128 pattern = value & mask;
            if (!names.Add(member))
            {
                Refuse(cName, DuplicateReason);
                continue;
            }

            bool oneBit = pattern != 0 && (pattern & (pattern - 1)) == 0;
            int bit = oneBit ? (int)ulong.TrailingZeroCount((ulong)pattern) : -1;
            if (oneBit && !single.ContainsKey(bit))
            {
                single[bit] = ZigNames.Of(member);
            }
            else
            {
                string initial = pattern == 0 ? ".{}" : "@bitCast(@as(u" + bits.ToString(CultureInfo.InvariantCulture) + ", " + Number(pattern) + "))";
                constants.Add(Indent + "pub const " + ZigNames.Of(member) + ": " + name + " = " + initial + ";");
            }
        }

        lines.Add("pub const " + name + " = packed struct(u" + bits.ToString(CultureInfo.InvariantCulture) + ") {");
        int next = 0;
        foreach ((int bit, string member) in single)
        {
            if (bit > next)
            {
                lines.Add(Indent + "_" + next.ToString(CultureInfo.InvariantCulture) + ": u" + (bit - next).ToString(CultureInfo.InvariantCulture) + " = 0,");
            }

            lines.Add(Indent + member + ": bool = false,");
            next = bit + 1;
        }

        if (next < bits)
        {
            lines.Add(Indent + "_: u" + (bits - next).ToString(CultureInfo.InvariantCulture) + " = 0,");
        }

        if (constants.Count > 0)
        {
            lines.Add(string.Empty);
            lines.AddRange(constants);
        }

        lines.Add("};");
    }

    private void EmitStatus(StatusType status)
    {
        TypeKind kind = StatusKind(status);
        if (!status.FromEnum)
        {
            var enumeration = new List<string>();
            EmitEnumType(enumeration, ZigNames.Of(status.Name), ZigPrimitives.Name(kind), [.. status.Members.Select(member => (member.CName, ZigNames.Bare(member.Name), member.Value))]);
            _types.Add((status.Name, Block(enumeration, 0)));
        }

        var named = new List<(string Name, Int128 Value)>();
        var values = new HashSet<Int128>();
        var names = new HashSet<string>(StringComparer.Ordinal) { UnknownName };
        foreach (StatusMember member in status.Members)
        {
            if (member.Success || !values.Add(member.Value))
            {
                continue;
            }

            string name = ErrorName(status, member.CName);
            if (names.Add(name))
            {
                named.Add((name, member.Value));
            }
        }

        string errorSet = ZigNames.Of(status.ErrorName);
        string list = string.Concat(named.Select(member => Indent + ZigNames.Of(member.Name) + ",\n"));
        _types.Add((status.ErrorName, "pub const " + errorSet + " = error{\n" + list + Indent + UnknownName + ",\n};\n"));
        var errorOf = new List<string> { "return switch (cd_code) {" };
        errorOf.AddRange(named.Select(member => Indent + Number(member.Value) + " => error." + ZigNames.Of(member.Name) + ","));
        errorOf.Add(Indent + "else => error." + UnknownName + ",");
        errorOf.Add("};");
        Helper(ErrorOfPrefix + status.ErrorName, Function("fn " + ErrorOfPrefix + status.ErrorName + "(cd_code: i64) " + errorSet, errorOf));
    }

    private string CodeOf(StatusType status, string rawReturn)
    {
        string helper = CodeOfPrefix + status.ErrorName;
        var lines = new List<string> { "return switch (cd_error) {" };
        var values = new HashSet<Int128>();
        var names = new HashSet<string>(StringComparer.Ordinal) { UnknownName };
        foreach (StatusMember member in status.Members)
        {
            string name = ErrorName(status, member.CName);
            if (!member.Success && values.Add(member.Value) && names.Add(name))
            {
                lines.Add(Indent + "error." + ZigNames.Of(name) + " => " + Number(member.Value) + ",");
            }
        }

        lines.Add(Indent + "error." + UnknownName + " => " + Number(UnknownValue(status, KindOfStatusReturn(status))) + ",");
        lines.Add("};");
        Helper(helper, Function("fn " + helper + "(cd_error: " + ZigNames.Of(status.ErrorName) + ") " + rawReturn, lines));
        return helper;
    }

    private TypeKind KindOfStatusReturn(StatusType status) => StatusKind(status);

    private static Int128 UnknownValue(StatusType status, TypeKind kind)
    {
        var used = new HashSet<Int128>(status.Members.Select(member => member.Value));
        Int128 candidate = used.Count == 0 ? 0 : used.Max() + 1;
        int bits = ZigPrimitives.Bits(kind);
        Int128 maximum = bits <= 0 ? long.MaxValue : (Int128.One << (ZigPrimitives.IsSigned(kind) ? bits - 1 : bits)) - 1;
        if (candidate <= maximum)
        {
            return candidate;
        }

        candidate = 0;
        while (used.Contains(candidate))
        {
            candidate++;
        }

        return candidate;
    }

    private TypeKind StatusKind(StatusType status)
    {
        if (status.FromEnum)
        {
            return Node(status.Underlying).Kind;
        }

        return status.UnderlyingCType switch
        {
            "unsigned int" => TypeKind.CUInt,
            "long" => TypeKind.CLong,
            "unsigned long" => TypeKind.CULong,
            "long long" => TypeKind.CLongLong,
            "unsigned long long" => TypeKind.CULongLong,
            _ => TypeKind.CInt,
        };
    }

    private string ErrorName(StatusType status, string cName) =>
        _analysis.Options.Names.TryGetValue(cName, out string? name)
            ? name
            : ZigNames.Bare(NameRules.Name(cName, _analysis.Options.Prefixes, CaseStyle.Pascal, status.FromEnum ? status.Key : null));
}
