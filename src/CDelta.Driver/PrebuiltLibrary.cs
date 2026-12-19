namespace CDelta.Driver;

public sealed record PrebuiltLibrary(
    string Name,
    string? Url,
    string? Hash,
    IReadOnlyList<string> Targets,
    string? Linkage,
    bool Optional);
