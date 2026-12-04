namespace CDelta.Frontend.CSharp;

public sealed record SourcePackage(string Name, IReadOnlyList<SourceInput> Sources, IReadOnlyList<string> References);
