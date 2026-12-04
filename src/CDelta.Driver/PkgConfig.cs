using CDelta.Diagnostics;
using CDelta.Toolchain;

namespace CDelta.Driver;

internal sealed class PkgConfig
{
    private const string Program = "pkg-config";
    private const string SearchVariable = "PKG_CONFIG_PATH";
    private const string OnlyVariable = "PKG_CONFIG_LIBDIR";
    private const string IncludeFlag = "-I";
    private const string DefineFlag = "-D";
    private const string DirectoryFlag = "-L";
    private const string LibraryFlag = "-l";
    private const int FlagLength = 2;

    private readonly Dictionary<string, List<NativeLibrary>> _libraries = new(StringComparer.Ordinal);

    public List<string> LinkerArguments { get; } = [];

    public List<(string Directory, string Library)> Found { get; } = [];

    public IEnumerable<NativeLibrary> Links(string name, bool linkedStatically) =>
        _libraries.TryGetValue(name, out List<NativeLibrary>? found) ? found : [new NativeLibrary(name, linkedStatically)];

    public ProjectPlan? Resolve(ProjectPlan plan, IProcessRunner runner, bool host, IReadOnlyList<string> paths, DiagnosticBag diagnostics)
    {
        Dictionary<string, string> environment = Environment(paths, host);
        List<string> includes = [.. plan.IncludeDirectories];
        List<string> defines = [.. plan.Defines];
        List<string> directories = [.. plan.LibraryDirectories];
        foreach ((string name, bool linkedStatically, string? package) in plan.Libraries)
        {
            if (package is not { Length: > 0 })
            {
                continue;
            }

            if (!host && paths.Count == 0)
            {
                Report(diagnostics, plan, "pkg-config is asked for " + package + " only when the target is the host or a PkgConfigPath holds its files");
                return null;
            }

            string[]? compile = Ask(runner, plan, environment, diagnostics, ["--cflags", package]);
            string[]? direct = compile is null ? null : Ask(runner, plan, environment, diagnostics, ["--libs", package]);
            string[]? link = direct is null || !linkedStatically ? direct : Ask(runner, plan, environment, diagnostics, ["--static", "--libs", package]);
            if (link is null)
            {
                return null;
            }

            includes.AddRange(Values(compile!, IncludeFlag));
            defines.AddRange(Values(compile!, DefineFlag));
            directories.AddRange(Values(link, DirectoryFlag));
            if (paths.Count > 0 && !linkedStatically)
            {
                Found.AddRange(from directory in Values(link, DirectoryFlag) from library in Values(link, LibraryFlag) select (directory, library));
            }

            HashSet<string> own = [.. Values(direct!, LibraryFlag)];
            _libraries[name] = [.. Values(link, LibraryFlag).Select(library => new NativeLibrary(library, linkedStatically && own.Contains(library)))];
            LinkerArguments.AddRange(link.Where(flag => !flag.StartsWith(DirectoryFlag, StringComparison.Ordinal) && !flag.StartsWith(LibraryFlag, StringComparison.Ordinal)));
        }

        return plan with { IncludeDirectories = includes, Defines = defines, LibraryDirectories = directories };
    }

    private static Dictionary<string, string> Environment(IReadOnlyList<string> paths, bool host)
    {
        if (paths.Count == 0)
        {
            return [];
        }

        IEnumerable<string> searched = paths;
        if (host && System.Environment.GetEnvironmentVariable(SearchVariable) is { Length: > 0 } inherited)
        {
            searched = paths.Append(inherited);
        }

        return new() { [host ? SearchVariable : OnlyVariable] = string.Join(Path.PathSeparator, searched) };
    }

    private static IEnumerable<string> Values(string[] flags, string prefix) =>
        flags.Where(flag => flag.StartsWith(prefix, StringComparison.Ordinal)).Select(flag => flag[FlagLength..]);

    private static string[]? Ask(IProcessRunner runner, ProjectPlan plan, Dictionary<string, string> environment, DiagnosticBag diagnostics, string[] arguments)
    {
        if (PathSearch.Find(Program) is not { } program)
        {
            Report(diagnostics, plan, Program + " was not found");
            return null;
        }

        ToolResult result = runner.Run(program, arguments, environment);
        if (result.ExitCode != 0)
        {
            Report(diagnostics, plan, result.StandardError.Trim());
            return null;
        }

        return result.StandardOutput.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
    }

    private static void Report(DiagnosticBag diagnostics, ProjectPlan plan, string note) =>
        diagnostics.Add(DiagnosticCode.CD0001, new Location(plan.ProjectPath, 0, 0), new Note(null, note));
}
