using System.Text.Json.Nodes;

namespace CDelta.Editor.Tests;

public sealed class CdFixTests
{
    [Fact]
    public void AssigningAnArrayFieldOffersACopyOfTheElements()
    {
        const string program = "using Std;\n\nstruct S\n{\n    int[] a = new int[2];\n    int[] b = new int[2];\n    void M()\n    {\n        a = b;\n    }\n}\n";

        string result = ActionFixture.Fixed(program, "a = b", "Copy the elements with Mem.Copy");

        Assert.Contains("        Mem.Copy<int>(b, a);", result, StringComparison.Ordinal);
        Assert.Empty(ActionFixture.ErrorsOf(result));
    }

    [Fact]
    public void TheCopyNamesTheStdTypeWhenItsNamespaceIsNotUsed()
    {
        const string program = "struct S { int[] a = new int[2]; int[] b = new int[2]; void M() { a = b; } }";

        string result = ActionFixture.Fixed(program, "a = b", "Copy the elements with Mem.Copy");

        Assert.Contains("Std.Mem.Copy<int>(b, a);", result, StringComparison.Ordinal);
        Assert.Empty(ActionFixture.ErrorsOf(result));
    }

    [Fact]
    public void ACollectionExpressionOfTheSameLengthIsCopied()
    {
        const string program = "struct S { int[] a = new int[2]; void M() { a = [1, 2]; } }";

        string result = ActionFixture.Fixed(program, "a = [", "Copy the elements with Mem.Copy");

        Assert.Contains("Std.Mem.Copy<int>([1, 2], a);", result, StringComparison.Ordinal);
    }

    [Fact]
    public void ArraysOfDifferentLengthsOfferNoCopy()
    {
        const string program = "struct S { int[] a = new int[2]; int[] b = new int[3]; void M() { a = b; } }";

        JsonNode? listed = new CodeActionHandler().List(ActionFixture.Workspace(program).Find(ActionFixture.MainPath), ActionFixture.Request(program, "a = b"));

        Assert.DoesNotContain("Copy the elements with Mem.Copy", ActionFixture.Titles(listed));
    }

    [Fact]
    public void ACompoundAssignmentOffersNoCopy()
    {
        const string program = "struct S { int[] a = new int[2]; int[] b = new int[2]; void M() { a ??= b; } }";

        JsonNode? listed = new CodeActionHandler().List(ActionFixture.Workspace(program).Find(ActionFixture.MainPath), ActionFixture.Request(program, "a ??= b"));

        Assert.DoesNotContain("Copy the elements with Mem.Copy", ActionFixture.Titles(listed));
    }

    [Fact]
    public void AParamsArrayBecomesAReadOnlySpan()
    {
        const string program = "static class P { static void M(params int[] xs) { } }";

        string result = ActionFixture.Fixed(program, "params", "Take a ReadOnlySpan in place of the array");

        Assert.Contains("params ReadOnlySpan<int> xs", result, StringComparison.Ordinal);
        Assert.Empty(ActionFixture.ErrorsOf(result));
    }
}
