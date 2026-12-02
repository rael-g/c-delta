using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using DiagnosticCode = CDelta.Diagnostics.DiagnosticCode;

namespace CDelta.Frontend.CSharp.Rules.Checks;

internal sealed class ComptimeCaptureRule : SubsetRule
{
    private const string ComptimeAttribute = "CDelta.ComptimeAttribute";

    public override DiagnosticCode Code => DiagnosticCode.CD4013;

    public override void Register(AnalysisContext context) =>
        context.RegisterOperationAction(
            operation =>
            {
                var invocation = (IInvocationOperation)operation.Operation;
                if (invocation.TargetMethod is not { Name: "Comptime", ContainingType: { Name: "Intrinsics", ContainingNamespace.Name: "CDelta" } })
                {
                    return;
                }

                if (invocation.Arguments[0].Value is not IDelegateCreationOperation { Target: IAnonymousFunctionOperation lambda })
                {
                    operation.ReportDiagnostic(Microsoft.CodeAnalysis.Diagnostic.Create(Descriptors.For(Code), invocation.Syntax.GetLocation()));
                    return;
                }

                foreach (IOperation inner in lambda.Body.Descendants())
                {
                    bool captured = inner switch
                    {
                        ILocalReferenceOperation { Local.IsConst: false } local => !DeclaredIn(local.Local, lambda),
                        IParameterReferenceOperation parameter => !DeclaredIn(parameter.Parameter, lambda)
                            && !parameter.Parameter.GetAttributes().Any(item => item.AttributeClass?.ToDisplayString() == ComptimeAttribute),
                        IInstanceReferenceOperation { Parent: IFieldReferenceOperation or IInvocationOperation or IPropertyReferenceOperation } => true,
                        _ => false,
                    };
                    if (captured)
                    {
                        operation.ReportDiagnostic(Microsoft.CodeAnalysis.Diagnostic.Create(Descriptors.For(Code), inner.Syntax.GetLocation()));
                    }
                }
            },
            OperationKind.Invocation);

    private static bool DeclaredIn(ISymbol symbol, IAnonymousFunctionOperation lambda) =>
        symbol.DeclaringSyntaxReferences.Any(reference => reference.SyntaxTree == lambda.Syntax.SyntaxTree && lambda.Syntax.Span.Contains(reference.Span));
}
