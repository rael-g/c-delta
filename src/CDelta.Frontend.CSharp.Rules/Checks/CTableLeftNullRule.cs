using DiagnosticCode = CDelta.Diagnostics.DiagnosticCode;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace CDelta.Frontend.CSharp.Rules.Checks;

internal sealed class CTableLeftNullRule : SubsetRule
{
    private const string TableAttribute = "CDelta.CTableAttribute";
    private const string LeftNullArgument = "LeftNull";

    public override DiagnosticCode Code => DiagnosticCode.CD6026;

    public override void Register(AnalysisContext context) =>
        context.RegisterSymbolAction(Check, SymbolKind.NamedType);

    private static IEnumerable<string> LeftNullOf(INamedTypeSymbol contract) =>
        contract.OriginalDefinition.GetAttributes()
            .Where(attribute => attribute.AttributeClass?.ToDisplayString() == TableAttribute)
            .SelectMany(attribute => attribute.NamedArguments)
            .Where(argument => argument.Key == LeftNullArgument && argument.Value is { Kind: TypedConstantKind.Array, IsNull: false })
            .SelectMany(argument => argument.Value.Values)
            .Select(name => name.Value as string)
            .OfType<string>();

    private void Check(SymbolAnalysisContext context)
    {
        if (context.Symbol is not INamedTypeSymbol { TypeKind: Microsoft.CodeAnalysis.TypeKind.Struct } type)
        {
            return;
        }

        foreach (INamedTypeSymbol contract in type.AllInterfaces)
        {
            foreach (IMethodSymbol member in LeftNullOf(contract).SelectMany(name => contract.GetMembers(name)).OfType<IMethodSymbol>())
            {
                if (type.FindImplementationForInterfaceMember(member) is IMethodSymbol implementation
                    && SymbolEqualityComparer.Default.Equals(implementation.ContainingType, type))
                {
                    context.ReportDiagnostic(Create(implementation.Locations[0]));
                }
            }
        }
    }
}
