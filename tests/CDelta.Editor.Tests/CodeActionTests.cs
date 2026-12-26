using System.Collections.Immutable;
using System.Text.Json.Nodes;

namespace CDelta.Editor.Tests;

public sealed class CodeActionTests
{
    [Fact]
    public void AMissingUsingOffersTheNamespaceOfTheStdType()
    {
        const string program = "static class P { static void M() { Console.WriteLine(); } }";

        string result = ActionFixture.Fixed(program, "Console", "using Std;");

        Assert.StartsWith("using Std;", result, StringComparison.Ordinal);
        Assert.Empty(ActionFixture.ErrorsOf(result));
    }

    [Fact]
    public void AnUnusedUsingIsRemoved()
    {
        const string program = "using Std;\n\nstatic class P { }\n";

        string result = ActionFixture.Fixed(program, "using", "Remove unnecessary usings");

        Assert.DoesNotContain("using Std;", result, StringComparison.Ordinal);
    }

    [Fact]
    public void AnUnnecessaryCastIsRemoved()
    {
        const string program = "static class P { static void M() { int x = (int)1; } }";

        string result = ActionFixture.Fixed(program, "(int)", "Remove Unnecessary Cast");

        Assert.Contains("int x = 1;", result, StringComparison.Ordinal);
    }

    [Fact]
    public void AConstructorBecomesAPrimaryConstructor()
    {
        const string program = "struct S { public int A; public S(int a) { A = a; } }";

        string result = ActionFixture.Fixed(program, "S(int", "Use primary constructor");

        Assert.Contains("struct S(int a)", result, StringComparison.Ordinal);
        Assert.Empty(ActionFixture.ErrorsOf(result));
    }

    [Fact]
    public void AMemberThatOnlyReadsIsMadeReadonly()
    {
        const string program = "struct S { int _a; public int Get() => _a; }";

        string result = ActionFixture.Fixed(program, "Get()", "Make member 'readonly'");

        Assert.Contains("public readonly int Get()", result, StringComparison.Ordinal);
    }

    [Fact]
    public void ReadonlyOnAMemberThatWritesAnArrayElementIsRefused()
    {
        const string program = "struct S { int[] a = new int[2]; public void Set() { a[0] = 1; } }";
        var handler = new CodeActionHandler();

        JsonNode? listed = handler.List(ActionFixture.Workspace(program).Find(ActionFixture.MainPath), ActionFixture.Request(program, "Set()"));

        Assert.DoesNotContain("Make member 'readonly'", ActionFixture.Titles(listed));
        Assert.Contains("Make member 'readonly'", handler.Refused);
    }

    [Fact]
    public void ConvertingALoopToLinqIsRefused()
    {
        const string program = "static class P { static void M(ReadOnlySpan<int> xs) { foreach (int x in xs) { var y = x; } } }";
        var handler = new CodeActionHandler();

        JsonNode? listed = handler.List(ActionFixture.Workspace(program).Find(ActionFixture.MainPath), ActionFixture.Request(program, "foreach"));

        Assert.DoesNotContain("Convert to LINQ", ActionFixture.Titles(listed));
        Assert.Contains("Convert to LINQ", handler.Refused);
    }

    [Fact]
    public void GeneratingAClassForAnUnknownNameIsRefused()
    {
        const string program = "static class P { static void M() { Missing.Run(); } }";
        var handler = new CodeActionHandler();

        JsonNode? listed = handler.List(ActionFixture.Workspace(program).Find(ActionFixture.MainPath), ActionFixture.Request(program, "Missing"));

        Assert.DoesNotContain("Generate class 'Missing'", ActionFixture.Titles(listed));
        Assert.Contains("Generate class 'Missing'", handler.Refused);
    }

    [Fact]
    public void AnActionThatKeepsAnErrorOfTheSourceIsStillOffered()
    {
        const string program = "static class P { static void M() { int x = (int)1; int y = Missing; } }";

        JsonNode? listed = new CodeActionHandler().List(ActionFixture.Workspace(program).Find(ActionFixture.MainPath), ActionFixture.Request(program, "(int)"));

        Assert.Contains("Remove Unnecessary Cast", ActionFixture.Titles(listed));
    }

    [Fact]
    public void TheKindFilterKeepsOnlyTheKindsAsked()
    {
        const string program = "static class P { static void M() { int x = (int)1; } }";

        JsonNode? listed = new CodeActionHandler().List(ActionFixture.Workspace(program).Find(ActionFixture.MainPath), ActionFixture.Request(program, "(int)", ["quickfix"]));

        Assert.All(listed!.AsArray(), action => Assert.Equal("quickfix", action!["kind"]!.GetValue<string>()));
        Assert.Contains("Remove Unnecessary Cast", ActionFixture.Titles(listed));
    }

    [Fact]
    public void AFixCarriesTheDiagnosticItFixes()
    {
        const string program = "static class P { static void M() { int x = (int)1; } }";

        JsonNode? listed = new CodeActionHandler().List(ActionFixture.Workspace(program).Find(ActionFixture.MainPath), ActionFixture.Request(program, "(int)"));

        JsonNode fix = listed!.AsArray().Single(action => action!["title"]!.GetValue<string>() == "Remove Unnecessary Cast")!;
        Assert.Equal("IDE0004", fix["diagnostics"]![0]!["code"]!.GetValue<string>());
    }

    [Fact]
    public void ResolveAddsTheEditToTheAction()
    {
        const string program = "static class P { static void M() { int x = (int)1; } }";
        EditorWorkspace workspace = ActionFixture.Workspace(program);
        var handler = new CodeActionHandler();
        JsonNode action = handler.List(workspace.Find(ActionFixture.MainPath), ActionFixture.Request(program, "(int)"))!.AsArray().First(item => item!["title"]!.GetValue<string>() == "Remove Unnecessary Cast")!;
        Assert.Null(action["edit"]);

        JsonNode? resolved = handler.Resolve(workspace.Find(ActionFixture.MainPath), action);

        Assert.NotNull(resolved!["edit"]!["changes"]!["file://" + ActionFixture.MainPath]);
        Assert.Equal("Remove Unnecessary Cast", resolved["title"]!.GetValue<string>());
    }

    [Fact]
    public void AnEarlierListingStaysResolvableAfterALaterOne()
    {
        const string program = "static class P { static void M() { int x = (int)1; } }";
        EditorWorkspace workspace = ActionFixture.Workspace(program);
        var handler = new CodeActionHandler();
        JsonNode first = handler.List(workspace.Find(ActionFixture.MainPath), ActionFixture.Request(program, "(int)"))!.AsArray().First(item => item!["title"]!.GetValue<string>() == "Remove Unnecessary Cast")!;
        handler.List(workspace.Find(ActionFixture.MainPath), ActionFixture.Request(program, "static"));

        JsonNode? resolved = handler.Resolve(workspace.Find(ActionFixture.MainPath), first);

        Assert.NotNull(resolved!["edit"]);
    }

    [Fact]
    public void ResolveRefusesAnActionOfAnEarlierText()
    {
        const string program = "static class P { static void M() { int x = (int)1; } }";
        var handler = new CodeActionHandler();
        JsonNode action = handler.List(ActionFixture.Workspace(program).Find(ActionFixture.MainPath), ActionFixture.Request(program, "(int)"))!.AsArray().First(item => item!["title"]!.GetValue<string>() == "Remove Unnecessary Cast")!;

        Assert.Throws<RequestRefusedException>(() => handler.Resolve(ActionFixture.Workspace(program + " ").Find(ActionFixture.MainPath), action));
    }

    [Fact]
    public void ResolveRefusesAnActionItNeverListed()
    {
        var action = new JsonObject { ["title"] = "x", ["data"] = new JsonObject { ["id"] = "none" } };

        Assert.Throws<RequestRefusedException>(() => new CodeActionHandler().Resolve(ActionFixture.Workspace("struct S { }").Find(ActionFixture.MainPath), action));
    }

    [Fact]
    public void ADocumentOutsideThePackageHasNoActions()
    {
        Assert.Throws<RequestRefusedException>(() => new CodeActionHandler().List(null, ActionFixture.Request("struct S { }", "S")));
    }

    [Fact]
    public void ARuleAddsNoneOnlyWhenEveryErrorWasThere()
    {
        ImmutableArray<string> before = ["CS0103\0a", "CS0103\0a"];

        Assert.True(CdRules.AddsNone(before, ["CS0103\0a"]));
        Assert.True(CdRules.AddsNone(before, before));
        Assert.False(CdRules.AddsNone(before, ["CS0103\0a", "CS0103\0a", "CS0103\0a"]));
        Assert.False(CdRules.AddsNone(before, ["CD2015\0b"]));
    }

    [Fact]
    public void TheErrorsAreThoseCdcBuildReports()
    {
        const string program = "struct S { int[] a = new int[2]; int[] b = new int[2]; void M() { a = b; } }";

        string error = Assert.Single(ActionFixture.ErrorsOf(program));

        Assert.StartsWith("CD2014\0", error, StringComparison.Ordinal);
    }

    [Fact]
    public void TheErrorsOfAGeneratedFileAreThoseCdcBuildReports()
    {
        const string program = "// <auto-generated/>\nstruct S { int _on; public int On { readonly get => _on; set => _on = value; } }";

        string error = Assert.Single(ActionFixture.ErrorsOf(program));

        Assert.StartsWith("CD1004\0", error, StringComparison.Ordinal);
    }
}
