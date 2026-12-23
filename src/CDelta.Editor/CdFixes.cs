using System.Collections.Immutable;
using CDelta.Frontend.CSharp;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Formatting;
using Microsoft.CodeAnalysis.Operations;

namespace CDelta.Editor;

/// <summary>Assigning an array field, <c>CD2014</c>, becomes a copy of the elements when both arrays have the same length.</summary>
internal sealed class ArrayFieldCopyFix : CodeFixProvider
{
    private const string Code = "CD2014";
    private const string CopyTitle = "Copy the elements with Mem.Copy";
    private const string MemType = "Std.Mem";
    private const string ShortCopy = "Mem.Copy";
    private const string QualifiedCopy = "Std.Mem.Copy";

    public override ImmutableArray<string> FixableDiagnosticIds => [Code];

    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        SyntaxNode? root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
        SemanticModel? model = await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
        if (root?.FindNode(context.Span) is not AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SimpleAssignmentExpression, Parent: ExpressionStatementSyntax statement } assignment
            || model is null
            || model.Compilation.GetTypeByMetadataName(MemType) is null
            || model.GetOperation(assignment) is not IAssignmentOperation { Target: IFieldReferenceOperation { Field: { } field }, Value: { } value }
            || !FixedArrays.HoldsElements(field))
        {
            return;
        }

        int length = FixedArrays.LengthOf(field, tree => FixedArrays.ModelOf((CSharpCompilation)model.Compilation, tree));
        if (length == FixedArrays.NotConstant || length != LengthOf(value, tree => FixedArrays.ModelOf((CSharpCompilation)model.Compilation, tree)))
        {
            return;
        }

        bool imported = model.LookupNamespacesAndTypes(statement.SpanStart, name: "Mem").Any(symbol => symbol.ToDisplayString() == MemType);
        ExpressionStatementSyntax copy = SyntaxFactory.ExpressionStatement(
                SyntaxFactory.InvocationExpression(
                    SyntaxFactory.ParseExpression($"{(imported ? ShortCopy : QualifiedCopy)}<{((IArrayTypeSymbol)field.Type).ElementType.ToMinimalDisplayString(model, statement.SpanStart)}>"),
                    SyntaxFactory.ArgumentList([SyntaxFactory.Argument(assignment.Right.WithoutTrivia()), SyntaxFactory.Argument(assignment.Left.WithoutTrivia())])))
            .WithTriviaFrom(statement)
            .WithAdditionalAnnotations(Formatter.Annotation);
        context.RegisterCodeFix(
            CodeAction.Create(CopyTitle, _ => Task.FromResult(context.Document.WithSyntaxRoot(root.ReplaceNode(statement, copy))), CopyTitle),
            context.Diagnostics);
    }

    private static int LengthOf(IOperation value, Func<SyntaxTree, SemanticModel> modelOf)
    {
        while (value is IConversionOperation conversion)
        {
            value = conversion.Operand;
        }

        return value is IFieldReferenceOperation { Field.Type: IArrayTypeSymbol } reference
            ? FixedArrays.LengthOf(reference.Field, modelOf)
            : FixedArrays.LengthOf(value);
    }
}

/// <summary>A <c>params</c> array, <c>CD1028</c>, becomes <c>params ReadOnlySpan&lt;T&gt;</c>.</summary>
internal sealed class ParamsSpanFix : CodeFixProvider
{
    private const string Code = "CD1028";
    private const string SpanTitle = "Take a ReadOnlySpan in place of the array";
    private const string SpanType = "ReadOnlySpan";

    public override ImmutableArray<string> FixableDiagnosticIds => [Code];

    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        SyntaxNode? root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
        if (root?.FindNode(context.Span) is not ParameterSyntax { Type: ArrayTypeSyntax { RankSpecifiers: [{ Rank: 1 }] } array } parameter)
        {
            return;
        }

        TypeSyntax span = SyntaxFactory.GenericName(SpanType)
            .WithTypeArgumentList(SyntaxFactory.TypeArgumentList([array.ElementType.WithoutTrivia()]))
            .WithTriviaFrom(array)
            .WithAdditionalAnnotations(Formatter.Annotation);
        context.RegisterCodeFix(
            CodeAction.Create(SpanTitle, _ => Task.FromResult(context.Document.WithSyntaxRoot(root.ReplaceNode(parameter, parameter.WithType(span)))), SpanTitle),
            context.Diagnostics);
    }
}
