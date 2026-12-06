namespace CDelta.Frontend.CSharp.Tests;

public sealed class ImportScannerTests
{
    private const string Source = "namespace App { [Import(\"a.h\", Only = [\"a_\"], Project = \"Idiomatic\")] static partial class A { } [Import(\"b.h\")] static partial class B { } }";

    [Fact]
    public void ReadsTheProjectArgument()
    {
        List<ImportDeclaration> found = ImportScanner.Scan([new SourceInput("a.cs", "a.cs", Source)]);

        Assert.Equal("Idiomatic", found.Single(i => i.ClassName == "A").Project);
        Assert.Null(found.Single(i => i.ClassName == "B").Project);
    }
}
