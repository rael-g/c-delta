using CDelta.Projection;

namespace CDelta.Projection.Zig;

public static class ZigNames
{
    private static readonly HashSet<string> _keywords =
    [
        "addrspace", "align", "allowzero", "and", "anyframe", "anytype", "asm", "async", "await", "break", "callconv", "catch",
        "comptime", "const", "continue", "defer", "else", "enum", "errdefer", "error", "export", "extern", "fn", "for", "if",
        "inline", "linksection", "noalias", "noinline", "nosuspend", "opaque", "or", "orelse", "packed", "pub", "resume", "return",
        "struct", "suspend", "switch", "test", "threadlocal", "try", "union", "unreachable", "usingnamespace", "var", "volatile",
        "while", "anyerror", "anyopaque", "bool", "c_char", "c_int", "c_long", "c_longdouble", "c_longlong", "c_short", "c_uint",
        "c_ulong", "c_ulonglong", "c_ushort", "comptime_float", "comptime_int", "f16", "f32", "f64", "f80", "f128", "isize",
        "noreturn", "type", "usize", "void", "true", "false", "null", "undefined", "_",
    ];

    public static string Bare(string name)
    {
        if (!name.StartsWith('@'))
        {
            return name;
        }

        return name.StartsWith("@\"", StringComparison.Ordinal) ? name[2..^1] : name[1..];
    }

    public static string Of(string name)
    {
        string bare = Bare(name);
        return IsPlain(bare) ? bare : "@\"" + bare + "\"";
    }

    public static string Snake(string text) => NameRules.Join(NameRules.Words(text), CaseStyle.Snake, text);

    private static bool IsPlain(string name)
    {
        if (name.Length == 0 || char.IsAsciiDigit(name[0]) || _keywords.Contains(name) || IsInteger(name))
        {
            return false;
        }

        foreach (char c in name)
        {
            if (!char.IsAsciiLetterOrDigit(c) && c != '_')
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsInteger(string name) =>
        name.Length > 1 && name[0] is 'i' or 'u' && name.AsSpan(1).IndexOfAnyExceptInRange('0', '9') < 0;
}
