namespace CDelta.Toolchain;

public interface IToolchainProvider
{
    string Name { get; }

    string Executable { get; }

    string CppLibrary { get; }

    bool SupportsTarget(string target);

    string TargetSpelling(string target) => target;

    bool MeetsMinimumVersion(out string version);

    IReadOnlyList<string> SystemIncludeDirectories(string target);

    IReadOnlyList<string> BuiltinIncludeDirectories(string target);

    ToolResult Compile(CompileRequest request);

    ToolResult Link(LinkRequest request);

    ToolResult Archive(ArchiveRequest request);
}
