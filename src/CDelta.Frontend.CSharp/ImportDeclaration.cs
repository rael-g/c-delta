namespace CDelta.Frontend.CSharp;

public sealed record ImportDeclaration(
    string Namespace,
    string ClassName,
    string SourcePath,
    int Line,
    int Column,
    IReadOnlyList<string> Headers,
    IReadOnlyList<string> Defines,
    IReadOnlyList<string> IncludeDirs,
    IReadOnlyList<string> Only,
    string? Project = null,
    bool IsPublic = false);
