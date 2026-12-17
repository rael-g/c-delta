namespace CDelta.Frontend.CSharp;

/// <summary>What a package is bound against: the sources of the package and the packages it sees.</summary>
public sealed record BindingInputs(
    string Corelib,
    string Package,
    IReadOnlyList<string> Symbols,
    IReadOnlyList<SourceInput> Sources,
    IReadOnlyList<SourcePackage> Dependencies);
