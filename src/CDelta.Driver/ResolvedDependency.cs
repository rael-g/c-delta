namespace CDelta.Driver;

public sealed record DependencyOrigin(string Path, int Line);

public sealed record ResolvedDependency(
    string Name,
    string Version,
    string Kind,
    string Linkage,
    DependencyOrigin DecidedBy,
    IReadOnlyList<string> Via);
