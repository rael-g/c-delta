using DiagnosticCode = CDelta.Diagnostics.DiagnosticCode;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace CDelta.Frontend.CSharp.Rules.Checks;

internal sealed class CTableBaseRule : SubsetRule
{
    private const string TableAttribute = "CDelta.CTableAttribute";
    private const int ContextForm = 1;
    private const int TableArguments = 3;

    public override DiagnosticCode Code => DiagnosticCode.CD6021;

    public override void Register(AnalysisContext context) =>
        context.RegisterSymbolAction(Check, SymbolKind.NamedType);

    private static bool CarriesTable(INamedTypeSymbol contract) =>
        contract.OriginalDefinition.GetAttributes().Any(attribute => attribute.AttributeClass?.ToDisplayString() == TableAttribute
            && attribute.ConstructorArguments.Length == TableArguments && attribute.ConstructorArguments[1].Value is int form && form != ContextForm);

    private void Check(SymbolAnalysisContext context)
    {
        if (context.Symbol is INamedTypeSymbol { TypeKind: Microsoft.CodeAnalysis.TypeKind.Interface } type && type.Interfaces.Any(CarriesTable))
        {
            context.ReportDiagnostic(Create(type.Locations[0]));
        }
    }
}
