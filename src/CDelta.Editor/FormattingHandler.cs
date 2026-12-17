using System.Text.Json.Nodes;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace CDelta.Editor;

internal static class FormattingHandler
{
    private const string NothingToFormat = "The document is not part of the package.";
    private const string CloseBrace = "}";
    private const string Semicolon = ";";
    private const string NewLine = "\n";

    public static JsonNode? Document(Microsoft.CodeAnalysis.Document? document)
    {
        (string path, SourceText text) = Source(document);
        return Edits(path, text, null);
    }

    public static JsonNode? Range(Microsoft.CodeAnalysis.Document? document, JsonNode parameters)
    {
        (string path, SourceText text) = Source(document);
        JsonNode range = parameters["range"]!;
        int start = Positions.Offset(text, range["start"]!);
        int end = Positions.Offset(text, range["end"]!);
        return Edits(path, text, [TextSpan.FromBounds(Math.Min(start, end), Math.Max(start, end))]);
    }

    public static JsonNode? OnType(Microsoft.CodeAnalysis.Document? document, JsonNode parameters)
    {
        (string path, SourceText text) = Source(document);
        int position = Positions.Offset(text, parameters["position"]!);
        SyntaxNode root = document!.GetSyntaxRootAsync().GetAwaiter().GetResult()!;
        TextSpan? span = parameters["ch"]!.GetValue<string>() switch
        {
            CloseBrace => ClosedBlock(root, position),
            Semicolon => LineOf(text, position),
            NewLine => PreviousLine(text, position),
            _ => null,
        };
        return span is { } found ? Edits(path, text, [found]) : new JsonArray();
    }

    private static (string Path, SourceText Text) Source(Microsoft.CodeAnalysis.Document? document) =>
        document is { FilePath: { } path } ? (path, document.GetTextAsync().GetAwaiter().GetResult()) : throw new RequestRefusedException(NothingToFormat);

    private static JsonArray Edits(string path, SourceText text, IReadOnlyList<TextSpan>? spans)
    {
        var edits = new JsonArray();
        foreach (TextChange change in SourceFormatter.Changes(path, text.ToString(), spans))
        {
            edits.Add(new JsonObject { ["range"] = Positions.Range(text, change.Span), ["newText"] = change.NewText });
        }

        return edits;
    }

    private static TextSpan? ClosedBlock(SyntaxNode root, int position)
    {
        if (position == 0 || root.FindToken(position - 1) is not { RawKind: (int)SyntaxKind.CloseBraceToken, Parent: { } block })
        {
            return null;
        }

        return block.Span;
    }

    private static TextSpan? LineOf(SourceText text, int position)
    {
        TextLine line = text.Lines.GetLineFromPosition(Math.Max(position - 1, 0));
        return line.Span;
    }

    private static TextSpan? PreviousLine(SourceText text, int position)
    {
        int line = text.Lines.GetLineFromPosition(position).LineNumber - 1;
        return line >= 0 ? text.Lines[line].Span : null;
    }
}
