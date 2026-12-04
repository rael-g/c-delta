using System.Text.RegularExpressions;

namespace CDelta.Driver;

internal static class SourceGlob
{
    private const char ListSeparator = ';';

    public static IReadOnlyList<string> Split(string? list) =>
        (list ?? string.Empty).Split(ListSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    public static IReadOnlyList<string> Files(string root, string? globs)
    {
        List<Regex> patterns = [.. Split(globs).Select(Pattern)];
        return
        [
            .. Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
                .Where(file => patterns.Any(pattern => pattern.IsMatch(System.IO.Path.GetRelativePath(root, file).Replace('\\', '/'))))
                .Order(StringComparer.Ordinal),
        ];
    }

    private static Regex Pattern(string glob)
    {
        string text = Regex.Escape(glob.Replace('\\', '/'))
            .Replace(@"\*\*/", "(.*/)?", StringComparison.Ordinal)
            .Replace(@"\*\*", ".*", StringComparison.Ordinal)
            .Replace(@"\*", "[^/]*", StringComparison.Ordinal)
            .Replace(@"\?", "[^/]", StringComparison.Ordinal);
        return new Regex("^" + text + "$", RegexOptions.CultureInvariant);
    }
}
