using CDelta.Core;

namespace CDelta.Driver;

public sealed record ProjectPlan(
    string ProjectPath,
    string PackageName,
    string? Target,
    string? OptimizeMode,
    string? Toolchain,
    bool EmitC,
    IReadOnlyList<string> Sources,
    IReadOnlyList<(string Path, string Flags)> CSources,
    IReadOnlyList<(string Path, string Flags)> CppSources,
    IReadOnlyList<string> IncludeDirectories,
    IReadOnlyList<string> Defines,
    IReadOnlyList<(string Name, bool Static, string? PkgConfig)> Libraries,
    IReadOnlyList<string> LibraryDirectories,
    IReadOnlyList<(string Path, string Flags)> AsmSources,
    string? EntrySymbol,
    string? LinkerScript,
    IReadOnlyList<string> LinkerArgs,
    string? OutputType = null,
    string? LibraryKind = null,
    string Version = "1.0.0",
    IReadOnlyDictionary<string, BuildOption>? BuildOptions = null,
    bool IsTestProject = false,
    IReadOnlyList<(string Path, string Linkage)>? ProjectReferences = null,
    IReadOnlyList<string>? References = null,
    IReadOnlyList<ProjectPlan>? Dependencies = null,
    string? AllocationPanics = null,
    string? TestRunner = null,
    string? StackTraces = null,
    IReadOnlyList<SourceReference>? SourceReferences = null,
    IReadOnlyList<string>? PkgConfigPaths = null,
    IReadOnlyList<ConfigHeader>? ConfigHeaders = null,
    string? Linkage = null,
    string? PkgConfig = null,
    IReadOnlyList<(string Name, string Linkage)>? PackageReferences = null,
    IReadOnlyList<string>? CarriedPackages = null,
    string? AssetsFile = null,
    IReadOnlyList<(string Item, string Path)>? Inputs = null,
    IReadOnlyList<string>? NoWarn = null,
    IReadOnlyList<string>? WarningsAsErrors = null,
    IReadOnlyList<string>? Headers = null,
    string? LinkLibC = null)
{
    public string Directory => System.IO.Path.GetDirectoryName(ProjectPath)!;
}
