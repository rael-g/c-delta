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

    private TypeId? DeclaringOf(INamedTypeSymbol type, bool generic)
    {
        if (type.ContainingType?.OriginalDefinition is not { TypeKind: Microsoft.CodeAnalysis.TypeKind.Struct or Microsoft.CodeAnalysis.TypeKind.Interface or Microsoft.CodeAnalysis.TypeKind.Class } outer
            || !type.Locations.Any(location => location.IsInSource)
            || IsOpaque(outer)
            || IsUnion(outer))
        {
            return null;
        }

        if (outer.TypeKind == Microsoft.CodeAnalysis.TypeKind.Class)
        {
            return builder.StructType(FieldlessOf(outer));
        }

        Location location = outer.Locations[0];
        List<TypeId> arguments = generic ? [.. AllTypeParameters(outer).Select(parameter => builder.ParamType(parameter.Name))] : [];
        return outer.TypeKind == Microsoft.CodeAnalysis.TypeKind.Struct
            ? builder.StructType(StructOf(outer, location), arguments)
            : builder.InterfaceType(InterfaceOf(outer, location), arguments);
    }

    private StringId? NamespaceOf(INamedTypeSymbol type) =>
        type.Locations.Any(location => location.IsInSource) && type.ContainingNamespace is { IsGlobalNamespace: false } space
            ? builder.Module.Intern(space.ToDisplayString())
            : null;

    private static bool IsPartial(INamedTypeSymbol type) =>
        type.DeclaringSyntaxReferences.Any(reference => reference.GetSyntax() is TypeDeclarationSyntax declaration && declaration.Modifiers.Any(SyntaxKind.PartialKeyword));
}
