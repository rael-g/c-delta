using System.Text;
using System.Text.Json.Nodes;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.QuickInfo;
using Microsoft.CodeAnalysis.Text;

namespace CDelta.Editor;

internal static class HoverHandler
{
    private const string Markdown = "markdown";
    private const string Language = "csharp";

    public static JsonNode? Hover(Document? document, JsonNode parameters)
    {
        if (document is null)
        {
            return null;
        }

        SourceText text = document.GetTextAsync().GetAwaiter().GetResult();
        int position = Positions.Offset(text, parameters["position"]!);
        QuickInfoItem? item = QuickInfoService.GetService(document)?.GetQuickInfoAsync(document, position).GetAwaiter().GetResult();
        if (item is null)
        {
            return null;
        }

        return new JsonObject
        {
            ["contents"] = new JsonObject { ["kind"] = Markdown, ["value"] = Render(item) },
            ["range"] = Positions.Range(text, item.Span),
        };
    }

    internal static string Render(QuickInfoItem item)
    {
        var markdown = new StringBuilder();
        foreach (QuickInfoSection section in item.Sections)
        {
            string body = section.Text;
            if (body.Length == 0)
            {
                continue;
            }

            if (markdown.Length > 0)
            {
                markdown.Append("\n\n");
            }

            if (section.Kind == QuickInfoSectionKinds.Description)
            {
                markdown.Append("```").Append(Language).Append('\n').Append(body).Append("\n```");
            }
            else
            {
                markdown.Append(body);
            }
        }

        return markdown.ToString();
    }
}
