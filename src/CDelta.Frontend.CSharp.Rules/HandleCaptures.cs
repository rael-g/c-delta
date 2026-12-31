using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CDelta.Frontend.CSharp.Rules;

/// <summary>What a lambda or a local function captures, and whether it captures one <c>Handle&lt;T&gt;</c> it can hold a copy of.</summary>
public static class HandleCaptures
{
    /// <summary>The locals and parameters <paramref name="function"/> reads or writes and does not declare.</summary>
    public static IReadOnlyList<ISymbol> Of(SemanticModel model, SyntaxNode function)
    {
        DataFlowAnalysis? flow = function is LocalFunctionStatementSyntax local ? model.AnalyzeDataFlow(local) : model.AnalyzeDataFlow(function);
        if (flow is not { Succeeded: true })
        {
            return [];
        }

        return
        [
            .. flow.ReadInside.Concat(flow.WrittenInside)
                .Distinct(SymbolEqualityComparer.Default)
                .Where(symbol => symbol is ILocalSymbol { IsConst: false } or IParameterSymbol
                    && !symbol.DeclaringSyntaxReferences.Any(reference => function.Span.Contains(reference.Span))),
        ];
    }

    /// <summary>The one captured handle <paramref name="function"/> holds a copy of, or null when it captures otherwise.</summary>
    public static ISymbol? Held(SemanticModel model, SyntaxNode function)
    {
        IReadOnlyList<ISymbol> captured = Of(model, function);
        return captured.Count == 1 && HandledMembers.IsHandle(TypeOf(captured[0])) && !WrittenAfter(model, captured[0], function) ? captured[0] : null;
    }

    /// <summary>Whether <paramref name="function"/> captures a handle it cannot hold a copy of.</summary>
    public static bool Misused(SemanticModel model, SyntaxNode function) =>
        Of(model, function).Any(symbol => HandledMembers.IsHandle(TypeOf(symbol))) && Held(model, function) is null;

    private static ITypeSymbol? TypeOf(ISymbol symbol) => symbol switch
    {
        ILocalSymbol local => local.Type,
        IParameterSymbol parameter => parameter.Type,
        _ => null,
    };

    private static bool WrittenAfter(SemanticModel model, ISymbol symbol, SyntaxNode function)
    {
        SyntaxNode? declaration = symbol.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax();
        SyntaxNode root = function.Ancestors().FirstOrDefault(node => node is MemberDeclarationSyntax and not GlobalStatementSyntax)
            ?? function.SyntaxTree.GetRoot();
        SyntaxNode[] repeated =
        [
            .. function.Ancestors().Where(node => node is ForStatementSyntax or CommonForEachStatementSyntax or WhileStatementSyntax or DoStatementSyntax
                && declaration is not null && !node.Span.Contains(declaration.Span)),
        ];
        return root.DescendantNodes()
            .OfType<IdentifierNameSyntax>()
            .Where(name => name.Identifier.ValueText == symbol.Name && IsWritten(name)
                && SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(name).Symbol, symbol))
            .Any(write => write.SpanStart >= function.SpanStart
                || write.Ancestors().Any(node => node is AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax && !node.Span.Contains(function.Span))
                || repeated.Any(loop => loop.Span.Contains(write.Span)));
    }

    private static bool IsWritten(ExpressionSyntax expression)
    {
        SyntaxNode? parent = expression.Parent;
        while (parent is ParenthesizedExpressionSyntax || parent is ArgumentSyntax { Parent: TupleExpressionSyntax })
        {
            expression = parent is ArgumentSyntax argument ? (ExpressionSyntax)argument.Parent! : (ExpressionSyntax)parent;
            parent = expression.Parent;
        }

        return parent switch
        {
            AssignmentExpressionSyntax assignment => assignment.Left == expression,
            ArgumentSyntax passed => passed.RefKindKeyword.IsKind(SyntaxKind.RefKeyword) || passed.RefKindKeyword.IsKind(SyntaxKind.OutKeyword),
            RefExpressionSyntax => true,
            PrefixUnaryExpressionSyntax prefix => prefix.IsKind(SyntaxKind.AddressOfExpression),
            _ => false,
        };
    }
}
