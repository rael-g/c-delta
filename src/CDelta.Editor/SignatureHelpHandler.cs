using System.Collections.Immutable;
using System.Text;
using System.Text.Json.Nodes;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace CDelta.Editor;

/// <summary>
/// Signature help built from the semantic model: Roslyn's own service returns items of an internal
/// type, so the overloads are the member group of the call and the active one is the symbol the
/// binder picked.
/// </summary>
internal static class SignatureHelpHandler
{
    private const string Markdown = "markdown";
    private const string ParameterSeparator = ", ";
    private const string SummaryElement = "summary";
    private const string ParameterElement = "param";
    private const string NameAttribute = "name";
    private const string ReferenceAttribute = "cref";
    private const string ReferenceElement = "see";
    private const string ParameterReferenceElement = "paramref";
    private const string TypeParameterReferenceElement = "typeparamref";

    private static readonly SymbolDisplayFormat _head = SymbolDisplayFormat.MinimallyQualifiedFormat
        .RemoveMemberOptions(SymbolDisplayMemberOptions.IncludeParameters);

    private static readonly SymbolDisplayFormat _parameter = SymbolDisplayFormat.MinimallyQualifiedFormat
        .AddParameterOptions(SymbolDisplayParameterOptions.IncludeDefaultValue);

    public static JsonNode? Help(Document? document, JsonNode parameters)
    {
        if (document is null)
        {
            return null;
        }

        SourceText text = document.GetTextAsync().GetAwaiter().GetResult();
        int position = Positions.Offset(text, parameters["position"]!);
        SyntaxNode root = document.GetSyntaxRootAsync().GetAwaiter().GetResult()!;
        SemanticModel model = document.GetSemanticModelAsync().GetAwaiter().GetResult()!;
        if (Call(root, position) is not var (call, arguments))
        {
            return null;
        }

        ImmutableArray<IMethodSymbol> overloads = Overloads(model, call, position);
        if (overloads.IsEmpty)
        {
            return null;
        }

        int argument = ArgumentIndex(arguments, position);
        ISymbol? chosen = model.GetSymbolInfo(call).Symbol;
        int active = chosen is null
            ? Math.Max(0, IndexWhere(overloads, method => Fits(method, argument)))
            : Math.Max(0, IndexWhere(overloads, method => SymbolEqualityComparer.Default.Equals(method, chosen)));

        return new JsonObject
        {
            ["signatures"] = new JsonArray(overloads.Select(Convert).ToArray<JsonNode?>()),
            ["activeSignature"] = active,
            ["activeParameter"] = ParameterIndex(overloads[active], arguments, argument),
        };
    }

    private static (SyntaxNode Call, ArgumentListSyntax Arguments)? Call(SyntaxNode root, int position)
    {
        for (SyntaxNode? node = root.FindToken(Math.Max(0, position - 1)).Parent; node is not null; node = node.Parent)
        {
            if (node is ArgumentListSyntax list && node.Parent is InvocationExpressionSyntax or BaseObjectCreationExpressionSyntax or ConstructorInitializerSyntax
                && position >= list.OpenParenToken.Span.End && (list.CloseParenToken.IsMissing || position <= list.CloseParenToken.SpanStart))
            {
                return (node.Parent!, list);
            }
        }

        return null;
    }

    private static ImmutableArray<IMethodSymbol> Overloads(SemanticModel model, SyntaxNode call, int position)
    {
        IEnumerable<ISymbol> group = call switch
        {
            InvocationExpressionSyntax invocation => model.GetMemberGroup(invocation.Expression),
            BaseObjectCreationExpressionSyntax creation => Constructors(model, creation, position),
            ConstructorInitializerSyntax initializer => model.GetSymbolInfo(initializer).CandidateSymbols,
            _ => [],
        };
        ImmutableArray<IMethodSymbol> methods = [.. group.OfType<IMethodSymbol>()];
        if (methods.IsEmpty)
        {
            SymbolInfo info = model.GetSymbolInfo(call);
            methods = [.. (info.Symbol is null ? info.CandidateSymbols : [info.Symbol]).OfType<IMethodSymbol>()];
        }

        return [.. methods.OrderBy(method => method.Parameters.Length)];
    }

    private static IEnumerable<ISymbol> Constructors(SemanticModel model, BaseObjectCreationExpressionSyntax creation, int position)
    {
        ITypeSymbol? type = model.GetTypeInfo(creation).Type;
        return type is INamedTypeSymbol named
            ? named.InstanceConstructors.Where(constructor => model.IsAccessible(position, constructor))
            : [];
    }

    private static int ArgumentIndex(ArgumentListSyntax arguments, int position) =>
        arguments.Arguments.GetSeparators().Count(separator => separator.Span.End <= position);

    private static int IndexWhere<T>(ImmutableArray<T> items, Func<T, bool> match)
    {
        for (int index = 0; index < items.Length; index++)
        {
            if (match(items[index]))
            {
                return index;
            }
        }

        return -1;
    }

    private static bool Fits(IMethodSymbol method, int argument) =>
        argument < method.Parameters.Length || method.Parameters.LastOrDefault()?.IsParams == true;

    private static int ParameterIndex(IMethodSymbol method, ArgumentListSyntax arguments, int argument)
    {
        if (argument < arguments.Arguments.Count && arguments.Arguments[argument].NameColon is { } named)
        {
            int byName = IndexWhere(method.Parameters, parameter => parameter.Name == named.Name.Identifier.ValueText);
            if (byName >= 0)
            {
                return byName;
            }
        }

        int last = method.Parameters.Length - 1;
        return method.Parameters.LastOrDefault()?.IsParams == true ? Math.Min(argument, last) : argument;
    }

    private static JsonObject Convert(IMethodSymbol method)
    {
        StringBuilder label = new StringBuilder(method.ToDisplayString(_head)).Append('(');
        XElement? documentation = Documentation(method);
        var entries = new JsonArray();
        for (int index = 0; index < method.Parameters.Length; index++)
        {
            if (index > 0)
            {
                label.Append(ParameterSeparator);
            }

            IParameterSymbol parameter = method.Parameters[index];
            int start = label.Length;
            label.Append(parameter.ToDisplayString(_parameter));
            var entry = new JsonObject { ["label"] = new JsonArray(start, label.Length) };
            string? text = documentation?.Elements(ParameterElement).FirstOrDefault(element => (string?)element.Attribute(NameAttribute) == parameter.Name) is { } element
                ? Flatten(element)
                : null;
            if (!string.IsNullOrEmpty(text))
            {
                entry["documentation"] = new JsonObject { ["kind"] = Markdown, ["value"] = text };
            }

            entries.Add(entry);
        }

        label.Append(')');
        var signature = new JsonObject { ["label"] = label.ToString(), ["parameters"] = entries };
        if (documentation?.Element(SummaryElement) is { } summary && Flatten(summary) is { Length: > 0 } flat)
        {
            signature["documentation"] = new JsonObject { ["kind"] = Markdown, ["value"] = flat };
        }

        return signature;
    }

    private static XElement? Documentation(ISymbol symbol)
    {
        string? xml = symbol.GetDocumentationCommentXml();
        if (string.IsNullOrWhiteSpace(xml))
        {
            return null;
        }

        try
        {
            return XElement.Parse(xml);
        }
        catch (System.Xml.XmlException)
        {
            return null;
        }
    }

    private static string Flatten(XElement element)
    {
        var text = new StringBuilder();
        foreach (XNode node in element.Nodes())
        {
            switch (node)
            {
                case XText plain:
                    text.Append(plain.Value);
                    break;
                case XElement { Name.LocalName: ReferenceElement } reference:
                    text.Append(LastSegment((string?)reference.Attribute(ReferenceAttribute)));
                    break;
                case XElement { Name.LocalName: ParameterReferenceElement or TypeParameterReferenceElement } named:
                    text.Append((string?)named.Attribute(NameAttribute));
                    break;
                case XElement nested:
                    text.Append(Flatten(nested));
                    break;
            }
        }

        return string.Join(' ', text.ToString().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    private static string LastSegment(string? reference)
    {
        string name = reference ?? string.Empty;
        int separator = name.LastIndexOfAny(['.', ':']);
        return separator >= 0 ? name[(separator + 1)..] : name;
    }
}
