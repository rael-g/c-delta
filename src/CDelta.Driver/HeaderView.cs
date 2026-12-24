using CDelta.Frontend.C;

namespace CDelta.Driver;

internal static class HeaderView
{
    private const string ParentSegment = "..";

    /// <summary>Returns the original path of each copy.</summary>
    public static Dictionary<string, string> Write(string directory, IReadOnlyList<CInclusion> inclusions, IReadOnlyList<string> targetDirectories)
    {
        var copies = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach ((string name, string source) in Names(inclusions))
        {
            if (targetDirectories.Any(owned => File.Exists(Path.Combine(owned, name))))
            {
                continue;
            }

            string path = Path.Combine(directory, name);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.Copy(source, path, true);
            copies[path] = source;
        }

        return copies;
    }

    private static Dictionary<string, string> Names(IReadOnlyList<CInclusion> inclusions)
    {
        var names = new Dictionary<string, string>(StringComparer.Ordinal);
        var found = new HashSet<(string Path, string Name)>();
        bool changed = true;
        while (changed)
        {
            changed = false;
            foreach (CInclusion inclusion in inclusions)
            {
                foreach (string name in NamesOf(inclusion, found).ToList())
                {
                    if (found.Add((inclusion.Path, name)))
                    {
                        names.TryAdd(name, inclusion.Path);
                        changed = true;
                    }
                }
            }
        }

        return names;
    }

    private static IEnumerable<string> NamesOf(CInclusion inclusion, HashSet<(string Path, string Name)> found)
    {
        if (Path.IsPathRooted(inclusion.Spelling))
        {
            return [];
        }

        if (inclusion.Includer is null)
        {
            return Inside(string.Empty, inclusion.Spelling);
        }

        string beside = Path.GetFullPath(inclusion.Spelling, Path.GetDirectoryName(Path.GetFullPath(inclusion.Includer))!);
        return found.Where(entry => entry.Path == inclusion.Includer)
            .SelectMany(entry => Inside(beside == Path.GetFullPath(inclusion.Path) ? Path.GetDirectoryName(entry.Name)! : string.Empty, inclusion.Spelling));
    }

    private static IEnumerable<string> Inside(string directory, string spelling)
    {
        string root = Path.GetFullPath(Path.DirectorySeparatorChar.ToString());
        string name = Path.GetRelativePath(root, Path.GetFullPath(Path.Combine(directory, spelling), root));
        return spelling.StartsWith(ParentSegment, StringComparison.Ordinal) && directory.Length == 0 ? [] : [name];
    }
}
