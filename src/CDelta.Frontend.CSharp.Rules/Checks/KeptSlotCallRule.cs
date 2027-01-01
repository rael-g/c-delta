using DiagnosticCode = CDelta.Diagnostics.DiagnosticCode;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace CDelta.Frontend.CSharp.Rules.Checks;

internal sealed class KeptSlotCallRule : SubsetRule
{
    private const string TableAttribute = "CDelta.CTableAttribute";

    public override DiagnosticCode Code => DiagnosticCode.CD2017;

    public override void Register(AnalysisContext context) =>
        context.RegisterOperationAction(
            operation =>
            {
                var invocation = (IInvocationOperation)operation.Operation;
                if (invocation.TargetMethod.ContainingType is { TypeKind: Microsoft.CodeAnalysis.TypeKind.Interface } contract
                    && IsTable(contract)
                    && SymbolEqualityComparer.Default.Equals(invocation.Instance?.Type, contract)
                    && invocation.TargetMethod.Parameters.Any(parameter => parameter.Type.TypeKind == Microsoft.CodeAnalysis.TypeKind.Delegate && CapturingEscapeRule.IsStored(parameter)))
                {
                    Report(operation, invocation);
                }
            },
            OperationKind.Invocation);

    private static bool IsTable(INamedTypeSymbol contract) =>
        contract.OriginalDefinition.GetAttributes().Any(attribute => attribute.AttributeClass?.ToDisplayString() == TableAttribute);
}
