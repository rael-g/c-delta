using CDelta.Diagnostics;

namespace CDelta.Driver;

internal static class ContentFiles
{
    public static bool Copy(IEnumerable<ContentFile> files, Func<ContentFile, string> destination, DiagnosticBag diagnostics, PrefixFiles? prefix = null)
    {
        var planned = new Dictionary<string, (ContentFile File, bool Always)>(StringComparer.Ordinal);
        foreach (ContentFile file in files)
        {
            string target = System.IO.Path.GetFullPath(destination(file));
            if (!File.Exists(file.Source))
            {
                diagnostics.Add(DiagnosticCode.CD0001, new Location(file.Source, 0, 0), new Note(null, "file not found"));
                return false;
            }

            if (!planned.TryGetValue(target, out (ContentFile File, bool Always) earlier))
            {
                planned.Add(target, (file, file.Always));
            }
            else if (System.IO.Path.GetFullPath(earlier.File.Source) == System.IO.Path.GetFullPath(file.Source) || SameContents(earlier.File.Source, file.Source))
            {
                planned[target] = (earlier.File, earlier.Always || file.Always);
            }
            else
            {
                diagnostics.Add(DiagnosticCode.CD0001, new Location(file.Source, 0, 0), new Note(null, "another content item with different contents is copied to " + file.Path));
                return false;
            }
        }

        foreach ((string target, (ContentFile file, bool always)) in planned)
        {
            if (prefix is not null && !prefix.Reserve(target, file.Source, diagnostics))
            {
                return false;
            }

            if (System.IO.Path.GetFullPath(file.Source) != target && (always || Differs(file.Source, target)))
            {
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(target)!);
                File.Copy(file.Source, target, true);
                File.SetLastWriteTimeUtc(target, File.GetLastWriteTimeUtc(file.Source));
            }
        }

        return true;
    }

    private static bool Differs(string source, string copy)
    {
        var original = new FileInfo(source);
        var existing = new FileInfo(copy);
        return !existing.Exists || existing.Length != original.Length || existing.LastWriteTimeUtc != original.LastWriteTimeUtc;
    }

    private static bool SameContents(string first, string second) =>
        new FileInfo(first).Length == new FileInfo(second).Length && File.ReadAllBytes(first).AsSpan().SequenceEqual(File.ReadAllBytes(second));
}
