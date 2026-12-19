using CDelta.Diagnostics;

namespace CDelta.Driver;

internal static class SharedLibraries
{
    private const string WindowsMarker = "-windows-";
    private const string MacosMarker = "-macos-";
    private const string LinuxOrigin = "-rpath,$ORIGIN";
    private const string MacosOrigin = "-rpath,@loader_path";

    public static List<string> Locate(string target, IEnumerable<(string Directory, string Library)> candidates) =>
        [.. candidates.Where(c => Directory.Exists(c.Directory)).SelectMany(c => Files(target, c.Directory, c.Library)).Distinct(StringComparer.Ordinal)];

    public static IReadOnlyList<string> LinkerArguments(string target, IReadOnlyList<string> libraries, string subdirectory = "", bool always = false) =>
        (libraries.Count == 0 && !always) || target.Contains(WindowsMarker, StringComparison.Ordinal) ? []
        : [(target.Contains(MacosMarker, StringComparison.Ordinal) ? MacosOrigin : LinuxOrigin) + subdirectory];

    public static bool Copy(IReadOnlyList<string> libraries, string directory, PrefixFiles? prefix, DiagnosticBag diagnostics)
    {
        foreach (string library in libraries)
        {
            string copy = Path.Combine(directory, Path.GetFileName(library));
            if (Path.GetFullPath(copy) == Path.GetFullPath(library))
            {
                continue;
            }

            if (prefix is not null && !prefix.Reserve(copy, library, diagnostics))
            {
                return false;
            }

            if (prefix is null || !File.Exists(copy) || !File.ReadAllBytes(copy).AsSpan().SequenceEqual(File.ReadAllBytes(library)))
            {
                File.Copy(library, copy, true);
            }
        }

        return true;
    }

    private static IEnumerable<string> Files(string target, string directory, string name)
    {
        if (target.Contains(WindowsMarker, StringComparison.Ordinal))
        {
            return new[] { name + ".dll", "lib" + name + ".dll" }.Select(file => Path.Combine(directory, file)).Where(File.Exists);
        }

        if (target.Contains(MacosMarker, StringComparison.Ordinal))
        {
            return Directory.GetFiles(directory, "lib" + name + ".dylib").Concat(Directory.GetFiles(directory, "lib" + name + ".*.dylib"));
        }

        return Directory.GetFiles(directory, "lib" + name + ".so").Concat(Directory.GetFiles(directory, "lib" + name + ".so.*"));
    }
}
