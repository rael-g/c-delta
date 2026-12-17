namespace CDelta.Editor;

/// <summary>The <c>.editorconfig</c> files that apply to a source file, nearest first.</summary>
internal static class EditorConfigs
{
    private const string FileName = ".editorconfig";
    private const string RootLine = "root";

    public static IReadOnlyList<(string Path, string Text)> Of(string file)
    {
        var found = new List<(string Path, string Text)>();
        for (string? directory = Path.GetDirectoryName(file); directory is not null; directory = Path.GetDirectoryName(directory))
        {
            string candidate = Path.Combine(directory, FileName);
            if (!File.Exists(candidate))
            {
                continue;
            }

            string text = File.ReadAllText(candidate);
            found.Add((candidate, text));
            if (IsRoot(text))
            {
                break;
            }
        }

        return found;
    }

    private static bool IsRoot(string text)
    {
        foreach (string raw in text.Split('\n'))
        {
            string line = raw.Trim();
            if (line.StartsWith('['))
            {
                return false;
            }

            int separator = line.IndexOf('=', StringComparison.Ordinal);
            if (separator > 0
                && line[..separator].Trim().Equals(RootLine, StringComparison.OrdinalIgnoreCase)
                && line[(separator + 1)..].Trim().Equals(bool.TrueString, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
