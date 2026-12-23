using System.Text;

namespace CDelta.Cli;

internal static class ProjectionDirectory
{
    public const string IndexName = ".cdelta-project";

    private const string RefusalSuffix = ".refusals";
    private const string RefusalLine = "skip ";
    private const int Success = 0;
    private const int CompileErrors = 1;

    public static int Run(string directory, IReadOnlyDictionary<string, string> files, bool check)
    {
        List<string> written = [.. files.Keys.Order(StringComparer.Ordinal)];
        string indexPath = Path.Combine(directory, IndexName);
        List<string> indexed = File.Exists(indexPath)
            ? [.. File.ReadAllLines(indexPath).Where(line => IsInside(directory, line))]
            : [];
        string index = string.Concat(written.Select(name => name + "\n"));
        if (check)
        {
            return Check(directory, files, indexed);
        }

        Directory.CreateDirectory(directory);
        foreach (string stale in indexed.Where(name => !files.ContainsKey(name)))
        {
            File.Delete(Path.Combine(directory, stale));
        }

        foreach (string name in written)
        {
            WriteWhenChanged(Path.Combine(directory, name), files[name]);
        }

        WriteWhenChanged(indexPath, index);
        return Success;
    }

    private static bool IsInside(string directory, string name)
    {
        if (name.Length == 0 || Path.IsPathRooted(name))
        {
            return false;
        }

        string root = Path.GetFullPath(directory) + Path.DirectorySeparatorChar;
        return Path.GetFullPath(name, root).StartsWith(root, StringComparison.Ordinal);
    }

    private static void WriteWhenChanged(string path, string content)
    {
        if (!File.Exists(path) || File.ReadAllText(path) != content)
        {
            File.WriteAllText(path, content, new UTF8Encoding(false));
        }
    }

    private static int Check(string directory, IReadOnlyDictionary<string, string> files, List<string> indexed)
    {
        var reasons = new List<string>();
        foreach ((string name, string content) in files.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            string path = Path.Combine(directory, name);
            if (!File.Exists(path))
            {
                reasons.Add(path + " is missing");
            }
            else if (File.ReadAllText(path) != content)
            {
                reasons.Add(path + " differs from the one this run writes");
                if (name.EndsWith(RefusalSuffix, StringComparison.Ordinal))
                {
                    reasons.AddRange(NewRefusals(File.ReadAllLines(path), content));
                }
            }
        }

        reasons.AddRange(indexed.Where(name => !files.ContainsKey(name)).Select(name => Path.Combine(directory, name) + " is in " + IndexName + " and this run does not write it"));
        foreach (string reason in reasons)
        {
            Console.Error.Write(reason + "\n");
        }

        return reasons.Count == 0 ? Success : CompileErrors;
    }

    private static IEnumerable<string> NewRefusals(string[] committed, string content)
    {
        var known = new HashSet<string>(committed, StringComparer.Ordinal);
        return content.Split('\n').Where(line => line.StartsWith(RefusalLine, StringComparison.Ordinal) && !known.Contains(line)).Select(line => "  refused now: " + line[RefusalLine.Length..]);
    }
}
