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

    public override void Register(AnalysisContext context)
    {
        context.RegisterOperationAction(Check, OperationKind.Invocation);
        context.RegisterOperationAction(CheckSetter, OperationKind.PropertyReference);
    }

    private static bool Panics(ISymbol method) =>
        method.GetAttributes().Any(attribute => attribute.AttributeClass?.ToDisplayString() == AttributeName);

    private static bool Denied(OperationAnalysisContext context) =>
        context.Options.AnalyzerConfigOptionsProvider.GlobalOptions.TryGetValue(Property, out string? value) && value == Deny;

    private static bool IsWritten(IOperation operation)
    {
        IOperation part = operation;
        while (part.Parent is ITupleOperation or IConversionOperation)
        {
            part = part.Parent;
        }

        return part.Parent switch
        {
            IAssignmentOperation assignment => assignment.Target == part,
            IIncrementOrDecrementOperation => true,
            _ => false,
        };
    }

    private void Check(OperationAnalysisContext context)
    {
        var invocation = (IInvocationOperation)context.Operation;
        if (Denied(context) && Panics(invocation.TargetMethod.OriginalDefinition) && !Panics(context.ContainingSymbol))
        {
            Report(context, invocation);
        }
    }

    private void CheckSetter(OperationAnalysisContext context)
    {
        var reference = (IPropertyReferenceOperation)context.Operation;
        if (Denied(context) && reference.Property.OriginalDefinition.SetMethod is { } setter && Panics(setter) && IsWritten(reference)
            && !Panics(context.ContainingSymbol))
        {
            Report(context, reference);
        }
    }
}
