using CDelta.Ir;

namespace CDelta.Backend.C;

/// <summary>A declaration of an import that an export implements: its C prototype with a marker for
/// the name, the cast of its return and the import that declares it.</summary>
public sealed record ImplementedDeclaration(string Prototype, string ReturnCast, CImportDecl Import);
