using CDelta.Frontend.CSharp.Rules;
using System.Collections.Immutable;
using System.Text.Json.Nodes;
using CDelta.Frontend.CSharp;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.FindSymbols;
using Microsoft.CodeAnalysis.Text;

namespace CDelta.Editor;

internal static class SymbolLookup
{
    /// <summary>The symbol at the position of the request, or null.</summary>
    public static ISymbol? At(Document document, int position) =>
        SymbolFinder.FindSymbolAtPositionAsync(document, position).GetAwaiter().GetResult();

    /// <summary>The place a symbol is declared in source, as a document and a span.</summary>
    public static IEnumerable<(Document Document, TextSpan Span)> Sources(Solution solution, ISymbol symbol)
    {
        foreach (Location location in symbol.OriginalDefinition.Locations)
        {
            if (location.IsInSource && solution.GetDocument(location.SourceTree) is { } document && IsFile(document))
            {
                yield return (document, location.SourceSpan);
            }
        }
    }

    /// <summary>True when the symbol is declared in a file of the project of the document.</summary>
    public static bool IsOwnedBy(Solution solution, ISymbol symbol, ProjectId project)
    {
        ImmutableArray<Location> locations = symbol.OriginalDefinition.Locations;
        return locations.Length > 0 && locations.All(location => location.IsInSource
            && solution.GetDocument(location.SourceTree) is { } document && document.Project.Id == project && IsFile(document));
    }

    public static JsonObject Location(Document document, TextSpan span) => new()
    {
        ["uri"] = new Uri(document.FilePath!).AbsoluteUri,
        ["range"] = Positions.Range(document.GetTextAsync().GetAwaiter().GetResult(), span),
    };

    /// <summary>The type a symbol has or is, or null when it has none.</summary>
    public static ITypeSymbol? TypeOf(ISymbol symbol)
    {
        ITypeSymbol? type = symbol switch
        {
            ITypeSymbol named => named,
            ILocalSymbol local => local.Type,
            IParameterSymbol parameter => parameter.Type,
            IFieldSymbol field => field.Type,
            IPropertySymbol property => property.Type,
            IEventSymbol @event => @event.Type,
            IMethodSymbol { MethodKind: MethodKind.Constructor } constructor => constructor.ContainingType,
            IMethodSymbol method => method.ReturnType,
            _ => null,
        };
        while (type is IArrayTypeSymbol or IPointerTypeSymbol)
        {
            type = type is IArrayTypeSymbol array ? array.ElementType : ((IPointerTypeSymbol)type).PointedAtType;
        }

        return type;
    }

    private static bool IsFile(Document document) =>
        document.FilePath is { Length: > 0 } path && path != CompilationFactory.GlobalUsingsPath && path != HandledMembers.Path;
}
