namespace CDelta.Frontend.C;

internal sealed record ParsedAnnotation(string Name, List<(string? Name, string Value)> Arguments);

internal static class AnnotationText
{
    public static ParsedAnnotation? Parse(string text, bool prefixed, out string error)
    {
        error = string.Empty;
        text = text.Trim();
        int open = text.IndexOf('(', StringComparison.Ordinal);
        string name = open < 0 ? text : text[..open].Trim();
        if (!IsName(name, true))
        {
            error = "the annotation '" + text + "' does not start with a name";
            return null;
        }

        if (name.StartsWith(AnnotationVocabulary.Namespace, StringComparison.Ordinal) != prefixed)
        {
            error = "the annotation " + name + (prefixed ? " is written with ann. in a manifest" : " is written without ann. in a doc tag");
            return null;
        }

        var arguments = new List<(string? Name, string Value)>();
        if (open >= 0)
        {
            if (!text.EndsWith(')') || text.IndexOf('(', open + 1) >= 0 || text.IndexOf(')', StringComparison.Ordinal) != text.Length - 1)
            {
                error = "the arguments of '" + name + "' are not one parenthesized list";
                return null;
            }

            string inner = text[(open + 1)..^1].Trim();
            if (inner.Length > 0)
            {
                foreach (string part in inner.Split(','))
                {
                    if (!TryArgument(part.Trim(), out (string? Name, string Value) argument))
                    {
                        error = "the argument '" + part.Trim() + "' of '" + name + "' does not parse";
                        return null;
                    }

                    arguments.Add(argument);
                }
            }
        }

        return new ParsedAnnotation(name.StartsWith(AnnotationVocabulary.Namespace, StringComparison.Ordinal) ? name : AnnotationVocabulary.Namespace + name, arguments);
    }

    public static List<string>? SplitAnnotations(string text)
    {
        var parts = new List<string>();
        int depth = 0;
        int start = 0;
        for (int i = 0; i <= text.Length; i++)
        {
            char c = i < text.Length ? text[i] : ' ';
            if (c == '(')
            {
                depth++;
            }
            else if (c == ')')
            {
                depth--;
                if (depth < 0)
                {
                    return null;
                }
            }
            else if (char.IsWhiteSpace(c) && depth == 0)
            {
                if (i > start)
                {
                    parts.Add(text[start..i]);
                }

                start = i + 1;
            }
        }

        return depth == 0 ? parts : null;
    }

    private static bool TryArgument(string text, out (string? Name, string Value) argument)
    {
        argument = default;
        int colon = text.IndexOf(':', StringComparison.Ordinal);
        string? name = null;
        string value = text;
        if (colon > 0 && text[..colon].Trim() is { } before && IsName(before, false))
        {
            name = before;
            value = text[(colon + 1)..].Trim();
        }

        if (value.Length == 0)
        {
            return false;
        }

        bool quoted = value.Length >= 2 && value[0] == '"' && value[^1] == '"';
        foreach (char c in quoted ? value[1..^1] : value)
        {
            if (!char.IsAsciiLetterOrDigit(c) && c is not ('_' or '.' or '-' or '+'))
            {
                return false;
            }
        }

        argument = (name, value);
        return true;
    }

    private static bool IsName(string text, bool dotted)
    {
        if (text.Length == 0 || char.IsAsciiDigit(text[0]))
        {
            return false;
        }

        foreach (char c in text)
        {
            if (!char.IsAsciiLetterOrDigit(c) && c != '_' && !(dotted && c == '.'))
            {
                return false;
            }
        }

        return true;
    }
}
