namespace CDelta.Toolchain;

public sealed class GccProvider(IProcessRunner runner, string executable) : IToolchainProvider
{
    private const int MinimumMajor = 13;
    private static readonly string[] _builtinNames = ["include", "include-fixed"];

    public string Name => "gcc";

    public string Executable { get; } = executable;

    public string CppLibrary => "stdc++";

    public string CxxExecutable => DriverFor(true);

    public bool SupportsTarget(string target) => TargetTriples.Clang(target) is not null;

    public bool MeetsMinimumVersion(out string version)
    {
        ToolResult result = runner.Run(Executable, ["-dumpfullversion"]);
        version = result.StandardOutput.Trim();
        return result.ExitCode == 0 && Versions.TryParse(version, out int major, out _, out _) && major >= MinimumMajor;
    }

    public IReadOnlyList<string> SystemIncludeDirectories(string target) =>
        IncludeProbe.Directories(arguments => runner.Run(Executable, arguments), []);

    public IReadOnlyList<string> BuiltinIncludeDirectories(string target) =>
        [.. _builtinNames.Select(name => runner.Run(Executable, ["-print-file-name=" + name]).StandardOutput.Trim()).Where(Path.IsPathRooted)];

    public ToolResult Compile(CompileRequest request)
    {
        List<string> arguments = ["-c"];
        CommonFlags.AddCompileFlags(arguments, request.Mode, !(request.Cpp || request.Assembly), request.FramePointers);
        CommonFlags.AddSharedCompileFlags(arguments, request);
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
        return runner.Run(DriverFor(request.Cpp), arguments);
    }

    public ToolResult Archive(ArchiveRequest request) =>
        runner.Run(PathSearch.Find("ar") ?? "ar", ["rcs", request.Output, .. request.Objects]);

    public ToolResult Link(LinkRequest request)
    {
        List<string> arguments = [];
        if (request.Shared)
        {
            arguments.Add("-shared");
        }

        arguments.AddRange(request.Objects);
        arguments.Add("-o");
        arguments.Add(request.Output);
        CommonFlags.AddLibraries(arguments, request.Libraries, request.NativeLibraries ?? [], request.LibraryDirectories ?? []);
        CommonFlags.AddLinkerOptions(arguments, request);
        return runner.Run(DriverFor(request.Cpp), arguments);
    }

    private string DriverFor(bool cpp)
    {
        if (!cpp)
        {
            return Executable;
        }

        string directory = Path.GetDirectoryName(Executable) ?? string.Empty;
        string name = Path.GetFileName(Executable);
        string suffix = name.StartsWith("gcc-", StringComparison.Ordinal) ? name["gcc".Length..] : string.Empty;
        return Path.Combine(directory, "g++" + suffix);
    }
}
