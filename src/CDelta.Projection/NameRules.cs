using System.Text;

namespace CDelta.Projection;

public static class NameRules
{
    private static readonly HashSet<string> _keywords =
    [
        "abstract", "as", "base", "bool", "break", "byte", "case", "catch", "char", "checked", "class", "const", "continue",
        "decimal", "default", "delegate", "do", "double", "else", "enum", "event", "explicit", "extern", "false", "finally",
        "fixed", "float", "for", "foreach", "goto", "if", "implicit", "in", "int", "interface", "internal", "is", "lock",
        "long", "namespace", "new", "null", "object", "operator", "out", "override", "params", "private", "protected",
        "public", "readonly", "ref", "return", "sbyte", "sealed", "short", "sizeof", "stackalloc", "static", "string",
        "struct", "switch", "this", "throw", "true", "try", "typeof", "uint", "ulong", "unchecked", "unsafe", "ushort",
        "using", "virtual", "void", "volatile", "while",
    ];

    public static List<string> Words(string text)
    {
        var words = new List<string>();
        var current = new StringBuilder();
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c == '_')
            {
                Flush(words, current);
                continue;
            }

            if (current.Length > 0 && char.IsUpper(c))
            {
                char previous = text[i - 1];
                bool lowerBefore = char.IsLower(previous) || (char.IsDigit(previous) && HasLower(current));
                bool acronymEnds = char.IsUpper(previous) && i + 1 < text.Length && char.IsLower(text[i + 1]);
                if (lowerBefore || acronymEnds)
                {
                    Flush(words, current);
                }
            }

            current.Append(c);
        }

        Flush(words, current);
        return words;
    }

    public static string Join(List<string> words, CaseStyle style, string original)
    {
        if (style == CaseStyle.Keep)
        {
            return original;
        }

        if (style == CaseStyle.Snake)
        {
            return string.Join('_', words).ToLowerInvariant();
        }

        var text = new StringBuilder();
        for (int i = 0; i < words.Count; i++)
        {
            string word = words[i];
            if (i == 0 && style == CaseStyle.Camel)
            {
                text.Append(word.ToLowerInvariant());
            }
            else
            {
                text.Append(char.ToUpperInvariant(word[0])).Append(word[1..].ToLowerInvariant());
            }
        }

        return text.ToString();
    }

    public static string Restyle(string name, CaseStyle style)
    {
        List<string> words = Words(name);
        return words.Count == 0 ? name : Join(words, style, name);
    }

    public static string Escape(string name) => _keywords.Contains(name) ? "@" + name : name;

    public static string Name(string cName, IReadOnlyList<string> prefixes, CaseStyle style, string? enumName = null)
    {
        (string removed, string rest) = StripPrefix(cName, prefixes);
        List<string> removedWords = Words(removed);
        List<string> words = Words(rest);
        if (enumName is not null)
        {
            (_, string enumRest) = StripPrefix(enumName, prefixes);
            List<string> enumWords = Words(enumRest);
            int matched = 0;
            while (matched < enumWords.Count && matched < words.Count - 1
                && string.Equals(enumWords[matched], words[matched], StringComparison.OrdinalIgnoreCase))
            {
                matched++;
            }

            for (int i = 0; i < matched; i++)
            {
                removedWords.Add(words[i]);
            }

            words.RemoveRange(0, matched);
        }

        if (words.Count > 0 && char.IsDigit(words[0][0]) && removedWords.Count > 0)
        {
            words.Insert(0, removedWords[^1]);
        }

        if (words.Count == 0)
        {
            return Escape(rest);
        }

        return Escape(Join(words, style, rest));
    }

    private static (string Removed, string Remainder) StripPrefix(string cName, IReadOnlyList<string> prefixes)
    {
        foreach (string prefix in prefixes)
        {
            if (cName.StartsWith(prefix, StringComparison.Ordinal) && cName.Length > prefix.Length)
            {
                return (prefix, cName[prefix.Length..]);
            }
        }

        return (string.Empty, cName);
    }

    private static bool HasLower(StringBuilder word)
    {
        for (int i = 0; i < word.Length; i++)
        {
            if (char.IsLower(word[i]))
            {
                return true;
            }
        }

        return false;
    }

    private static void Flush(List<string> words, StringBuilder current)
    {
        if (current.Length > 0)
        {
            words.Add(current.ToString());
            current.Clear();
        }
    }
}
