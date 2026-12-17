using DiagnosticCode = CDelta.Diagnostics.DiagnosticCode;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace CDelta.Frontend.CSharp.Rules.Checks;

internal sealed class ArrayRule : SubsetRule
{
    public override DiagnosticCode Code => DiagnosticCode.CD1019;

    public override void Register(AnalysisContext context)
    {
        context.RegisterSyntaxNodeAction(
            node =>
            {
                if (Allowed(node.SemanticModel, node.Node))
                {
                    return;
                }

                Report(node, node.Node);
            },
            SyntaxKind.ArrayType,
            SyntaxKind.ArrayCreationExpression,
            SyntaxKind.ImplicitArrayCreationExpression);
        context.RegisterSyntaxNodeAction(
            node =>
            {
                ITypeSymbol? target = node.SemanticModel.GetTypeInfo(node.Node).ConvertedType;
                if (target?.TypeKind == TypeKind.Array && !Allowed(node.SemanticModel, node.Node))
                {
                    Report(node, node.Node);
                }
            },
            SyntaxKind.CollectionExpression);
    }

    private static bool ConvertsToSpan(SemanticModel model, ArrayCreationExpressionSyntax creation)
    {
        TypeInfo info = model.GetTypeInfo(creation);
        return creation.Type.RankSpecifiers.Count == 1
            && creation.Type.RankSpecifiers[0].Rank == 1
            && info.ConvertedType is INamedTypeSymbol { Name: "Span" or "ReadOnlySpan", ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true } };
    }

    private static bool InArrayMethod(SyntaxNode node)
    {
        foreach (SyntaxNode ancestor in node.Ancestors())
        {
            if (ancestor is MethodDeclarationSyntax or LocalFunctionStatementSyntax)
            {
                return Syntax.ReturnsArray(ancestor);
            }

            if (ancestor is MemberDeclarationSyntax)
            {
                return false;
            }
        }

        return false;
    }

    private static bool HasConstantLength(SemanticModel model, ExpressionSyntax value) => value switch
    {
        CollectionExpressionSyntax collection => collection.Elements.All(element => element is ExpressionElementSyntax),
        ImplicitArrayCreationExpressionSyntax => true,
        ArrayCreationExpressionSyntax creation => HasConstantLength(model, creation),
        _ => false,
    };

    private static bool HasConstantLength(SemanticModel model, ArrayCreationExpressionSyntax creation)
    {
        if (creation.Type.RankSpecifiers.Count != 1 || creation.Type.RankSpecifiers[0].Rank != 1)
        {
            return false;
        }

        ExpressionSyntax size = creation.Type.RankSpecifiers[0].Sizes[0];
        return size is OmittedArraySizeExpressionSyntax
            ? creation.Initializer is not null
            : model.GetConstantValue(size) is { HasValue: true, Value: int and >= 0 };
    }

    private static bool Allowed(SemanticModel model, SyntaxNode node)
    {
        if (node.Parent is ParameterSyntax parameter && parameter.Modifiers.Any(SyntaxKind.ParamsKeyword))
        {
            return true;
        }

        if (node is ArrayTypeSyntax && node.Parent is ArrayCreationExpressionSyntax)
        {
            return true;
        }

        if (node is ArrayCreationExpressionSyntax creation && ConvertsToSpan(model, creation))
        {
            return true;
        }

        if (node.Parent is StackAllocArrayCreationExpressionSyntax)
        {
            return true;
        }

        if (Syntax.ReturnsArray(node.Parent) && node is ArrayTypeSyntax)
        {
            return true;
        }

        if (node is ArrayTypeSyntax && node.Parent is VariableDeclarationSyntax { Parent: LocalDeclarationStatementSyntax } && InArrayMethod(node))
        {
            return true;
        }

        if (node is not ArrayTypeSyntax && InArrayMethod(node))
        {
            return true;
        }

        if (Syntax.InAttributeClass(model, node))
        {
            return true;
        }

        foreach (SyntaxNode ancestor in node.Ancestors())
        {
            if (ancestor is AttributeSyntax)
            {
                return true;
            }

            if (ancestor is FieldDeclarationSyntax field)
            {
                if (Syntax.Has(field, SyntaxKind.StaticKeyword))
                {
                    return Syntax.Has(field, SyntaxKind.ReadOnlyKeyword)
                        && field.Declaration.Variables.All(v => v.Initializer is not null);
                }

                return !Syntax.Has(field, SyntaxKind.ConstKeyword)
                    && field.Declaration.Variables.All(v => v.Initializer is not null && HasConstantLength(model, v.Initializer.Value));
            }

            if (ancestor is MemberDeclarationSyntax or StatementSyntax)
            {
                return false;
            }
        }

        return false;
    }
}
