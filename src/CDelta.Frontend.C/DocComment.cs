using System.Text;
using ClangSharp.Interop;

namespace CDelta.Frontend.C;

internal static class DocComment
{
    public static string? Of(CXCursor cursor)
    {
        string raw = cursor.RawCommentText.ToString();
        return raw.Length == 0 ? null : Strip(raw);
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
