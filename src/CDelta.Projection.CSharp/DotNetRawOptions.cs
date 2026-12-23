using CDelta.Projection;

namespace CDelta.Projection.CSharp;

public sealed record DotNetRawOptions(string Library, string ShimLibrary, bool DeclaresAssemblyAttribute, bool IsPublic, IReadOnlyList<ShimDeclaration> Shim);
