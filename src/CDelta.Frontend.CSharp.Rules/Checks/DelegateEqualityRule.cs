using DiagnosticCode = CDelta.Diagnostics.DiagnosticCode;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace CDelta.Frontend.CSharp.Rules.Checks;

internal sealed class DelegateEqualityRule : SubsetRule
{
    private const string EqualityConstruct = "equality of two delegates";

    public override DiagnosticCode Code => DiagnosticCode.CD1000;

    public override void Register(AnalysisContext context) =>
        context.RegisterOperationAction(
            operation =>
            {
                var binary = (IBinaryOperation)operation.Operation;
                if (binary.OperatorKind is BinaryOperatorKind.Equals or BinaryOperatorKind.NotEquals
                    && IsDelegate(binary.LeftOperand) && IsDelegate(binary.RightOperand))
                {
                    Report(operation, binary, EqualityConstruct);
                }
            },
            OperationKind.Binary);

    private static bool IsDelegate(IOperation operation) =>
        operation.ConstantValue is not { HasValue: true, Value: null }
        && (operation is IConversionOperation { IsImplicit: true, Operand: { Type.TypeKind: TypeKind.Delegate } inner } ? IsDelegate(inner) : operation.Type?.TypeKind == TypeKind.Delegate);
}
