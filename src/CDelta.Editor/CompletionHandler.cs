using System.Collections.Immutable;
using System.Text.Json.Nodes;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Completion;
using Microsoft.CodeAnalysis.Tags;
using Microsoft.CodeAnalysis.Text;

namespace CDelta.Editor;

internal sealed class CompletionHandler
{
    private const int TriggerCharacterKind = 2;
    private const string InsertionTextProperty = "InsertionText";
    private const string Markdown = "markdown";

    private static readonly (string Tag, int Kind)[] _kinds =
    [
        (WellKnownTags.Method, 2),
        (WellKnownTags.ExtensionMethod, 2),
        (WellKnownTags.Field, 5),
        (WellKnownTags.Local, 6),
        (WellKnownTags.Parameter, 6),
        (WellKnownTags.RangeVariable, 6),
        (WellKnownTags.Class, 7),
        (WellKnownTags.Interface, 8),
        (WellKnownTags.Namespace, 9),
        (WellKnownTags.Module, 9),
        (WellKnownTags.Property, 10),
        (WellKnownTags.Enum, 13),
        (WellKnownTags.Keyword, 14),
        (WellKnownTags.Snippet, 15),
        (WellKnownTags.Constant, 21),
        (WellKnownTags.EnumMember, 20),
        (WellKnownTags.Structure, 22),
        (WellKnownTags.Event, 23),
        (WellKnownTags.Operator, 24),
        (WellKnownTags.TypeParameter, 25),
        (WellKnownTags.Delegate, 3),
    ];

    private Document? _document;
    private CompletionList? _list;

    public JsonNode? Complete(Document? document, JsonNode parameters)
    {
        if (document is null || CompletionService.GetService(document) is not { } service)
        {
            return null;
        }

        SourceText text = document.GetTextAsync().GetAwaiter().GetResult();
        int position = Positions.Offset(text, parameters["position"]!);
        CompletionList list = service.GetCompletionsAsync(document, position, Trigger(parameters, text, position)).GetAwaiter().GetResult();
        _document = document;
        _list = list;
        var items = new JsonArray();
        for (int index = 0; index < list.ItemsList.Count; index++)
        {
            items.Add(Convert(list.ItemsList[index], index, text));
        }

        return new JsonObject { ["isIncomplete"] = false, ["items"] = items };
    }

    public JsonNode? Resolve(JsonNode item)
    {
        int? index = item["data"]?["index"]?.GetValue<int>();
        if (_document is null || _list is null || index is not { } chosen || chosen >= _list.ItemsList.Count
            || CompletionService.GetService(_document) is not { } service)
        {
            return item.DeepClone();
        }

        CompletionDescription? description = service.GetDescriptionAsync(_document, _list.ItemsList[chosen]).GetAwaiter().GetResult();
        JsonNode resolved = item.DeepClone();
        if (description is not null)
        {
            resolved["documentation"] = new JsonObject { ["kind"] = Markdown, ["value"] = description.Text };
        }

        return resolved;
    }

    private static CompletionTrigger Trigger(JsonNode parameters, SourceText text, int position)
    {
        JsonNode? context = parameters["context"];
        if (context?["triggerKind"]?.GetValue<int>() == TriggerCharacterKind && position > 0)
        {
            return CompletionTrigger.CreateInsertionTrigger(text[position - 1]);
        }

        return CompletionTrigger.Invoke;
    }

    private static JsonObject Convert(CompletionItem item, int index, SourceText text)
    {
        string insertion = item.Properties.TryGetValue(InsertionTextProperty, out string? named) ? named : item.DisplayText;
        var converted = new JsonObject
        {
            ["label"] = item.DisplayTextPrefix + item.DisplayText + item.DisplayTextSuffix,
            ["sortText"] = item.SortText,
            ["filterText"] = item.FilterText,
            ["textEdit"] = new JsonObject { ["range"] = Positions.Range(text, item.Span), ["newText"] = insertion },
            ["data"] = new JsonObject { ["index"] = index },
        };
        if (item.InlineDescription.Length > 0)
        {
            converted["detail"] = item.InlineDescription;
        }

        if (KindOf(item.Tags) is { } kind)
        {
            converted["kind"] = kind;
        }

        return converted;
    }

    private static int? KindOf(ImmutableArray<string> tags)
    {
        foreach ((string tag, int kind) in _kinds)
        {
            if (tags.Contains(tag))
            {
                return kind;
            }
        }

        return null;
    }
}
