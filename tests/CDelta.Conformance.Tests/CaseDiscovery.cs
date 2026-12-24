using CDelta.Frontend.CSharp;
using CDelta.Driver;
using CDelta.Tests;

namespace CDelta.Conformance.Tests;

internal static class CaseDiscovery
{
    private static readonly string[] _allModes = ["Debug", "ReleaseSafe", "ReleaseFast", "ReleaseSmall"];
    private static readonly string[] _safeModes = ["Debug", "ReleaseSafe"];
    private static readonly string[] _pushModes = ["Debug", "ReleaseFast"];
    private const string FullVariable = "CDELTA_FULL";

    private const string NativeTarget = "native";
    private static readonly string[] _foreignTargets = ["aarch64-linux-gnu", "x86_64-windows-gnu"];

    public static string Root() => Path.Combine(GoldenFile.RepositoryRoot(), "tests", "conformance");

    public static string Toolchain() => Environment.GetEnvironmentVariable("CDELTA_TOOLCHAIN") is { Length: > 0 } toolchain ? toolchain : "auto";

    public static string Host() => HostTarget.Resolve() ?? "x86_64-linux-gnu";

    public static IEnumerable<ConformanceCase> Cases() =>
        Discover(
            Root(),
            Host(),
            Environment.GetEnvironmentVariable("CDELTA_MODE"),
            Environment.GetEnvironmentVariable("CDELTA_TARGET"),
            Environment.GetEnvironmentVariable("CDELTA_FILTER"),
            Environment.GetEnvironmentVariable(FullVariable) is { Length: > 0 });

    public static IEnumerable<ConformanceCase> ComparedOnly() =>
        Compared(Root(), Host()).Except(Cases());

    public static IEnumerable<ConformanceCase> Compared(string root, string host)
    {
        foreach ((string relative, string stem) in Sources(root, null))
        {
            string[] modes = ReadList(stem + ".modes") ?? _pushModes;
            foreach (string mode in modes.Intersect(_pushModes, StringComparer.Ordinal))
            {
                foreach (string target in Targets(stem, host))
                {
                    yield return new ConformanceCase(relative, mode, target);
                }
            }
        }
    }

    public static IEnumerable<ConformanceCase> Discover(string root, string host, string? modeFilter, string? targetFilter, string? textFilter, bool full)
    {
        bool everyMode = modeFilter is not null || full;
        foreach ((string relative, string stem) in Sources(root, textFilter))
        {
            string[] modes = ReadList(stem + ".modes") ?? (File.Exists(stem + ".panic") ? _safeModes : _allModes);
            string[] targets = Targets(stem, host);
            foreach (string mode in everyMode ? modes : [.. modes.Intersect(_pushModes, StringComparer.Ordinal)])
            {
                foreach (string target in targets)
                {
                    if ((modeFilter is null || modeFilter == mode) && Selected(target, targetFilter, host, full))
                    {
                        yield return new ConformanceCase(relative, mode, target);
                    }
                }
            }
        }
    }

    private static IEnumerable<(string Relative, string Stem)> Sources(string root, string? textFilter) =>
        Directory.GetFiles(root, "*" + SourceFiles.Extension, SearchOption.AllDirectories)
            .Order(StringComparer.Ordinal)
            .Select(path => (Path.GetRelativePath(root, path).Replace('\\', '/'), path[..^SourceFiles.Extension.Length]))
            .Where(source => textFilter is null || source.Item1.Contains(textFilter, StringComparison.Ordinal));

    private static string[] Targets(string stem, string host) =>
        [.. (ReadList(stem + ".targets") ?? [host]).Select(t => t == NativeTarget ? host : t).Distinct(StringComparer.Ordinal)];

    private static bool Selected(string target, string? filter, string host, bool full) => filter switch
    {
        null => target == host || (full && _foreignTargets.Contains(target, StringComparer.Ordinal)),
        NativeTarget => target == host,
        _ => target == filter,
    };

    private static string[]? ReadList(string path) =>
        File.Exists(path)
            ? File.ReadAllText(path).Split([' ', '\n', '\r', '\t'], StringSplitOptions.RemoveEmptyEntries)
            : null;
}
