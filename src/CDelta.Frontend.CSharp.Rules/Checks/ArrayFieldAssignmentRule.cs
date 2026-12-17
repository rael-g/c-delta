using DiagnosticCode = CDelta.Diagnostics.DiagnosticCode;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace CDelta.Frontend.CSharp.Rules.Checks;

internal sealed class ArrayFieldAssignmentRule : SubsetRule
{
    public override DiagnosticCode Code => DiagnosticCode.CD2014;

    public override void Register(AnalysisContext context)
    {
        context.RegisterOperationAction(
            operation =>
            {
                if (operation.Operation is IAssignmentOperation assignment && IsArrayField(assignment.Target))
                {
                    Report(operation, assignment);
                }
            },
            OperationKind.SimpleAssignment,
            OperationKind.CompoundAssignment,
            OperationKind.CoalesceAssignment);
        context.RegisterOperationAction(
            operation =>
            {
                var argument = (IArgumentOperation)operation.Operation;
                if (argument.Parameter is { RefKind: RefKind.Ref or RefKind.Out } && IsArrayField(argument.Value))
                {
                    Report(operation, argument);
                }
            },
            OperationKind.Argument);
    }

    private static bool IsArrayField(IOperation operation)
    {
        while (operation is IParenthesizedOperation parenthesized)
        {
            operation = parenthesized.Operand;
        }

        return operation is IFieldReferenceOperation { Field: { IsStatic: false, Type: IArrayTypeSymbol, ContainingType.TypeKind: TypeKind.Struct } };
    }
}
