using System.Text.Json.Nodes;
using CDelta.Frontend.CSharp;

namespace CDelta.Editor.Tests;

public sealed class EditorWorkspaceTests
{
    private const string CorelibFileName = "CDelta.Corelib.dll";
    private const string MainPath = "/virtual/Program.cs";
    private const string LibraryPath = "/virtual/Library.cs";
    private const string Library = """
        namespace Std;

        /// <summary>The standard streams.</summary>
        public static class Console
        {
            /// <summary>Writes a newline to standard output.</summary>
            public static void WriteLine() { }
        }
        """;

    private static BindingInputs Inputs(string program, string library = Library) =>
        new(
            Path.Combine(AppContext.BaseDirectory, CorelibFileName),
            "App",
            [],
            [new SourceInput(MainPath, MainPath, program)],
            [new SourcePackage("CDelta.Std", [new SourceInput(LibraryPath, LibraryPath, library)], [])]);

    private static JsonObject Request(string program, string marker) => new()
    {
        ["textDocument"] = new JsonObject { ["uri"] = "file://" + MainPath },
        ["position"] = new JsonObject { ["line"] = 0, ["character"] = program.IndexOf(marker, StringComparison.Ordinal) + marker.Length },
    };

    private static string[] Labels(JsonNode? list) =>
        [.. list!["items"]!.AsArray().Select(item => item!["label"]!.GetValue<string>())];

    [Fact]
    public void CompletionOffersTheMembersTheReferencesDeclare()
    {
        const string program = "using Std; static class P { static void M() { Console. } }";
        var workspace = new EditorWorkspace();
        workspace.Update(Inputs(program));

        JsonNode? list = new CompletionHandler().Complete(workspace.Find(MainPath), Request(program, "Console."));

        Assert.Contains("WriteLine", Labels(list));
    }

    [Fact]
    public void CompletionNeverOffersTheTypesOfDotNet()
    {
        const string program = "static class P { static void M() { System. } }";
        var workspace = new EditorWorkspace();
        workspace.Update(Inputs(program));

        string[] labels = Labels(new CompletionHandler().Complete(workspace.Find(MainPath), Request(program, "System.")));

        Assert.Contains("Math", labels);
        Assert.DoesNotContain("Console", labels);
        Assert.DoesNotContain("Linq", labels);
    }

    [Fact]
    public void CompletionOffersTheNamespaceOfThePackages()
    {
        const string program = "static class P { static void M() { Std. } }";
        var workspace = new EditorWorkspace();
        workspace.Update(Inputs(program));

        Assert.Contains("Console", Labels(new CompletionHandler().Complete(workspace.Find(MainPath), Request(program, "Std."))));
    }

    [Fact]
    public void HoverShowsTheSignatureAndTheSummary()
    {
        const string program = "using Std; static class P { static void M() { Console.WriteLine(); } }";
        var workspace = new EditorWorkspace();
        workspace.Update(Inputs(program));

        JsonNode? hover = HoverHandler.Hover(workspace.Find(MainPath), Request(program, "Console.Write"));

        string value = hover!["contents"]!["value"]!.GetValue<string>();
        Assert.Contains("Console.WriteLine()", value);
        Assert.Contains("Writes a newline to standard output.", value);
    }

    [Theory]
    [InlineData("static class P { static void M(CDelta.IAllocator allocator) { } }", "IAllocator", "allocation failure is an error value")]
    [InlineData("static class P { static int M() => System.Runtime.CompilerServices.Unsafe.SizeOf<int>(); }", "Unsafe.SizeOf", "Returns the size of")]
    public void HoverShowsTheSummaryOfASymbolOfTheCorelib(string program, string marker, string summary)
    {
        var workspace = new EditorWorkspace();
        workspace.Update(Inputs(program));

        JsonNode? hover = HoverHandler.Hover(workspace.Find(MainPath), Request(program, marker));

        Assert.Contains(summary, hover!["contents"]!["value"]!.GetValue<string>());
    }

    [Theory]
    [InlineData("static class P { static void M(CDelta.IAllocator allocator) { } }", "CDelta.IAlloc")]
    [InlineData("static class P { static void M(CDelta.Result result) { } }", "CDelta.Resu")]
    [InlineData("static class P { static void M(int value) { } }", "M(in")]
    [InlineData("static class P { static void M(string value) { } }", "M(stri")]
    [InlineData("static class P { static void M(byte value) { } }", "M(by")]
    [InlineData("static class P { static void M() { System.Runtime.CompilerServices.Unsafe.SizeOf<int>(); } }", "CompilerServices.Unsa")]
    [InlineData("static class P { static int M() => System.Runtime.CompilerServices.Unsafe.SizeOf<int>(); }", "Unsafe.Size")]
    [InlineData("static class P { static void M(CDelta.Error error) { CDelta.Intrinsics.Fail(error); } }", "Intrinsics.Fai")]
    [InlineData("static class P { static int M(CDelta.TypeInfo info) => info.Alignment; }", "info.Align")]
    public void HoverOfEachCorelibSymbolHasASummary(string program, string marker)
    {
        var workspace = new EditorWorkspace();
        workspace.Update(Inputs(program));

        JsonNode? hover = HoverHandler.Hover(workspace.Find(MainPath), Request(program, marker));

        string value = hover!["contents"]!["value"]!.GetValue<string>();
        string summary = value[(value.LastIndexOf("\n```", StringComparison.Ordinal) + "\n```".Length)..];
        Assert.False(string.IsNullOrWhiteSpace(summary), value);
    }

    [Fact]
    public void ChangedTextOfAPackageIsSeenWithoutRebuildingTheWorkspace()
    {
        const string program = "using Std; static class P { static void M() { Console. } }";
        var workspace = new EditorWorkspace();
        workspace.Update(Inputs(program));
        workspace.Update(Inputs(program, Library.Replace("WriteLine", "WriteText")));

        string[] labels = Labels(new CompletionHandler().Complete(workspace.Find(MainPath), Request(program, "Console.")));

        Assert.Contains("WriteText", labels);
        Assert.DoesNotContain("WriteLine", labels);
    }

    [Fact]
    public void AFileOutsideThePackageHasNoDocument()
    {
        var workspace = new EditorWorkspace();
        workspace.Update(Inputs("static class P { }"));

        Assert.Null(workspace.Find(LibraryPath));
        Assert.Null(workspace.Find("/virtual/Other.cs"));
    }

    [Fact]
    public void ResolveAddsTheDocumentationOfTheChosenItem()
    {
        const string program = "using Std; static class P { static void M() { Console. } }";
        var workspace = new EditorWorkspace();
        workspace.Update(Inputs(program));
        var handler = new CompletionHandler();
        JsonNode list = handler.Complete(workspace.Find(MainPath), Request(program, "Console."))!;
        JsonNode item = list["items"]!.AsArray().Single(candidate => candidate!["label"]!.GetValue<string>() == "WriteLine")!;

        JsonNode? resolved = handler.Resolve(item.DeepClone());

        Assert.Contains("Writes a newline", resolved!["documentation"]!["value"]!.GetValue<string>());
    }
}
