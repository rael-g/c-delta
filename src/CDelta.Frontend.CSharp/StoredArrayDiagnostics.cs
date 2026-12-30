using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CDelta.Frontend.CSharp;

public static class StoredArrayDiagnostics
{
    private const string InitializersNeedConstructor = "CS8983";
    private const string ManagedAddress = "CS8500";
    private const string NeverAssigned = "CS0649";

    public static bool Reports(CSharpCompilation compilation, Diagnostic diagnostic)
    {
        if (diagnostic.Location.SourceTree is not { } tree)
        {
            return true;
        }

        return diagnostic.Id switch
        {
            InitializersNeedConstructor => !OnlyStoredArrayInitializers(compilation, tree, diagnostic),
            ManagedAddress => !OnlyStoredArrayTypes(compilation, tree, diagnostic),
            NeverAssigned => !IsStoredArrayField(compilation, tree, diagnostic),
            _ => true,
        };
    }

    private static bool OnlyStoredArrayInitializers(CSharpCompilation compilation, SyntaxTree tree, Diagnostic diagnostic)
    {
        SemanticModel model = compilation.GetSemanticModel(tree);
        if (tree.GetRoot().FindNode(diagnostic.Location.SourceSpan).FirstAncestorOrSelf<StructDeclarationSyntax>() is not { } declaration
            || model.GetDeclaredSymbol(declaration) is not INamedTypeSymbol type)
        {
            return false;
        }

        foreach (IFieldSymbol field in type.GetMembers().OfType<IFieldSymbol>())
        {
            if (field.IsStatic || field.IsConst || field.IsImplicitlyDeclared)
            {
                continue;
            }

            foreach (SyntaxReference reference in field.DeclaringSyntaxReferences)
            {
                if (reference.GetSyntax() is VariableDeclaratorSyntax { Initializer: not null }
                    && !(FixedArrays.HoldsElements(field) && FixedArrays.LengthOf(field, syntaxTree => FixedArrays.ModelOf(compilation, syntaxTree)) != FixedArrays.NotConstant))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static bool IsStoredArrayField(CSharpCompilation compilation, SyntaxTree tree, Diagnostic diagnostic)
    {
        SemanticModel model = compilation.GetSemanticModel(tree);
        if (tree.GetRoot().FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true).FirstAncestorOrSelf<VariableDeclaratorSyntax>() is not { } declarator
            || model.GetDeclaredSymbol(declarator) is not IFieldSymbol field)
        {
            return false;
        }

        if (declarator.Initializer is null)
        {
            return IsStoredArrayStruct(field.Type, compilation, unmanagedElements: false);
        }

        return FixedArrays.HoldsElements(field)
            && FixedArrays.LengthOf(field, syntaxTree => FixedArrays.ModelOf(compilation, syntaxTree)) != FixedArrays.NotConstant;
    }

    private static bool OnlyStoredArrayTypes(CSharpCompilation compilation, SyntaxTree tree, Diagnostic diagnostic)
    {
        SemanticModel model = compilation.GetSemanticModel(tree);
        SyntaxNode node = tree.GetRoot().FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true);
        bool stored = false;
        foreach (ITypeSymbol type in TypesAt(model, node))
        {
            if (type.IsUnmanagedType)
            {
                continue;
            }

            if (!IsStoredArrayStruct(type, compilation))
            {
                return false;
            }

            stored = true;
        }

        return stored;
    }

    private static IEnumerable<ITypeSymbol> TypesAt(SemanticModel model, SyntaxNode node)
    {
        SyntaxNode subject = node switch
        {
            CastExpressionSyntax cast => cast.Type,
            PrefixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.AddressOfExpression } address => address.Operand,
            SizeOfExpressionSyntax sizeOf => sizeOf.Type,
            _ => node,
        };
        foreach (ITypeSymbol type in Reached(model.GetTypeInfo(subject).Type))
        {
            yield return type;
        }

        for (SyntaxNode receiver = subject; receiver is MemberAccessExpressionSyntax access; receiver = access.Expression)
        {
            foreach (ITypeSymbol type in Reached(model.GetTypeInfo(access.Expression).Type))
            {
                yield return type;
            }
        }

        ISymbol? symbol = model.GetSymbolInfo(subject).Symbol ?? model.GetDeclaredSymbol(subject);
        ITypeSymbol? declared = symbol switch
        {
            ILocalSymbol local => local.Type,
            IParameterSymbol parameter => parameter.Type,
            IFieldSymbol field => field.Type,
            IMethodSymbol method => method.ReturnType,
            IPropertySymbol property => property.Type,
            _ => null,
        };
        foreach (ITypeSymbol type in Reached(declared))
        {
            yield return type;
        }

        if (node.FirstAncestorOrSelf<VariableDeclaratorSyntax>()?.Parent is VariableDeclarationSyntax { Parent: FixedStatementSyntax } pinned)
        {
            foreach (ITypeSymbol type in Reached(model.GetTypeInfo(pinned.Type).Type))
            {
                yield return type;
            }
        }
    }

    private static IEnumerable<ITypeSymbol> Reached(ITypeSymbol? type)
    {
        while (type is IPointerTypeSymbol pointer)
        {
            type = pointer.PointedAtType;
        }

        if (type is IFunctionPointerTypeSymbol function)
        {
            foreach (ITypeSymbol parameter in function.Signature.Parameters.Select(p => p.Type).Append(function.Signature.ReturnType))
            {
                foreach (ITypeSymbol reached in Reached(parameter))
                {
                    yield return reached;
                }
            }
        }
        else if (type is not null)
        {
            yield return type;
        }
    }

    private static bool IsStoredArrayStruct(ITypeSymbol type, CSharpCompilation compilation, bool unmanagedElements = true)
    {
        if (type is not INamedTypeSymbol { TypeKind: TypeKind.Struct } named)
        {
            return false;
        }

        bool stored = false;
        foreach (IFieldSymbol field in named.GetMembers().OfType<IFieldSymbol>())
        {
            if (field.IsStatic || field.IsConst)
            {
                continue;
            }

            if (field.Type.IsUnmanagedType)
            {
                continue;
            }

            bool storedField = field.Type switch
            {
                IArrayTypeSymbol { Rank: 1 } array => FixedArrays.HoldsElements(field)
                    && FixedArrays.LengthOf(field, syntaxTree => FixedArrays.ModelOf(compilation, syntaxTree)) != FixedArrays.NotConstant
                    && (!unmanagedElements || array.ElementType.IsUnmanagedType || IsStoredArrayStruct(array.ElementType, compilation)),
                INamedTypeSymbol { TypeKind: TypeKind.Struct } inner => IsStoredArrayStruct(inner, compilation, unmanagedElements),
                _ => false,
            };
            if (!storedField)
            {
                return false;
            }

            stored = true;
        }

        return stored;
    }
}
