using System.Text.Json.Nodes;
using CDelta.Frontend.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace CDelta.Editor.Tests;

public sealed class FormattingTests : IDisposable
{
    private const string CorelibFileName = "CDelta.Corelib.dll";
    private const string Messy = "static class P\n{\nstatic int Add(int a,int b)\n{\nreturn a+b;\n}\n}\n";
    private const string TwoSpaceAllman = "static class P\n{\n  static int Add(int a, int b)\n  {\n    return a + b;\n  }\n}\n";
    private const string OneSpaceKr = "static class P {\n static int Add(int a, int b) {\n  return a + b;\n }\n}\n";

    private readonly string _directory = Directory.CreateTempSubdirectory("cdelta-format").FullName;

    public void Dispose() => Directory.Delete(_directory, true);

    private string Write(string name, string text)
    {
        string path = Path.Combine(_directory, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
        return path;
    }

    private static EditorWorkspace Workspace(string path, string text)
    {
        var workspace = new EditorWorkspace();
        workspace.Update(new BindingInputs(Path.Combine(AppContext.BaseDirectory, CorelibFileName), "App", [], [new SourceInput(path, path, text)], []));
        return workspace;
    }

    private static string Apply(string text, JsonNode? edits)
    {
        var source = SourceText.From(text);
        TextChange[] changes =
        [
            .. edits!.AsArray().Select(edit => new TextChange(
                TextSpan.FromBounds(Positions.Offset(source, edit!["range"]!["start"]!), Positions.Offset(source, edit["range"]!["end"]!)),
                edit["newText"]!.GetValue<string>())),
        ];
        return source.WithChanges(changes).ToString();
    }

    private static JsonObject Params(string path, string? ch = null, int line = 0, int character = 0, JsonObject? range = null)
    {
        var parameters = new JsonObject { ["textDocument"] = new JsonObject { ["uri"] = new Uri(path).AbsoluteUri } };
        if (ch is not null)
        {
            parameters["ch"] = ch;
            parameters["position"] = new JsonObject { ["line"] = line, ["character"] = character };
        }

        if (range is not null)
        {
            parameters["range"] = range;
        }

        return parameters;
    }

    [Fact]
    public void TheDocumentTakesTheStyleOfTheEditorconfig()
    {
        Write(".editorconfig", "root = true\n[*.cs]\nindent_size = 2\n");
        string path = Write("Program.cs", Messy);

        string formatted = Apply(Messy, FormattingHandler.Document(Workspace(path, Messy).Find(path)));

        Assert.Equal(TwoSpaceAllman, formatted);
    }

    [Fact]
    public void ACszDocumentTakesTheStyleOfTheCsSection()
    {
        Write(".editorconfig", "root = true\n[*.cs]\nindent_size = 2\n");
        string path = Write("Program.csz", Messy);

        Assert.Equal(TwoSpaceAllman, SourceFormatter.Format(path, Messy));
        Assert.Equal(TwoSpaceAllman, Apply(Messy, FormattingHandler.Document(Workspace(path, Messy).Find(path))));
    }

    [Fact]
    public void ANearerEditorconfigWinsAndTheRootStopsTheSearch()
    {
        Write(".editorconfig", "[*.cs]\nindent_size = 8\n");
        Write("sub/.editorconfig", "root = true\n[*.cs]\nindent_size = 1\ncsharp_new_line_before_open_brace = none\n");
        string path = Write("sub/Program.cs", Messy);

        string formatted = Apply(Messy, FormattingHandler.Document(Workspace(path, Messy).Find(path)));

        Assert.Equal(OneSpaceKr, formatted);
    }

    [Fact]
    public void TheDocumentFormatsToTheTextOfCdcFmt()
    {
        Write(".editorconfig", "root = true\n[*.cs]\nindent_size = 2\n");
        string path = Write("Program.cs", Messy);

        string edited = Apply(Messy, FormattingHandler.Document(Workspace(path, Messy).Find(path)));

        Assert.Equal(SourceFormatter.Format(path, Messy), edited);
    }

    [Fact]
    public void FormattingAFormattedDocumentChangesNothing()
    {
        string path = Write("Program.cs", TwoSpaceAllman);
        Write(".editorconfig", "root = true\n[*.cs]\nindent_size = 2\n");

        Assert.Empty(FormattingHandler.Document(Workspace(path, TwoSpaceAllman).Find(path))!.AsArray());
    }

    [Fact]
    public void ARangeFormatsOnlyTheLinesItCovers()
    {
        const string text = "static class P\n{\n  static int A(int a,int b)\n  {\n    return a+b;\n  }\n  static int B(int a,int b)\n  {\n    return a+b;\n  }\n}\n";
        string path = Write("Program.cs", text);
        var range = new JsonObject
        {
            ["start"] = new JsonObject { ["line"] = 2, ["character"] = 0 },
            ["end"] = new JsonObject { ["line"] = 5, ["character"] = 4 },
        };

        string formatted = Apply(text, FormattingHandler.Range(Workspace(path, text).Find(path), Params(path, range: range)));

        Assert.Contains("static int A(int a, int b)", formatted, StringComparison.Ordinal);
        Assert.Contains("static int B(int a,int b)", formatted, StringComparison.Ordinal);
    }

    [Fact]
    public void TypingASemicolonFormatsItsLine()
    {
        const string text = "static class P\n{\n    static void M()\n    {\n        int  x=1;\n        int  y=2;\n    }\n}\n";
        string path = Write("Program.cs", text);

        string formatted = Apply(text, FormattingHandler.OnType(Workspace(path, text).Find(path), Params(path, ";", 4, 17)));

        Assert.Contains("        int x = 1;", formatted, StringComparison.Ordinal);
        Assert.Contains("int  y=2;", formatted, StringComparison.Ordinal);
    }

    [Fact]
    public void TypingACloseBraceFormatsTheBlockItCloses()
    {
        const string text = "static class P\n{\n    static void M()\n    {\n        if (true)  {\n        int x=1;}\n    }\n}\n";
        string path = Write("Program.cs", text);

        string formatted = Apply(text, FormattingHandler.OnType(Workspace(path, text).Find(path), Params(path, "}", 5, 17)));

        Assert.Contains("            int x = 1;\n        }", formatted, StringComparison.Ordinal);
    }

    [Fact]
    public void TypingANewlineFormatsTheLineBefore()
    {
        const string text = "static class P\n{\n    static void M()\n    {\n          int x=1;\n\n    }\n}\n";
        string path = Write("Program.cs", text);

        string formatted = Apply(text, FormattingHandler.OnType(Workspace(path, text).Find(path), Params(path, "\n", 5, 0)));

        Assert.Contains("\n        int x = 1;\n", formatted, StringComparison.Ordinal);
    }

    [Fact]
    public void AnotherCharacterFormatsNothing()
    {
        string path = Write("Program.cs", Messy);

        Assert.Empty(FormattingHandler.OnType(Workspace(path, Messy).Find(path), Params(path, "a", 4, 11))!.AsArray());
    }

    [Fact]
    public void ADocumentOutsideThePackageIsRefused()
    {
        Assert.Throws<RequestRefusedException>(() => FormattingHandler.Document(null));
    }
}
