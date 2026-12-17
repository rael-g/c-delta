using System.Text.Json.Nodes;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Rename;
using Microsoft.CodeAnalysis.Text;

namespace CDelta.Editor;

internal static class RenameHandler
{
    private const string NothingToRename = "There is no symbol to rename here.";
    private const string NotTheUsers = "The symbol is declared outside this package, so its files are not yours to edit.";
    private const string NotAName = "The new name is not a valid identifier.";

    public static JsonNode? Prepare(Document? document, JsonNode parameters)
    {
        (ISymbol symbol, SourceText text, int position) = Target(document, parameters);
        SyntaxToken token = document!.GetSyntaxRootAsync().GetAwaiter().GetResult()!.FindToken(position);
        if (token.Span.End < position || !token.Span.Contains(position) && token.Span.Start != position)
        {
            token = token.GetPreviousToken();
        }

        return new JsonObject { ["range"] = Positions.Range(text, token.Span), ["placeholder"] = symbol.Name };
    }

    public static JsonNode? Rename(Document? document, JsonNode parameters)
    {
        (ISymbol symbol, _, _) = Target(document, parameters);
        string name = parameters["newName"]!.GetValue<string>();
        if (!SyntaxFacts.IsValidIdentifier(name))
        {
            throw new RequestRefusedException(NotAName);
        }

        Solution before = document!.Project.Solution;
        Solution after = Renamer.RenameSymbolAsync(before, symbol, new SymbolRenameOptions(), name).GetAwaiter().GetResult();
        var changes = new JsonObject();
        foreach (DocumentId id in after.GetChanges(before).GetProjectChanges().SelectMany(project => project.GetChangedDocuments()))
        {
            Document changed = after.GetDocument(id)!;
            Document original = before.GetDocument(id)!;
            if (original.Project.Id != document.Project.Id)
            {
                throw new RequestRefusedException(NotTheUsers);
            }

            SourceText text = original.GetTextAsync().GetAwaiter().GetResult();
            var edits = new JsonArray();
            foreach (TextChange change in changed.GetTextChangesAsync(original).GetAwaiter().GetResult())
            {
                edits.Add(new JsonObject { ["range"] = Positions.Range(text, change.Span), ["newText"] = change.NewText });
            }

            changes[new Uri(original.FilePath!).AbsoluteUri] = edits;
        }

        return new JsonObject { ["changes"] = changes };
    }

    private static (ISymbol Symbol, SourceText Text, int Position) Target(Document? document, JsonNode parameters)
    {
        SourceText text = document?.GetTextAsync().GetAwaiter().GetResult() ?? throw new RequestRefusedException(NothingToRename);
        int position = Positions.Offset(text, parameters["position"]!);
        ISymbol symbol = SymbolLookup.At(document, position) ?? throw new RequestRefusedException(NothingToRename);
        if (symbol is IMethodSymbol { MethodKind: MethodKind.Constructor or MethodKind.StaticConstructor } constructor)
        {
            symbol = constructor.ContainingType;
        }

        if (!SymbolLookup.IsOwnedBy(document.Project.Solution, symbol, document.Project.Id))
        {
            throw new RequestRefusedException(NotTheUsers);
        }

        return (symbol, text, position);
    }
}
