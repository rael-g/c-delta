namespace CDelta.Frontend.CSharp;

/// <summary>The file extensions of CΔ sources: <c>.csz</c>, and <c>.cs</c> while it is still accepted.</summary>
public static class SourceFiles
{
    public const string Extension = ".csz";
    public const string AcceptedExtension = ".cs";
    public const string StubSuffix = ".g" + Extension;

    public static IReadOnlyList<string> Patterns { get; } = ["*" + Extension, "*" + AcceptedExtension];

    public static bool IsSource(string path) =>
        path.EndsWith(Extension, StringComparison.OrdinalIgnoreCase) || path.EndsWith(AcceptedExtension, StringComparison.OrdinalIgnoreCase);

    public static IEnumerable<string> Enumerate(string directory) =>
        Patterns.SelectMany(pattern => Directory.EnumerateFiles(directory, pattern, SearchOption.AllDirectories))
            .Where(path => IsSource(path));
}
