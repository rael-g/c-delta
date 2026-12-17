namespace CDelta.Driver;

internal sealed class CacheUse(string build, DateTime began)
{
    private const string ManifestsSuffix = ".used";

    private readonly Dictionary<string, HashSet<string>> _used = new(StringComparer.Ordinal);

    public static string ManifestsOf(string directory) => directory + ManifestsSuffix;

    public Action<string> Track(string directory)
    {
        if (!_used.TryGetValue(directory, out HashSet<string>? keys))
        {
            keys = new HashSet<string>(StringComparer.Ordinal);
            _used[directory] = keys;
        }

        return key => keys.Add(key);
    }

    public void Prune()
    {
        foreach ((string directory, HashSet<string> keys) in _used)
        {
            try
            {
                string manifests = ManifestsOf(directory);
                Directory.CreateDirectory(manifests);
                File.WriteAllLines(Path.Combine(manifests, build), keys.Order(StringComparer.Ordinal));
                var kept = new HashSet<string>(Directory.EnumerateFiles(manifests).SelectMany(File.ReadLines), StringComparer.Ordinal);
                if (Directory.Exists(directory))
                {
                    Delete(directory, kept);
                }
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
            }
        }
    }

    private void Delete(string directory, HashSet<string> kept)
    {
        foreach (string entry in Directory.EnumerateFileSystemEntries(directory))
        {
            if (kept.Contains(Path.GetFileName(entry)) || LastWrite(entry) >= began)
            {
                continue;
            }

            if (Directory.Exists(entry))
            {
                Directory.Delete(entry, true);
            }
            else
            {
                File.Delete(entry);
            }
        }
    }

    private static DateTime LastWrite(string entry) =>
        Directory.Exists(entry) ? Directory.GetLastWriteTimeUtc(entry) : File.GetLastWriteTimeUtc(entry);
}
