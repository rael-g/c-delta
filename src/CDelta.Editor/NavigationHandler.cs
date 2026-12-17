using System.Collections.Immutable;
using System.Text.Json.Nodes;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.FindSymbols;
using Microsoft.CodeAnalysis.Text;

namespace CDelta.Editor;

internal static class NavigationHandler
{
    private const int TextHighlight = 1;
    private const int WriteHighlight = 3;

    public static JsonNode? Definition(Document? document, JsonNode parameters) => Declarations(document, parameters, typeOnly: false);

    public static JsonNode? TypeDefinition(Document? document, JsonNode parameters) => Declarations(document, parameters, typeOnly: true);

    public static JsonNode? References(Document? document, JsonNode parameters)
    {
        if (Target(document, parameters) is not var (symbol, found))
        {
            return null;
        }

        bool includeDeclaration = parameters["context"]?["includeDeclaration"]?.GetValue<bool>() ?? true;
        var locations = new JsonArray();
        foreach ((Document where, TextSpan span, bool declaration) in Occurrences(symbol, found.Project.Solution, null))
        {
            if (includeDeclaration || !declaration)
            {
                locations.Add(SymbolLookup.Location(where, span));
            }
        }

        return locations;
    }

    public static JsonNode? Highlights(Document? document, JsonNode parameters)
    {
        if (Target(document, parameters) is not var (symbol, found))
        {
            return null;
        }

        SourceText text = found.GetTextAsync().GetAwaiter().GetResult();
        var highlights = new JsonArray();
        foreach ((Document where, TextSpan span, bool declaration) in Occurrences(symbol, found.Project.Solution, [found]))
        {
            highlights.Add(new JsonObject
            {
                ["range"] = Positions.Range(text, span),
                ["kind"] = declaration ? WriteHighlight : TextHighlight,
            });
        }

        return highlights;
    }

    private static JsonNode? Declarations(Document? document, JsonNode parameters, bool typeOnly)
    {
        if (Target(document, parameters) is not var (symbol, found))
        {
            return null;
        }

        ISymbol? wanted = typeOnly ? SymbolLookup.TypeOf(symbol) : symbol;
        var locations = new JsonArray();
        if (wanted is not null)
        {
            foreach ((Document where, TextSpan span) in SymbolLookup.Sources(found.Project.Solution, wanted))
            {
                locations.Add(SymbolLookup.Location(where, span));
            }
        }

        return locations;
    }

    private static (ISymbol Symbol, Document Document)? Target(Document? document, JsonNode parameters)
    {
        if (document is null)
        {
            return null;
        }

        int position = Positions.Offset(document.GetTextAsync().GetAwaiter().GetResult(), parameters["position"]!);
        return SymbolLookup.At(document, position) is { } symbol ? (symbol, document) : null;
    }

    private static IEnumerable<(Document Document, TextSpan Span, bool Declaration)> Occurrences(
        ISymbol symbol,
        Solution solution,
        IImmutableSet<Document>? within)
    {
        var seen = new HashSet<(string, TextSpan)>();
        IEnumerable<ReferencedSymbol> references = SymbolFinder.FindReferencesAsync(symbol.OriginalDefinition, solution, within).GetAwaiter().GetResult();
        foreach (ReferencedSymbol reference in references)
        {
            foreach ((Document document, TextSpan span) in SymbolLookup.Sources(solution, reference.Definition))
            {
                if ((within is null || within.Contains(document)) && seen.Add((document.FilePath!, span)))
                {
                    yield return (document, span, true);
                }
            }

            foreach (ReferenceLocation location in reference.Locations)
            {
                if (!location.IsImplicit && SymbolLookup.Sources(solution, reference.Definition).All(source => source.Document.Id != location.Document.Id || source.Span != location.Location.SourceSpan)
                    && seen.Add((location.Document.FilePath!, location.Location.SourceSpan)))
                {
                    yield return (location.Document, location.Location.SourceSpan, false);
                }
            }
        }
    }
}
