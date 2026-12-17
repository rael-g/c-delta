using DiagnosticCode = CDelta.Diagnostics.DiagnosticCode;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace CDelta.Frontend.CSharp.Rules.Checks;

internal sealed class ReadOnlyArrayFieldRule : SubsetRule
{
    public override DiagnosticCode Code => DiagnosticCode.CD2015;

    public override void Register(AnalysisContext context)
    {
        context.RegisterOperationAction(
            operation =>
            {
                var element = (IArrayElementReferenceOperation)operation.Operation;
                if (IsReadOnlyArrayField(element.ArrayReference, operation.ContainingSymbol) && IsWritten(element))
                {
                    Report(operation, element);
                }
            },
            OperationKind.ArrayElementReference);
        context.RegisterOperationAction(
            operation =>
            {
                var conversion = (IConversionOperation)operation.Operation;
                if (conversion.Type is INamedTypeSymbol { Name: "Span" } && IsReadOnlyArrayField(conversion.Operand, operation.ContainingSymbol))
                {
                    Report(operation, conversion);
                }
            },
            OperationKind.Conversion);
    }

    private static bool IsReadOnlyArrayField(IOperation operation, ISymbol containing)
    {
        while (operation is IParenthesizedOperation parenthesized)
        {
            operation = parenthesized.Operand;
        }

        return operation is IFieldReferenceOperation { Field: { IsStatic: false, Type: IArrayTypeSymbol, ContainingType.TypeKind: TypeKind.Struct } } field
            && ReadOnlyReceiverRule.IsCopied(field, containing);
    }

    private static bool IsWritten(IOperation element) => element.Parent switch
    {
        IAssignmentOperation assignment => assignment.Target == element,
        IIncrementOrDecrementOperation step => step.Target == element,
        IArgumentOperation argument => argument.Parameter is { RefKind: RefKind.Ref or RefKind.Out },
        IVariableInitializerOperation { Parent: IVariableDeclaratorOperation declarator } => declarator.Symbol.RefKind == RefKind.Ref,
        _ => false,
    };
}
