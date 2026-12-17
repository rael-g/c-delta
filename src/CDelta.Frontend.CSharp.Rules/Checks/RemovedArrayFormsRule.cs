using DiagnosticCode = CDelta.Diagnostics.DiagnosticCode;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace CDelta.Frontend.CSharp.Rules.Checks;

internal sealed class RemovedArrayFormsRule : SubsetRule
{
    private const string InlineArrayType = "System.Runtime.CompilerServices.InlineArrayAttribute";

    public override DiagnosticCode Code => DiagnosticCode.CD1000;

    public override void Register(AnalysisContext context)
    {
        context.RegisterSyntaxNodeAction(
            node =>
            {
                if (Syntax.Has(node.Node, SyntaxKind.FixedKeyword))
                {
                    Report(node, node.Node, "fixed buffer");
                }
            },
            SyntaxKind.FieldDeclaration);
        context.RegisterSyntaxNodeAction(
            node =>
            {
                if (node.SemanticModel.GetSymbolInfo(node.Node).Symbol is IMethodSymbol { ContainingType: { } type } && type.ToDisplayString() == InlineArrayType)
                {
                    Report(node, node.Node, "inline array");
                }
            },
            SyntaxKind.Attribute);
    }
}
