using System.Text.Json.Nodes;
using CDelta.Frontend.CSharp;

namespace CDelta.Editor.Tests;

public sealed class CodeLensTests
{
    private const string CorelibFileName = "CDelta.Corelib.dll";
    private const string MainPath = "/virtual/Program.cs";
    private const string Project = "/virtual/app.csproj";
    private const string Program = """
        namespace Sample;

        static class Parse
        {
            static int Main() => 0;

            [Test]
            static void Plain() { }

            [Test(Panics = "boom")]
            static void Explodes() { }

            [Theory]
            [InlineData("7", 7u)]
            [InlineData("a\"b", -1)]
            static void Cases(string text, int expected) { }

            [Theory]
            [MemberData(nameof(Table))]
            static void Rows(int row) { }

            static readonly int[] Table = [1, 2];

            [Test]
            static void WithParameter(int value) { }

            static void NotATest() { }

            static class Inner
            {
                [Test]
                static void Deep() { }
            }
        }
        """;

    private const string Library = """
        static class Helpers
        {
            static int Twice(int value) => value * 2;
        }
        """;

    private const string Statements = """
        System.Console.WriteLine();
        return 0;
        """;

    private static JsonArray Lenses(string program)
    {
        var workspace = new EditorWorkspace();
        workspace.Update(new BindingInputs(
            Path.Combine(AppContext.BaseDirectory, CorelibFileName),
            "App",
            [],
            [new SourceInput(MainPath, MainPath, program)],
            []));
        return CodeLensHandler.Lenses(workspace.Find(MainPath), new JsonObject
        {
            ["workspace"] = Project,
            ["textDocument"] = new JsonObject { ["uri"] = "file://" + MainPath },
        });
    }

    private static string[] Summary(JsonArray lenses) =>
        [.. lenses.Select(lens =>
        {
            JsonNode start = lens!["range"]!["start"]!;
            JsonNode end = lens["range"]!["end"]!;
            JsonNode command = lens["command"]!;
            string arguments = string.Join('|', command["arguments"]!.AsArray().Select(argument => argument!.GetValue<string>()));
            return $"{start["line"]}:{start["character"]}-{end["line"]}:{end["character"]} {command["title"]} {command["command"]} {arguments}";
        })];

    [Fact]
    public void TheEntryPointAndEachTestGetTheirLenses()
    {
        string[] expected =
        [
            $"4:15-4:19 Run cdelta.run {Project}",
            $"4:15-4:19 Debug cdelta.debug {Project}",
            $"7:16-7:21 Run test cdelta.test {Project}|Sample.Parse.Plain",
            $"7:16-7:21 Debug test cdelta.debugTest {Project}|Sample.Parse.Plain",
            $"10:16-10:24 Run test cdelta.test {Project}|Sample.Parse.Explodes",
            $"10:16-10:24 Debug test cdelta.debugTest {Project}|Sample.Parse.Explodes",
            $"13:5-13:24 Run test cdelta.test {Project}|Sample.Parse.Cases(\"7\", 7)",
            $"13:5-13:24 Debug test cdelta.debugTest {Project}|Sample.Parse.Cases(\"7\", 7)",
            $"14:5-14:27 Run test cdelta.test {Project}|Sample.Parse.Cases(\"a\\\"b\", -1)",
            $"14:5-14:27 Debug test cdelta.debugTest {Project}|Sample.Parse.Cases(\"a\\\"b\", -1)",
            $"19:16-19:20 Run test cdelta.test {Project}|Sample.Parse.Rows(",
            $"19:16-19:20 Debug test cdelta.debugTest {Project}|Sample.Parse.Rows(",
            $"31:20-31:24 Run test cdelta.test {Project}|Sample.Parse.Inner.Deep",
            $"31:20-31:24 Debug test cdelta.debugTest {Project}|Sample.Parse.Inner.Deep",
        ];

        Assert.Equal(expected, Summary(Lenses(Program)));
    }

    [Fact]
    public void TheFirstTopLevelStatementCarriesTheRunLenses()
    {
        string[] expected =
        [
            $"0:0-0:27 Run cdelta.run {Project}",
            $"0:0-0:27 Debug cdelta.debug {Project}",
        ];

        Assert.Equal(expected, Summary(Lenses(Statements)));
    }

    [Fact]
    public void AFileWithoutAnEntryPointOrTestsHasNoLenses()
    {
        Assert.Empty(Lenses(Library));
    }

    [Fact]
    public void ADocumentOutsideTheWorkspaceHasNoLenses()
    {
        Assert.Empty(CodeLensHandler.Lenses(null, new JsonObject()));
    }
}
