using System.Text.RegularExpressions;

namespace CDelta.Toolchain;

public sealed partial class ZigProvider(IProcessRunner runner, string executable, string? requestedTarget = null, ZigCaches? caches = null) : IToolchainProvider
{
    private const int MinimumMajor = 0;
    private const int MinimumMinor = 15;
    private const int MinimumPatch = 1;

    public string Name => "zig";

    public string Executable { get; } = executable;

    public string CppLibrary => "c++";

    public string? GlobalCache => caches?.Global;

    public string TargetSpelling(string target) => requestedTarget ?? target;

    public bool SupportsTarget(string target) => TargetTriples.Zig(target) is not null;

    public bool MeetsMinimumVersion(out string version)
    {
        ToolResult result = Run(["version"]);
        version = result.StandardOutput.Trim();
        if (result.ExitCode != 0 || !Versions.TryParse(version, out int major, out int minor, out int patch))
        {
            return false;
        }

        return (major, minor, patch).CompareTo((MinimumMajor, MinimumMinor, MinimumPatch)) >= 0;
    }

    public IReadOnlyList<string> SystemIncludeDirectories(string target) =>
        IncludeProbe.Directories(Run, ["cc", .. Arguments(target)]);

    public IReadOnlyList<string> BuiltinIncludeDirectories(string target)
    {
        ToolResult result = Run(["env"]);
        Match match = LibraryDirectory().Match(result.StandardOutput);
        return result.ExitCode == 0 && match.Success
            ? [Path.Combine(match.Groups[1].Value.Replace("\\\\", "\\", StringComparison.Ordinal), "include")]
            : [];
    }

    [GeneratedRegex("lib_dir\"?\\s*[=:]\\s*\"((?:\\\\.|[^\"\\\\])*)\"")]
    private static partial Regex LibraryDirectory();

    public ToolResult Compile(CompileRequest request)
    {
        List<string> arguments = [request.Cpp ? "c++" : "cc", .. Arguments(request.Target), "-c"];
        CommonFlags.AddCompileFlags(arguments, request.Mode, !(request.Cpp || request.Assembly), request.FramePointers);
        CommonFlags.AddSharedCompileFlags(arguments, request);
        arguments.Add("-fno-sanitize=undefined");
        foreach (string directory in request.IncludeDirectories)
        {
            arguments.Add("-I" + directory);
        }

        foreach (string define in request.Defines)
        {
            arguments.Add("-D" + define);
        }

        arguments.AddRange(request.ExtraFlags ?? []);
        arguments.Add(request.Source);
        arguments.Add("-o");
        arguments.Add(request.Output);
        return Run(arguments);
    }

    public ToolResult Archive(ArchiveRequest request) =>
        Run(["ar", "rcs", request.Output, .. request.Objects]);

    public ToolResult Link(LinkRequest request)
    {
        List<string> arguments = [request.Cpp ? "c++" : "cc", .. Arguments(request.Target)];
        if (request.Shared)
        {
            arguments.Add("-shared");
        }

        arguments.AddRange(request.Objects);
        arguments.Add("-o");
        arguments.Add(request.Output);
        CommonFlags.AddLibraries(arguments, request.Libraries, request.NativeLibraries ?? [], request.LibraryDirectories ?? [], false);
        CommonFlags.AddLinkerOptions(arguments, request);
        return Run(arguments);
    }

    private ToolResult Run(IReadOnlyList<string> arguments) =>
        caches is null ? runner.Run(Executable, arguments) : runner.Run(Executable, arguments, caches.Environment);

    public IReadOnlyList<string> Arguments(string target)
    {
        IReadOnlyList<string> arguments = TargetTriples.ZigArguments(target);
        return requestedTarget is null ? arguments : ["-target", requestedTarget, .. arguments.Skip(2)];
    }
}
