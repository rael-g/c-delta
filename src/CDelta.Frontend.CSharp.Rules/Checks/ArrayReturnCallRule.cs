using DiagnosticCode = CDelta.Diagnostics.DiagnosticCode;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace CDelta.Frontend.CSharp.Rules.Checks;

internal sealed class ArrayReturnCallRule : SubsetRule
{
    public override DiagnosticCode Code => DiagnosticCode.CD4020;

    public override void Register(AnalysisContext context) =>
        context.RegisterOperationAction(
            operation =>
            {
                var invocation = (IInvocationOperation)operation.Operation;
                if (invocation.TargetMethod.ReturnType is IArrayTypeSymbol && !RunsAtCompileTime(invocation.Syntax))
                {
                    Report(operation, invocation);
                }
            },
            OperationKind.Invocation);

    private static bool RunsAtCompileTime(SyntaxNode call)
    {
        foreach (SyntaxNode ancestor in call.Ancestors())
        {
            if (ancestor is FieldDeclarationSyntax field)
            {
                return Syntax.Has(field, SyntaxKind.StaticKeyword) && Syntax.Has(field, SyntaxKind.ReadOnlyKeyword);
            }

            if (ancestor is MethodDeclarationSyntax or LocalFunctionStatementSyntax)
            {
                return Syntax.ReturnsArray(ancestor);
            }

            if (ancestor is MemberDeclarationSyntax)
            {
                return false;
            }
        }

        return false;
    }
}
