using DiagnosticCode = CDelta.Diagnostics.DiagnosticCode;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace CDelta.Frontend.CSharp.Rules.Checks;

internal sealed class CTableLayoutRule : SubsetRule
{
    private const string TableAttribute = "CDelta.CTableAttribute";
    private const string StructLayoutAttribute = "System.Runtime.InteropServices.StructLayoutAttribute";
    private const int ExplicitLayout = 2;
    private const int ContextForm = 1;
    private const int TableArguments = 3;

    public override DiagnosticCode Code => DiagnosticCode.CD6020;

    public override void Register(AnalysisContext context) =>
        context.RegisterSymbolAction(Check, SymbolKind.NamedType);

    private static bool IsExplicit(INamedTypeSymbol type) =>
        type.GetAttributes().Any(attribute => attribute.AttributeClass?.ToDisplayString() == StructLayoutAttribute
            && attribute.ConstructorArguments.Length > 0 && attribute.ConstructorArguments[0].Value is int kind && kind == ExplicitLayout);

    private static bool CarriesTable(INamedTypeSymbol contract) =>
        contract.OriginalDefinition.GetAttributes().Any(attribute => attribute.AttributeClass?.ToDisplayString() == TableAttribute
            && attribute.ConstructorArguments.Length == TableArguments && attribute.ConstructorArguments[1].Value is int form && form != ContextForm);

    private void Check(SymbolAnalysisContext context)
    {
        if (context.Symbol is not INamedTypeSymbol { TypeKind: Microsoft.CodeAnalysis.TypeKind.Struct } type
            || !IsExplicit(type)
            || !type.AllInterfaces.Any(CarriesTable))
        {
            return;
        }

        context.ReportDiagnostic(Create(type.Locations[0]));
    }
}
