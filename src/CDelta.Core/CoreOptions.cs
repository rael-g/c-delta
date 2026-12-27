using CDelta.Ir;

namespace CDelta.Core;

public readonly record struct CoreOptions(BuildMode Mode, Target Target, bool? ErrorReturnTrace = null, IReadOnlyDictionary<string, BuildOption>? BuildOptions = null, string PackageRoot = "", bool IsTest = false, bool DeniesAllocationPanics = false, IReadOnlyList<EmbedRoot>? DependencyRoots = null, string? ComptimeCache = null, bool LinkLibC = true, IReadOnlyList<string>? TestPackageDirectories = null, Action<Module>? OnInstantiated = null, ISet<string>? FilesRead = null, string? Compiler = null, Action<string, string>? Identified = null)
{
    public bool TracesErrors => ErrorReturnTrace ?? Mode is BuildMode.Debug or BuildMode.ReleaseSafe;
}
