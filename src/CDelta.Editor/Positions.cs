using System.Text.Json.Nodes;
using Microsoft.CodeAnalysis.Text;

namespace CDelta.Editor;

internal static class Positions
{
    public static int Offset(SourceText text, JsonNode position)
    {
        int line = Math.Clamp(position["line"]!.GetValue<int>(), 0, text.Lines.Count - 1);
        int character = Math.Clamp(position["character"]!.GetValue<int>(), 0, text.Lines[line].Span.Length);
        return text.Lines[line].Start + character;
    }

    public static JsonObject Range(SourceText text, TextSpan span)
    {
        LinePositionSpan lines = text.Lines.GetLinePositionSpan(span);
        return new JsonObject { ["start"] = Position(lines.Start), ["end"] = Position(lines.End) };
    }

    private static JsonObject Position(LinePosition position) => new() { ["line"] = position.Line, ["character"] = position.Character };
}
