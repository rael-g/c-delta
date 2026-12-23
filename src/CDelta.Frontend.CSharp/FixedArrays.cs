using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace CDelta.Frontend.CSharp;

internal static class FixedArrays
{
    public const int NotConstant = -1;

    public static bool HoldsElements(IFieldSymbol field) =>
        !field.IsStatic && !field.IsConst && field.Type is IArrayTypeSymbol { Rank: 1 };

    public static int LengthOf(IFieldSymbol field, Func<SyntaxTree, SemanticModel> modelOf)
    {
        foreach (SyntaxReference reference in field.OriginalDefinition.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax() is VariableDeclaratorSyntax { Initializer: { } initializer })
            {
                return LengthOf(modelOf(initializer.SyntaxTree).GetOperation(initializer.Value));
            }
        }

        return NotConstant;
    }

    public static SemanticModel ModelOf(CSharpCompilation compilation, SyntaxTree tree) =>
        OwnerOf(compilation, tree)?.GetSemanticModel(tree)
            ?? throw new ArgumentException("no compilation reached holds the tree " + tree.FilePath, nameof(tree));

    private static CSharpCompilation? OwnerOf(CSharpCompilation compilation, SyntaxTree tree) =>
        compilation.ContainsSyntaxTree(tree)
            ? compilation
            : compilation.References.OfType<CompilationReference>()
                .Select(reference => OwnerOf((CSharpCompilation)reference.Compilation, tree))
                .FirstOrDefault(owner => owner is not null);

    public static int LengthOf(IOperation? value)
    {
        switch (value)
        {
            case IConversionOperation conversion:
                return LengthOf(conversion.Operand);
            case IArrayCreationOperation { DimensionSizes: [{ ConstantValue: { HasValue: true, Value: int declared } }] } when declared >= 0:
                return declared;
            case ICollectionExpressionOperation collection when !collection.Elements.Any(element => element is ISpreadOperation):
                return collection.Elements.Length;
            default:
                return NotConstant;
        }
    }

    public static IEnumerable<IOperation> ElementsOf(IOperation value) => value switch
    {
        IConversionOperation conversion => ElementsOf(conversion.Operand),
        IArrayCreationOperation { Initializer: { } initializer } => initializer.ElementValues,
        ICollectionExpressionOperation collection => collection.Elements,
        _ => [],
    };

    public static int LengthOf(IMethodSymbol method, Func<SyntaxTree, SemanticModel> modelOf) =>
        LengthOf(method, modelOf, []);

    public static int LengthOf(ILocalSymbol local, Func<SyntaxTree, SemanticModel> modelOf) =>
        LengthOf(local, modelOf, []);

    private static int LengthOf(IMethodSymbol method, Func<SyntaxTree, SemanticModel> modelOf, HashSet<ISymbol> visiting)
    {
        if (!visiting.Add(method.OriginalDefinition))
        {
            return NotConstant;
        }

        int length = NotConstant;
        bool seen = false;
        foreach (SyntaxReference reference in method.OriginalDefinition.DeclaringSyntaxReferences)
        {
            SyntaxNode declaration = reference.GetSyntax();
            SemanticModel model = modelOf(declaration.SyntaxTree);
            foreach (ExpressionSyntax returned in ReturnedExpressions(declaration))
            {
                int current = LengthOfValue(model.GetOperation(returned), modelOf, visiting);
                if (current == NotConstant || (seen && current != length))
                {
                    visiting.Remove(method.OriginalDefinition);
                    return NotConstant;
                }

                length = current;
                seen = true;
            }
        }

        visiting.Remove(method.OriginalDefinition);
        return length;
    }

    private static int LengthOf(ILocalSymbol local, Func<SyntaxTree, SemanticModel> modelOf, HashSet<ISymbol> visiting)
    {
        foreach (SyntaxReference reference in local.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax() is VariableDeclaratorSyntax { Initializer: { } initializer })
            {
                return LengthOfValue(modelOf(initializer.SyntaxTree).GetOperation(initializer.Value), modelOf, visiting);
            }
        }

        return NotConstant;
    }

    private static int LengthOfValue(IOperation? value, Func<SyntaxTree, SemanticModel> modelOf, HashSet<ISymbol> visiting)
    {
        while (value is IConversionOperation or IParenthesizedOperation)
        {
            value = value is IConversionOperation conversion ? conversion.Operand : ((IParenthesizedOperation)value).Operand;
        }

        return value switch
        {
            ILocalReferenceOperation reference => LengthOf(reference.Local, modelOf, visiting),
            IInvocationOperation invocation => LengthOf(invocation.TargetMethod, modelOf, visiting),
            _ => LengthOf(value),
        };
    }

    private static IEnumerable<ExpressionSyntax> ReturnedExpressions(SyntaxNode declaration)
    {
        (BlockSyntax? body, ArrowExpressionClauseSyntax? expression) = declaration switch
        {
            BaseMethodDeclarationSyntax method => (method.Body, method.ExpressionBody),
            LocalFunctionStatementSyntax local => (local.Body, local.ExpressionBody),
            _ => ((BlockSyntax?)null, (ArrowExpressionClauseSyntax?)null),
        };
        if (expression is not null)
        {
            yield return expression.Expression;
        }

        if (body is null)
        {
            yield break;
        }

        foreach (ReturnStatementSyntax statement in body.DescendantNodes(node => node is not (LocalFunctionStatementSyntax or AnonymousFunctionExpressionSyntax)).OfType<ReturnStatementSyntax>())
        {
            if (statement.Expression is { } returned)
            {
                yield return returned;
            }
        }
    }
}
