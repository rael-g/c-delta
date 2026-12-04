namespace CDelta.Driver;

public sealed record SourceReference(
    string Name,
    string? Url,
    string? Path,
    string? Sources,
    string? IncludeDirs,
    string? Defines,
    string? Recipe,
    string? Linkage,
    string? Hash = null,
    string? PkgConfig = null);
