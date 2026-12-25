using DiagnosticCode = CDelta.Diagnostics.DiagnosticCode;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace CDelta.Frontend.CSharp.Rules.Checks;

internal sealed class CTableImplementationRule : SubsetRule
{
    private const string TableAttribute = "CDelta.CTableAttribute";
    private const string OfMethod = "Of";
    private const int TableArguments = 3;
    private const int BridgeArgument = 2;

    public override DiagnosticCode Code => DiagnosticCode.CD1000;

    public override void Register(AnalysisContext context) =>
        context.RegisterOperationAction(Check, OperationKind.Invocation, OperationKind.MethodReference);

    private static bool LacksImplementation(ITypeSymbol contract) =>
        contract.OriginalDefinition.GetAttributes().Any(attribute =>
            attribute.AttributeClass?.ToDisplayString() == TableAttribute
            && attribute.ConstructorArguments.Length == TableArguments
            && attribute.ConstructorArguments[BridgeArgument].Value is INamedTypeSymbol bridge
            && !bridge.GetMembers(OfMethod).Any(member => member is IMethodSymbol { IsStatic: true, TypeParameters.Length: 1 }));

    private void Check(OperationAnalysisContext context)
    {
        IMethodSymbol method = context.Operation is IInvocationOperation invocation ? invocation.TargetMethod : ((IMethodReferenceOperation)context.Operation).Method;
        if (method is { Name: OfMethod, ContainingType: { Name: "Interface", Arity: 1, ContainingNamespace.Name: "CDelta" } maker }
            && LacksImplementation(maker.TypeArguments[0]))
        {
            Report(context, context.Operation, method.ToDisplayString() + " of a table projected with no implementation");
        }
    }
}
