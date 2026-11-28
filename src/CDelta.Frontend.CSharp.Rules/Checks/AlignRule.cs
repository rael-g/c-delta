using DiagnosticCode = CDelta.Diagnostics.DiagnosticCode;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace CDelta.Frontend.CSharp.Rules.Checks;

internal sealed class AlignRule : SubsetRule
{
    private const string AlignAttributeName = "CDelta.AlignAttribute";
    private const string FieldOffsetAttributeName = "System.Runtime.InteropServices.FieldOffsetAttribute";

    public override DiagnosticCode Code => DiagnosticCode.CD6014;

    public override void Register(AnalysisContext context) =>
        context.RegisterSymbolAction(Check, SymbolKind.NamedType, SymbolKind.Field);

    private static bool IsPowerOfTwo(int value) => value > 0 && (value & (value - 1)) == 0;

    private void Check(SymbolAnalysisContext context)
    {
        ISymbol symbol = context.Symbol;
        AttributeData? align = symbol.GetAttributes().FirstOrDefault(attribute => attribute.AttributeClass?.ToDisplayString() == AlignAttributeName);
        if (align is null || align.ConstructorArguments.Length != 1 || align.ConstructorArguments[0].Value is not int bytes)
        {
            return;
        }

        bool offsetFits = true;
        if (symbol is IFieldSymbol field)
        {
            AttributeData? offset = field.GetAttributes().FirstOrDefault(attribute => attribute.AttributeClass?.ToDisplayString() == FieldOffsetAttributeName);
            offsetFits = offset is null || !IsPowerOfTwo(bytes) || offset.ConstructorArguments.Length != 1 || offset.ConstructorArguments[0].Value is not int position || position % bytes == 0;
        }

        if (!IsPowerOfTwo(bytes) || !offsetFits)
        {
            Location location = align.ApplicationSyntaxReference?.GetSyntax().GetLocation() ?? symbol.Locations[0];
            context.ReportDiagnostic(Create(location));
        }
    }
}
