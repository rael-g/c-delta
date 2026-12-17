using System.Collections.Immutable;
using System.Text.Json.Nodes;
using CDelta.Frontend.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace CDelta.Editor.Tests;

internal static class ActionFixture
{
    private const string CorelibFileName = "CDelta.Corelib.dll";
    internal const string MainPath = "/virtual/Program.cs";
    private const string LibraryPath = "/virtual/Library.cs";
    private const string Library = """
        namespace Std;

        public static class Console
        {
            public static void WriteLine() { }
        }

        public static class Mem
        {
            public static void Copy<T>(ReadOnlySpan<T> source, Span<T> destination) { }
        }
        """;

    internal static EditorWorkspace Workspace(string program)
    {
        var workspace = new EditorWorkspace();
        workspace.Update(new BindingInputs(
            Path.Combine(AppContext.BaseDirectory, CorelibFileName),
            "App",
            [],
            [new SourceInput(MainPath, MainPath, program)],
            [new SourcePackage("CDelta.Std", [new SourceInput(LibraryPath, LibraryPath, Library)], [])]));
        return workspace;
    }

    internal static JsonObject Request(string program, string marker, string[]? only = null)
    {
        int offset = program.IndexOf(marker, StringComparison.Ordinal);
        Assert.True(offset >= 0, marker);
        var position = new JsonObject
        {
            ["line"] = program[..offset].Count(character => character == '\n'),
            ["character"] = offset - (program[..offset].LastIndexOf('\n') + 1),
        };
        var parameters = new JsonObject
        {
            ["textDocument"] = new JsonObject { ["uri"] = "file://" + MainPath },
            ["range"] = new JsonObject { ["start"] = position, ["end"] = position.DeepClone() },
            ["context"] = new JsonObject { ["diagnostics"] = new JsonArray() },
        };
        if (only is not null)
        {
            parameters["context"]!["only"] = new JsonArray([.. only.Select(kind => JsonValue.Create(kind))]);
        }

        return parameters;
    }

    internal static string[] Titles(JsonNode? list) =>
        [.. list!.AsArray().Select(action => action!["title"]!.GetValue<string>())];

    internal static string Apply(string program, JsonNode resolved)
    {
        var text = SourceText.From(program);
        JsonArray edits = resolved["edit"]!["changes"]!["file://" + MainPath]!.AsArray();
        TextChange[] changes =
        [
            .. edits.Select(edit => new TextChange(
                TextSpan.FromBounds(Positions.Offset(text, edit!["range"]!["start"]!), Positions.Offset(text, edit["range"]!["end"]!)),
                edit["newText"]!.GetValue<string>())),
        ];
        return text.WithChanges(changes).ToString();
    }

    internal static string Fixed(string program, string marker, string title)
    {
        EditorWorkspace workspace = Workspace(program);
        var handler = new CodeActionHandler();
        JsonObject request = Request(program, marker);
        JsonNode action = handler.List(workspace.Find(MainPath), request)!.AsArray().Single(item => item!["title"]!.GetValue<string>() == title)!;
        return Apply(program, handler.Resolve(workspace.Find(MainPath), action)!);
    }

    internal static ImmutableArray<string> ErrorsOf(string program) => CdRules.Errors(Workspace(program).Find(MainPath)!.Project);
}
