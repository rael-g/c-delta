using DiagnosticCode = CDelta.Diagnostics.DiagnosticCode;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace CDelta.Frontend.CSharp.Rules.Checks;

internal sealed class TestRule : SubsetRule
{
    private const string TestAttributeName = "CDelta.TestAttribute";
    private const string ResultName = "Result";
    private const string CorelibNamespace = "CDelta";

    public override DiagnosticCode Code => DiagnosticCode.CD0013;

    public override void Register(AnalysisContext context)
    {
        context.RegisterSymbolAction(Check, SymbolKind.Method);
        context.RegisterSyntaxNodeAction(CheckLocalFunction, SyntaxKind.LocalFunctionStatement);
    }

    private static bool IsResult(ITypeSymbol type) =>
        type.Name == ResultName && type.ContainingNamespace.ToDisplayString() == CorelibNamespace;

    private static bool IsTest(ISymbol method) =>
        method.GetAttributes().Any(attribute => attribute.AttributeClass?.ToDisplayString() == TestAttributeName);

    private static bool IsGeneric(IMethodSymbol method)
    {
        for (INamedTypeSymbol? type = method.ContainingType; type is not null; type = type.ContainingType)
        {
            if (type.IsGenericType)
            {
                return true;
            }
        }

        return method.IsGenericMethod;
    }

    private void CheckLocalFunction(SyntaxNodeAnalysisContext context)
    {
        var local = (LocalFunctionStatementSyntax)context.Node;
        if (context.SemanticModel.GetDeclaredSymbol(local) is { } method && IsTest(method))
        {
            Report(context, local.Identifier);
        }
    }

    private void Check(SymbolAnalysisContext context)
    {
        var method = (IMethodSymbol)context.Symbol;
        if (!IsTest(method))
        {
            return;
        }

        if (!method.IsStatic || method.Parameters.Length > 0 || IsGeneric(method) || !(method.ReturnsVoid || IsResult(method.ReturnType)))
        {
            context.ReportDiagnostic(Create(method.Locations[0]));
        }
    }
}
