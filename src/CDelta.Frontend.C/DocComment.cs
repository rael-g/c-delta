using System.Text;
using ClangSharp.Interop;
using CDelta.Diagnostics;

namespace CDelta.Frontend.C;

internal static class DocComment
{
    public static string? Of(CXCursor cursor)
    {
        string raw = cursor.RawCommentText.ToString();
        return raw.Length == 0 ? null : Strip(raw);
    }

    private const string AnnTag = "@ann";
    private const string ParamTag = "@param[";

    public static string? Of(CXCursor cursor, SiteKind kind, string key, PendingAnnotations pending, DiagnosticBag diagnostics)
    {
        string? doc = Of(cursor);
        return doc is null ? null : ExtractTags(doc, kind, key, null, LocationOf(cursor), pending, diagnostics);
    }

    public static Location LocationOf(CXCursor cursor)
    {
        cursor.Location.GetFileLocation(out CXFile file, out uint line, out uint column, out _);
        return new Location(file.Name.ToString(), (int)line, (int)column);
    }

    public static string? ExtractTags(string doc, SiteKind kind, string key, string? member, Location where, PendingAnnotations pending, DiagnosticBag diagnostics, CXCursor typedef = default)
    {
        var kept = new List<string>();
        foreach (string line in doc.Split('\n'))
        {
            string text = line.Trim();
            if (text.StartsWith(AnnTag + " ", StringComparison.Ordinal))
            {
                AddAnnotationLine(text[(AnnTag.Length + 1)..].Trim(), kind, key, member, where, pending, diagnostics, typedef);
                continue;
            }

            kept.Add(line);
            if (ParamDirection(text) is { } direction && ParameterMember(kind, member, direction.Name, typedef) is { } target)
            {
                pending.Add(new PendingAnnotation(kind, key, target, new ParsedAnnotation(direction.Annotation, []), where, false, false));
            }
        }

        string joined = string.Join("\n", kept).Trim();
        return joined.Length == 0 ? null : joined;
    }

    private static void AddAnnotationLine(string text, SiteKind kind, string key, string? member, Location where, PendingAnnotations pending, DiagnosticBag diagnostics, CXCursor typedef)
    {
        int open = text.IndexOf('(', StringComparison.Ordinal);
        int colon = text.IndexOf(':', StringComparison.Ordinal);
        if (colon >= 0 && (open < 0 || colon < open) && text[..colon].Trim() is { Length: > 0 } parameter && !parameter.Contains(' ', StringComparison.Ordinal))
        {
            string? target = ParameterMember(kind, member, parameter, typedef);
            if (target is null)
            {
                string note = kind == SiteKind.Typedef && CHeaderReader.HasParameters(typedef)
                    ? "the function pointer typedef " + key + " has no parameter " + parameter
                    : "only the comment of a function names a parameter in an @ann line";
                diagnostics.Add(DiagnosticCode.CD6017, where, new Note(null, note));
                return;
            }

            member = target;
            text = text[(colon + 1)..];
        }

        ParsedAnnotation? parsed = AnnotationText.Parse(text, false, out string error);
        if (parsed is null)
        {
            diagnostics.Add(DiagnosticCode.CD6017, where, new Note(null, error));
            return;
        }

        pending.Add(new PendingAnnotation(kind, key, member, parsed, where, false, true));
    }

    private static string? ParameterMember(SiteKind kind, string? member, string parameter, CXCursor typedef) =>
        kind switch
        {
            SiteKind.Function => parameter,
            SiteKind.Struct when member is not null => member + Annotator.CallbackSeparator + parameter,
            SiteKind.Typedef => CHeaderReader.ParameterPath(typedef, parameter),
            _ => null,
        };

    private static (string Name, string Annotation)? ParamDirection(string text)
    {
        if (!text.StartsWith(ParamTag, StringComparison.Ordinal))
        {
            return null;
        }

        int close = text.IndexOf(']', StringComparison.Ordinal);
        if (close < 0)
        {
            return null;
        }

        string direction = text[ParamTag.Length..close].Replace(" ", string.Empty, StringComparison.Ordinal);
        string rest = text[(close + 1)..].Trim();
        int end = rest.IndexOfAny([' ', '\t']);
        string name = end < 0 ? rest : rest[..end];
        if (name.Length == 0)
        {
            return null;
        }

        return direction switch
        {
            "out" => (name, AnnotationVocabulary.Namespace + "out"),
            "in,out" => (name, AnnotationVocabulary.Namespace + "inout"),
            _ => null,
        };
    }

    public static string? Strip(string raw)
    {
        var lines = new List<string>();
        foreach (string line in raw.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n'))
        {
            string text = line.Trim();
            if (text.StartsWith("/**", StringComparison.Ordinal) || text.StartsWith("/*!", StringComparison.Ordinal))
            {
                text = text[3..];
            }
            else if (text.StartsWith("///", StringComparison.Ordinal) || text.StartsWith("//!", StringComparison.Ordinal))
            {
                text = text[3..];
            }
            else if (text.StartsWith("/*", StringComparison.Ordinal))
            {
                text = text[2..];
            }
            else if (text.StartsWith("//", StringComparison.Ordinal))
            {
                text = text[2..];
            }
            else if (text.StartsWith('*') && !text.StartsWith("*/", StringComparison.Ordinal))
            {
                text = text[1..];
            }

            if (text.EndsWith("*/", StringComparison.Ordinal))
            {
                text = text[..^2];
            }

            lines.Add(text.Trim());
        }

        while (lines.Count > 0 && lines[0].Length == 0)
        {
            lines.RemoveAt(0);
        }

        while (lines.Count > 0 && lines[^1].Length == 0)
        {
            lines.RemoveAt(lines.Count - 1);
        }

        return lines.Count == 0 ? null : string.Join("\n", lines);
    }
}
