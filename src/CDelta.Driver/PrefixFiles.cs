using CDelta.Diagnostics;

namespace CDelta.Driver;

internal sealed class PrefixFiles
{
    private const string ManifestName = "prefix-files.txt";

    private readonly string _manifest;
    private readonly HashSet<string> _previous;
    private readonly HashSet<string> _written = new(StringComparer.Ordinal);

    public PrefixFiles(string intermediate)
    {
        _manifest = Path.Combine(intermediate, ManifestName);
        _previous = File.Exists(_manifest) ? [.. File.ReadAllLines(_manifest)] : [];
    }

    public bool Reserve(string destination, string? source, DiagnosticBag diagnostics)
    {
        string path = Path.GetFullPath(destination);
        bool conflict = File.Exists(path)
            && !_previous.Contains(path)
            && (source is null || !SameContents(source, path));
        if (conflict)
        {
            diagnostics.Add(DiagnosticCode.CD0001, new Location(source ?? path, 0, 0), new Note(null, "another output of the prefix put a different file at " + path));
            return false;
        }

        _written.Add(path);
        return true;
    }

    public void Save() => File.WriteAllLines(_manifest, _written.Order(StringComparer.Ordinal));

    private static bool SameContents(string first, string second) =>
        new FileInfo(first).Length == new FileInfo(second).Length && File.ReadAllBytes(first).AsSpan().SequenceEqual(File.ReadAllBytes(second));
}
