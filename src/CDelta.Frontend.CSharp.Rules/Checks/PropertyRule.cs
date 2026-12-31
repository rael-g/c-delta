using DiagnosticCode = CDelta.Diagnostics.DiagnosticCode;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace CDelta.Frontend.CSharp.Rules.Checks;

internal sealed class PropertyRule : SubsetRule
{
    private const string ResultName = "Result";
    private const string ResultNamespace = "CDelta";

    public override DiagnosticCode Code => DiagnosticCode.CD1004;

    public override void Register(AnalysisContext context) =>
        context.RegisterSyntaxNodeAction(
            node =>
            {
                var declaration = (PropertyDeclarationSyntax)node.Node;
                if (node.SemanticModel.GetDeclaredSymbol(declaration, node.CancellationToken) is IPropertySymbol property && IsResult(property.Type))
                {
                    Report(node, declaration);
                }
            },
            SyntaxKind.PropertyDeclaration);

    private static bool IsResult(ITypeSymbol type) =>
        type is INamedTypeSymbol { Name: ResultName, ContainingNamespace: { Name: ResultNamespace, ContainingNamespace.IsGlobalNamespace: true } };
}
