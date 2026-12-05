using CDelta.Ir;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CDelta.Frontend.CSharp;

internal sealed partial class TypeMapper
{
    public bool HookView { get; set; }

    public TypeId DeclarationOf(INamedTypeSymbol type)
    {
        Location location = type.Locations.FirstOrDefault() ?? Location.None;
        return type.TypeKind switch
        {
            Microsoft.CodeAnalysis.TypeKind.Class => builder.StructType(FieldlessOf(type)),
            Microsoft.CodeAnalysis.TypeKind.Struct when IsOpaque(type) => OpaqueOf(type, location),
            Microsoft.CodeAnalysis.TypeKind.Struct => builder.StructType(StructOf(type, location)),
            Microsoft.CodeAnalysis.TypeKind.Enum => builder.EnumType(EnumOf(type, location)),
            Microsoft.CodeAnalysis.TypeKind.Interface when IsUnion(type) => builder.UnionType(UnionOf(type, location)),
            Microsoft.CodeAnalysis.TypeKind.Interface => builder.InterfaceType(InterfaceOf(type, location), []),
            _ => TypeId.None,
        };
    }

    private StringId? NamespaceOf(INamedTypeSymbol type) =>
        type.Locations.Any(location => location.IsInSource) && type.ContainingNamespace is { IsGlobalNamespace: false } space
            ? builder.Module.Intern(space.ToDisplayString())
            : null;

    private static bool IsPartial(INamedTypeSymbol type) =>
        type.DeclaringSyntaxReferences.Any(reference => reference.GetSyntax() is TypeDeclarationSyntax declaration && declaration.Modifiers.Any(SyntaxKind.PartialKeyword));
}
