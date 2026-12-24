using CDelta.Ir;

namespace CDelta.Core;

public sealed record BuildFacts(BuildMode Mode, Target Target, bool LinkLibC, bool IsTest, IReadOnlyDictionary<string, BuildOption> Options, string PackageRoot, IReadOnlyList<EmbedRoot>? DependencyRoots = null, string? ComptimeCache = null, ISet<string>? FilesRead = null);
