using System.Text.Json.Nodes;

namespace CDelta.Editor.Protocol;

/// <summary>The request for the text of a file after the formatter of the editor program.</summary>
public static class FormatMessage
{
    public const string Method = "cdelta/format";

    public static JsonObject ToJson(string path, string text) => new() { ["path"] = path, ["text"] = text };

    public static string Path(JsonNode parameters) => parameters["path"]!.GetValue<string>();

    public static string Text(JsonNode parameters) => parameters["text"]!.GetValue<string>();

    public static JsonObject Result(string text) => new() { ["text"] = text };

    public static string? ResultText(JsonNode? result) => result?["text"]?.GetValue<string>();
}
