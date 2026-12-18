using System.Collections.Immutable;
using System.Text;
using Microsoft.CodeAnalysis;

namespace CDelta.Frontend.CSharp;

/// <summary>The <c>.editorconfig</c> files that apply to a source file, nearest first.</summary>
internal static class EditorConfigs
{
    private const string CSharpExtension = ".cs";
    private const string CDeltaExtension = ".csz";
    private const char FieldSeparator = '\0';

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

    /// <summary>
    /// The options of a source file: those of the same path named <c>.cs</c> for a <c>.csz</c> file,
    /// with the sections that match the file itself applied over them.
    /// </summary>
    public static IReadOnlyDictionary<string, string> Effective(string source)
    {
        string file = Path.GetFullPath(source);
        IReadOnlyList<(string Path, string Text)> configs = Of(file);
        var options = new Dictionary<string, string>(StringComparer.Ordinal);
        if (configs.Count == 0)
        {
            return options;
        }

        ImmutableArray<AnalyzerConfig> parsed = [.. configs.Select(config => AnalyzerConfig.Parse(config.Text, config.Path))];
        var set = AnalyzerConfigSet.Create(parsed);
        if (string.Equals(Path.GetExtension(file), CDeltaExtension, StringComparison.OrdinalIgnoreCase))
        {
            Merge(options, set, Path.ChangeExtension(file, CSharpExtension));
        }

        Merge(options, set, file);
        return options;
    }

    /// <summary>The text of every <c>.editorconfig</c> that applies to any of the files, for a key that changes with them.</summary>
    public static string Fingerprint(IEnumerable<string> files)
    {
        var builder = new StringBuilder();
        foreach ((string path, string text) in files.SelectMany(Of).Distinct().Order())
        {
            builder.Append(path).Append(FieldSeparator).Append(text).Append(FieldSeparator);
        }

        return builder.ToString();
    }

    /// <summary>An <c>.editorconfig</c> with one section for each file holding its effective options, for tools that read the files of a directory.</summary>
    public static (string Path, string Text) Synthesize(IReadOnlyList<string> files)
    {
        string root = Path.GetPathRoot(files[0]) ?? string.Empty;
        var text = new StringBuilder("root = true\n");
        foreach (string file in files)
        {
            text.Append("[/").Append(Escape(Path.GetRelativePath(root, file).Replace('\\', '/'))).Append("]\n");
            foreach ((string key, string value) in Effective(file))
            {
                text.Append(key).Append(" = ").Append(value).Append('\n');
            }
        }

        return (Path.Combine(root, FileName), text.ToString());
    }

    private static void Merge(Dictionary<string, string> options, AnalyzerConfigSet set, string file)
    {
        AnalyzerConfigOptionsResult found = set.GetOptionsForSourcePath(file);
        foreach ((string key, string value) in found.AnalyzerOptions)
        {
            options[key] = value;
        }

        foreach ((string id, ReportDiagnostic severity) in found.TreeOptions)
        {
            options[SeverityKey(id)] = SeverityName(severity);
        }
    }

    /// <summary>The <c>.editorconfig</c> and the 1-based line that set an option for a file, nearest file first.</summary>
    public static (string Path, int Line)? Locate(string file, string key)
    {
        foreach ((string path, string text) in Of(Path.GetFullPath(file)))
        {
            string[] lines = text.Split('\n');
            for (int index = lines.Length - 1; index >= 0; index--)
            {
                int separator = lines[index].IndexOf('=', StringComparison.Ordinal);
                if (separator > 0 && lines[index][..separator].Trim().Equals(key, StringComparison.OrdinalIgnoreCase))
                {
                    return (path, index + 1);
                }
            }
        }

        return null;
    }

    public static string SeverityKey(string id) => "dotnet_diagnostic." + id.ToLowerInvariant() + ".severity";

    private static string SeverityName(ReportDiagnostic severity) => severity switch
    {
        ReportDiagnostic.Error => "error",
        ReportDiagnostic.Warn => "warning",
        ReportDiagnostic.Info => "suggestion",
        ReportDiagnostic.Hidden => "silent",
        ReportDiagnostic.Suppress => "none",
        _ => "default",
    };

    private static string Escape(string path)
    {
        var escaped = new StringBuilder();
        foreach (char character in path)
        {
            if (character is '*' or '?' or '[' or ']' or '{' or '}' or '\\' or ',')
            {
                escaped.Append('\\');
            }

            escaped.Append(character);
        }

        return escaped.ToString();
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
