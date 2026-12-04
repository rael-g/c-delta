using DiagnosticCode = CDelta.Diagnostics.DiagnosticCode;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace CDelta.Frontend.CSharp.Rules.Checks;

internal sealed class AllocationPanicRule : SubsetRule
{
    private const string AttributeName = "CDelta.AllocationPanicAttribute";
    private const string Property = "build_property.AllocationPanics";
    private const string Deny = "Deny";

    public override DiagnosticCode Code => DiagnosticCode.CD2011;

    public override void Register(AnalysisContext context) =>
        context.RegisterOperationAction(Check, OperationKind.Invocation);

    private static bool Panics(ISymbol method) =>
        method.GetAttributes().Any(attribute => attribute.AttributeClass?.ToDisplayString() == AttributeName);

    private void Check(OperationAnalysisContext context)
    {
        if (!context.Options.AnalyzerConfigOptionsProvider.GlobalOptions.TryGetValue(Property, out string? value) || value != Deny)
        {
            return;
        }

        var invocation = (IInvocationOperation)context.Operation;
        if (Panics(invocation.TargetMethod.OriginalDefinition) && !Panics(context.ContainingSymbol))
        {
            Report(context, invocation);
        }
    }
}
