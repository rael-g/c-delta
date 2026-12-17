using System.Text.Json.Nodes;
using CDelta.Frontend.CSharp;

namespace CDelta.Editor.Tests;

public sealed class NavigationTests
{
    private const string CorelibFileName = "CDelta.Corelib.dll";
    private const string MainPath = "/virtual/Program.cs";
    private const string LibraryPath = "/virtual/Library.cs";
    private const string Library = """
        namespace Std;

        public static class Console
        {
            /// <summary>Writes a newline.</summary>
            public static void WriteLine() { }

            /// <summary>Writes text.</summary>
            /// <param name="text">What to write.</param>
            public static void WriteLine(string text) { }

            public static void WriteLine(string text, int count) { }
        }

        public class Box<T>
        {
            public void Add(T item) { }
        }
        """;

    private const string Program = """
        using Std;

        static class P
        {
            static int Twice(int value) => value * 2;

            static void M()
            {
                int first = Twice(1);
                int second = Twice(first);
                var box = new Box<int>();
                box.Add(second);
                Console.WriteLine();
                Console.WriteLine("a", 1);
                int largest = System.Math.Max(1, 2);
            }
        }
        """;

    private static EditorWorkspace Workspace(string program = Program)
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

    private static JsonObject At(string marker, int occurrence = 0, string program = Program)
    {
        int offset = -1;
        for (int seen = 0; seen <= occurrence; seen++)
        {
            offset = program.IndexOf(marker, offset + 1, StringComparison.Ordinal);
        }

        offset += marker.Length;
        int line = program[..offset].Count(character => character == '\n');
        int character = offset - (program[..offset].LastIndexOf('\n') + 1);
        return new JsonObject
        {
            ["textDocument"] = new JsonObject { ["uri"] = "file://" + MainPath },
            ["position"] = new JsonObject { ["line"] = line, ["character"] = character },
            ["context"] = new JsonObject { ["includeDeclaration"] = true },
        };
    }

    private static int Line(JsonNode location) => location["range"]!["start"]!["line"]!.GetValue<int>();

    private static string Uri(JsonNode location) => location["uri"]!.GetValue<string>();

    [Fact]
    public void SignatureHelpListsTheOverloadsOfTheCall()
    {
        EditorWorkspace workspace = Workspace();

        JsonNode help = SignatureHelpHandler.Help(workspace.Find(MainPath), At("Console.WriteLine(", 1))!;

        string[] labels = [.. help["signatures"]!.AsArray().Select(signature => signature!["label"]!.GetValue<string>())];
        Assert.Equal(3, labels.Length);
        Assert.Contains("void Console.WriteLine(string text)", labels);
        Assert.Contains("void Console.WriteLine()", labels);
        Assert.Equal(0, help["activeParameter"]!.GetValue<int>());
    }

    [Fact]
    public void SignatureHelpFollowsTheArgumentAndTheOverload()
    {
        EditorWorkspace workspace = Workspace();

        JsonNode help = SignatureHelpHandler.Help(workspace.Find(MainPath), At("Console.WriteLine(\"a\",", 0))!;

        JsonNode active = help["signatures"]![help["activeSignature"]!.GetValue<int>()]!;
        Assert.Equal("void Console.WriteLine(string text, int count)", active["label"]!.GetValue<string>());
        Assert.Equal(1, help["activeParameter"]!.GetValue<int>());
    }

    [Fact]
    public void SignatureHelpCarriesTheDocumentationOfTheParameters()
    {
        EditorWorkspace workspace = Workspace();

        JsonNode help = SignatureHelpHandler.Help(workspace.Find(MainPath), At("Console.WriteLine(", 1))!;

        JsonNode single = help["signatures"]!.AsArray().Single(signature => signature!["label"]!.GetValue<string>().EndsWith("(string text)", StringComparison.Ordinal))!;
        Assert.Equal("Writes text.", single["documentation"]!["value"]!.GetValue<string>());
        Assert.Equal("What to write.", single["parameters"]![0]!["documentation"]!["value"]!.GetValue<string>());
    }

    [Fact]
    public void SignatureHelpOutsideACallIsNull()
    {
        Assert.Null(SignatureHelpHandler.Help(Workspace().Find(MainPath), At("int largest")));
    }

    [Fact]
    public void DefinitionOfALocalMethodIsItsDeclaration()
    {
        JsonArray found = NavigationHandler.Definition(Workspace().Find(MainPath), At("int first = Twice"))!.AsArray();

        JsonNode only = Assert.Single(found)!;
        Assert.Equal("file://" + MainPath, Uri(only));
        Assert.Equal(4, Line(only));
    }

    [Fact]
    public void DefinitionOfAMemberOfAPackageOpensTheFileOfThePackage()
    {
        JsonArray found = NavigationHandler.Definition(Workspace().Find(MainPath), At("box.Add"))!.AsArray();

        JsonNode only = Assert.Single(found)!;
        Assert.Equal("file://" + LibraryPath, Uri(only));
        Assert.Equal(16, Line(only));
    }

    [Fact]
    public void DefinitionOfASymbolOfTheCorelibIsNothing()
    {
        JsonArray found = NavigationHandler.Definition(Workspace().Find(MainPath), At("System.Math.Max"))!.AsArray();

        Assert.Empty(found);
    }

    [Fact]
    public void TypeDefinitionOfAVariableIsItsType()
    {
        JsonArray found = NavigationHandler.TypeDefinition(Workspace().Find(MainPath), At("var box"))!.AsArray();

        JsonNode only = Assert.Single(found)!;
        Assert.Equal("file://" + LibraryPath, Uri(only));
        Assert.Equal(14, Line(only));
    }

    [Fact]
    public void ReferencesOfAMethodIncludeTheDeclarationAndBothCalls()
    {
        JsonArray found = NavigationHandler.References(Workspace().Find(MainPath), At("int first = Twice"))!.AsArray();

        Assert.Equal([4, 8, 9], found.Select(location => Line(location!)).Order());
    }

    [Fact]
    public void ReferencesCanLeaveOutTheDeclaration()
    {
        JsonObject request = At("int first = Twice");
        request["context"]!["includeDeclaration"] = false;

        JsonArray found = NavigationHandler.References(Workspace().Find(MainPath), request)!.AsArray();

        Assert.Equal([8, 9], found.Select(location => Line(location!)).Order());
    }

    [Fact]
    public void ReferencesOfAMemberOfAPackageAreFoundInTheUserCode()
    {
        JsonArray found = NavigationHandler.References(Workspace().Find(MainPath), At("box.Add"))!.AsArray();

        Assert.Contains(found, location => Uri(location!) == "file://" + MainPath && Line(location!) == 11);
        Assert.Contains(found, location => Uri(location!) == "file://" + LibraryPath);
    }

    [Fact]
    public void HighlightsAreTheOccurrencesInTheDocument()
    {
        JsonArray found = NavigationHandler.Highlights(Workspace().Find(MainPath), At("int first = Twice"))!.AsArray();

        Assert.Equal(3, found.Count);
    }

    [Fact]
    public void RenameEditsTheDeclarationAndTheCalls()
    {
        JsonNode edit = RenameHandler.Rename(Workspace().Find(MainPath), Named(At("int first = Twice"), "Double"))!;

        JsonArray edits = edit["changes"]!["file://" + MainPath]!.AsArray();
        Assert.Equal([4, 8, 9], edits.Select(change => Line(change!)).Order());
        string renamed = Apply(Program, edits);
        Assert.Contains("static int Double(int value)", renamed);
        Assert.Contains("int first = Double(1);", renamed);
        Assert.Contains("int second = Double(first);", renamed);
    }

    [Fact]
    public void RenameOfAMemberOfAPackageIsRefused()
    {
        RequestRefusedException refused = Assert.Throws<RequestRefusedException>(() => RenameHandler.Rename(Workspace().Find(MainPath), Named(At("box.Add"), "Append")));

        Assert.Contains("outside this package", refused.Message);
    }

    [Fact]
    public void RenameOfASymbolOfTheCorelibIsRefused()
    {
        Assert.Throws<RequestRefusedException>(() => RenameHandler.Prepare(Workspace().Find(MainPath), At("System.Math.Max")));
    }

    [Fact]
    public void RenameToAnInvalidNameIsRefused()
    {
        Assert.Throws<RequestRefusedException>(() => RenameHandler.Rename(Workspace().Find(MainPath), Named(At("int first = Twice"), "1x")));
    }

    [Fact]
    public void PrepareRenameGivesTheRangeAndThePlaceholder()
    {
        JsonNode prepared = RenameHandler.Prepare(Workspace().Find(MainPath), At("int first = Twice"))!;

        Assert.Equal("Twice", prepared["placeholder"]!.GetValue<string>());
        Assert.Equal(8, Line(new JsonObject { ["range"] = prepared["range"]!.DeepClone() }));
    }

    [Fact]
    public void ReferencesWorkInADocumentOnASingleLine()
    {
        EditorWorkspace workspace = Workspace("static class P { static void A() { } static void B() { A(); } }");

        JsonArray found = NavigationHandler.References(workspace.Find(MainPath), At("B() { A", 0, "static class P { static void A() { } static void B() { A(); } }"))!.AsArray();

        Assert.Equal(2, found.Count);
    }

    private static string Apply(string text, JsonArray edits)
    {
        string[] lines = text.Split('\n');
        foreach (JsonNode? edit in edits.OrderByDescending(change => Line(change!)).ThenByDescending(change => change!["range"]!["start"]!["character"]!.GetValue<int>()))
        {
            JsonNode range = edit!["range"]!;
            int line = range["start"]!["line"]!.GetValue<int>();
            int start = range["start"]!["character"]!.GetValue<int>();
            int end = range["end"]!["character"]!.GetValue<int>();
            lines[line] = lines[line][..start] + edit["newText"]!.GetValue<string>() + lines[line][end..];
        }

        return string.Join('\n', lines);
    }

    private static JsonObject Named(JsonObject request, string name)
    {
        request["newName"] = name;
        return request;
    }
}
