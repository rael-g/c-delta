using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using DiagnosticCode = CDelta.Diagnostics.DiagnosticCode;

namespace CDelta.Frontend.CSharp.Rules.Checks;

internal sealed class ComptimeParameterRule : SubsetRule
{
    private const string ComptimeAttribute = "CDelta.ComptimeAttribute";
    private const string ExportAttribute = "CDelta.ExportAttribute";
    private const string UnionAttribute = "CDelta.UnionAttribute";

    public override DiagnosticCode Code => DiagnosticCode.CD4012;

    public override void Register(AnalysisContext context)
    {
        context.RegisterSymbolAction(
            symbol =>
            {
                var method = (IMethodSymbol)symbol.Symbol;
                bool exported = Has(method, ExportAttribute);
                foreach (IParameterSymbol parameter in method.Parameters.Where(IsComptime))
                {
                    if (exported || parameter.RefKind != RefKind.None)
                    {
                        symbol.ReportDiagnostic(Microsoft.CodeAnalysis.Diagnostic.Create(Descriptors.For(Code), parameter.Locations[0]));
                    }
                }
            },
            SymbolKind.Method);
        context.RegisterOperationAction(
            operation =>
            {
                IOperation? target = operation.Operation switch
                {
                    ISimpleAssignmentOperation assignment => assignment.Target,
                    ICompoundAssignmentOperation compound => compound.Target,
                    ICoalesceAssignmentOperation coalesce => coalesce.Target,
                    IIncrementOrDecrementOperation step => step.Target,
                    IArgumentOperation { Parameter.RefKind: RefKind.Ref or RefKind.Out } argument => argument.Value,
                    IAddressOfOperation address => address.Reference,
                    _ => null,
                };
                if (target is IParameterReferenceOperation reference && IsComptime(reference.Parameter))
                {
                    operation.ReportDiagnostic(Microsoft.CodeAnalysis.Diagnostic.Create(Descriptors.For(Code), operation.Operation.Syntax.GetLocation()));
                }
            },
            OperationKind.SimpleAssignment,
            OperationKind.CompoundAssignment,
            OperationKind.CoalesceAssignment,
            OperationKind.Increment,
            OperationKind.Decrement,
            OperationKind.Argument,
            OperationKind.AddressOf);
        context.RegisterOperationAction(
            operation =>
            {
                var reference = (IMethodReferenceOperation)operation.Operation;
                if (reference.Method.Parameters.Any(IsComptime))
                {
                    operation.ReportDiagnostic(Microsoft.CodeAnalysis.Diagnostic.Create(Descriptors.For(Code), reference.Syntax.GetLocation()));
                }
            },
            OperationKind.MethodReference);
        context.RegisterOperationAction(
            operation =>
            {
                var invocation = (IInvocationOperation)operation.Operation;
                if (invocation.TargetMethod is { Name: "Of", ContainingType: { Name: "Interface", Arity: 1, ContainingNamespace.Name: "CDelta" } maker }
                    && maker.TypeArguments[0] is INamedTypeSymbol contract
                    && !Has(contract, UnionAttribute)
                    && contract.AllInterfaces.Add(contract).SelectMany(item => item.GetMembers().OfType<IMethodSymbol>()).Any(method => method.Parameters.Any(IsComptime)))
                {
                    operation.ReportDiagnostic(Microsoft.CodeAnalysis.Diagnostic.Create(Descriptors.For(Code), invocation.Syntax.GetLocation()));
                }
            },
            OperationKind.Invocation);
    }

    private static bool IsComptime(IParameterSymbol parameter) => Has(parameter, ComptimeAttribute);

    private static bool Has(ISymbol symbol, string attribute) =>
        symbol.GetAttributes().Any(item => item.AttributeClass?.ToDisplayString() == attribute);
}
