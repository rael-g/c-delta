namespace CDelta.Projection.CSharp;

public sealed record StubOptions(string Namespace, string ClassName, IReadOnlyList<string> Only, DotNetRawOptions? DotNet = null);
