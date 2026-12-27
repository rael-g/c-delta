using CDelta.Ir;

namespace CDelta.Core;

public static class CompilerIdentity
{
    /// <summary>The identity the keys of the comptime and hook caches start with.</summary>
    public static string Current { get; } =
        $"{typeof(CompilerIdentity).Assembly.ManifestModule.ModuleVersionId} {typeof(Module).Assembly.ManifestModule.ModuleVersionId}";
}
