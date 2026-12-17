using Microsoft.CodeAnalysis;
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
}
