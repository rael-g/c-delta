using CDelta.Diagnostics;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CDelta.Frontend.CSharp;

public sealed partial class CSharpFrontend
{
    public IReadOnlyList<string> EmbeddedFiles(string packageDirectory)
    {
        var files = new SortedSet<string>(StringComparer.Ordinal);
        foreach (SyntaxTree tree in _compilation.SyntaxTrees)
        {
            SemanticModel model = _compilation.GetSemanticModel(tree);
            foreach (InvocationExpressionSyntax invocation in tree.GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                if (model.GetSymbolInfo(invocation).Symbol is not IMethodSymbol { Name: "Embed", ContainingType: { Name: "Intrinsics", ContainingNamespace.Name: "CDelta" } })
                {
                    continue;
                }

                ExpressionSyntax argument = invocation.ArgumentList.Arguments[0].Expression;
                string? path = argument is LiteralExpressionSyntax literal ? literal.Token.ValueText : model.GetConstantValue(argument).Value as string;
                FileLinePositionSpan span = invocation.GetLocation().GetLineSpan();
                var location = new CDelta.Diagnostics.Location(tree.FilePath, span.StartLinePosition.Line + 1, span.StartLinePosition.Character + 1);
                if (path is null)
                {
                    _diagnostics.Add(DiagnosticCode.CD4003, location);
                    continue;
                }

                string full = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(tree.FilePath)!, path));
                string relative = Path.GetRelativePath(packageDirectory, full).Replace('\\', '/');
                if (Path.IsPathRooted(relative) || relative.StartsWith("../", StringComparison.Ordinal) || !File.Exists(full))
                {
                    _diagnostics.Add(DiagnosticCode.CD4008, location);
                    continue;
                }

                files.Add(full);
            }
        }

        return [.. files];
    }
}
