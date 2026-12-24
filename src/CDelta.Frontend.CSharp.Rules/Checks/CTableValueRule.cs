using DiagnosticCode = CDelta.Diagnostics.DiagnosticCode;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace CDelta.Frontend.CSharp.Rules.Checks;

internal sealed class CTableValueRule : SubsetRule
{
    private const string TableAttribute = "CDelta.CTableAttribute";
    private const string ValueAttribute = "CDelta.CTableValueAttribute";
    private const int SelfForm = 0;
    private const int ObjectForm = 2;
    private const int TableArguments = 3;

    public override DiagnosticCode Code => DiagnosticCode.CD6024;

    public override void Register(AnalysisContext context) =>
        context.RegisterOperationAction(Check, OperationKind.Invocation, OperationKind.MethodReference);

    private static bool IsMarked(ITypeParameterSymbol parameter) =>
        parameter.OriginalDefinition.GetAttributes().Any(attribute => attribute.AttributeClass?.ToDisplayString() == ValueAttribute);

    private static bool Accepts(ITypeSymbol argument) => argument switch
    {
        ITypeParameterSymbol parameter => IsMarked(parameter),
        INamedTypeSymbol { TypeKind: Microsoft.CodeAnalysis.TypeKind.Interface } contract => contract.OriginalDefinition.GetAttributes().Any(attribute =>
            attribute.AttributeClass?.ToDisplayString() == TableAttribute
            && attribute.ConstructorArguments.Length == TableArguments
            && attribute.ConstructorArguments[1].Value is SelfForm or ObjectForm),
        _ => false,
    };

    private void Check(OperationAnalysisContext context)
    {
        IMethodSymbol method = context.Operation is IInvocationOperation invocation ? invocation.TargetMethod : ((IMethodReferenceOperation)context.Operation).Method;
        for (int i = 0; i < method.TypeArguments.Length; i++)
        {
            if (IsMarked(method.TypeParameters[i]) && !Accepts(method.TypeArguments[i]))
            {
                Report(context, context.Operation, method.TypeArguments[i].ToDisplayString());
            }
        }
    }
}
