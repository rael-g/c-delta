namespace CDelta.Driver;

public sealed record CScope(IReadOnlyList<string> Sources, IReadOnlyList<string> IncludeDirectories, IReadOnlyList<string> Defines);
