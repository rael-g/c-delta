using DiagnosticCode = CDelta.Diagnostics.DiagnosticCode;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace CDelta.Frontend.CSharp.Rules.Checks;

internal sealed class TestRule : SubsetRule
{
    private const string TestAttributeName = "CDelta.TestAttribute";
    private const string ResultName = "Result";
    private const string CorelibNamespace = "CDelta";

    public override DiagnosticCode Code => DiagnosticCode.CD0013;

    public override void Register(AnalysisContext context) =>
        context.RegisterSymbolAction(Check, SymbolKind.Method);

    private static bool IsResult(ITypeSymbol type) =>
        type.Name == ResultName && type.ContainingNamespace.ToDisplayString() == CorelibNamespace;

    private void Check(SymbolAnalysisContext context)
    {
        var method = (IMethodSymbol)context.Symbol;
        if (!method.GetAttributes().Any(attribute => attribute.AttributeClass?.ToDisplayString() == TestAttributeName))
        {
            return;
        }

        if (!method.IsStatic || method.Parameters.Length > 0 || !(method.ReturnsVoid || IsResult(method.ReturnType)))
        {
            context.ReportDiagnostic(Create(method.Locations[0]));
        }
    }
}
