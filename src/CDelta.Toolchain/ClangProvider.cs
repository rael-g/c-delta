namespace CDelta.Toolchain;

public sealed class ClangProvider(IProcessRunner runner, string executable, string? sysroot = null) : IToolchainProvider
{
    private const int MinimumMajor = 18;

    public string Name => "clang";

    public string Executable { get; } = executable;

    public string CppLibrary => "stdc++";

    public string? Sysroot => sysroot;

    public string CxxExecutable => DriverFor(true);

    public string ArchiverExecutable => ArchiverPath();

    public string RanlibExecutable
    {
        get
        {
            string sibling = Path.Combine(Path.GetDirectoryName(Executable) ?? string.Empty, "llvm-ranlib");
            return File.Exists(sibling) ? sibling : PathSearch.Find("llvm-ranlib") ?? PathSearch.Find("ranlib") ?? "ranlib";
        }
    }

    public bool SupportsTarget(string target) => TargetTriples.Clang(target) is not null;

    public bool MeetsMinimumVersion(out string version)
    {
        ToolResult result = runner.Run(Executable, ["--version"]);
        version = Versions.FirstVersion(result.StandardOutput) ?? string.Empty;
        return result.ExitCode == 0 && Versions.TryParse(version, out int major, out _, out _) && major >= MinimumMajor;
    }

    public IReadOnlyList<string> SystemIncludeDirectories(string target) =>
        IncludeProbe.Directories(arguments => runner.Run(Executable, arguments), [.. TargetArguments(target)]);

    public IReadOnlyList<string> BuiltinIncludeDirectories(string target)
    {
        ToolResult result = runner.Run(Executable, ["-print-resource-dir"]);
        string resource = result.StandardOutput.Trim();
        return result.ExitCode == 0 && resource.Length > 0 ? [Path.Combine(resource, "include")] : [];
    }

    public ToolResult Compile(CompileRequest request)
    {
        List<string> arguments = [.. TargetArguments(request.Target), "-c"];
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
        runner.Run(ArchiverPath(), ["rcs", request.Output, .. request.Objects]);

    private string ArchiverPath()
    {
        string sibling = Path.Combine(Path.GetDirectoryName(Executable) ?? string.Empty, "llvm-ar");
        return File.Exists(sibling) ? sibling : PathSearch.Find("llvm-ar") ?? PathSearch.Find("ar") ?? "ar";
    }

    public ToolResult Link(LinkRequest request)
    {
        List<string> arguments = [.. TargetArguments(request.Target)];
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

    private IReadOnlyList<string> TargetArguments(string target) =>
        sysroot is null ? TargetTriples.ClangArguments(target) : [.. TargetTriples.ClangArguments(target), "--sysroot=" + sysroot];

    private string DriverFor(bool cpp)
    {
        if (!cpp)
        {
            return Executable;
        }

        string directory = Path.GetDirectoryName(Executable) ?? string.Empty;
        string name = Path.GetFileName(Executable);
        string suffix = name.StartsWith("clang-", StringComparison.Ordinal) ? name["clang".Length..] : string.Empty;
        return Path.Combine(directory, "clang++" + suffix);
    }
}
