using CDelta.Diagnostics.Generator;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace CDelta.Diagnostics.Tests;

public sealed class RegistryGeneratorTests
{
    private const string Heading = "## Registry\n\n| Code | Message | Document |\n|---|---|---|\n";
    private const string Row = "| CD0001 | broken | [a.md](a.md) |\n";

    [Theory]
    [InlineData(Row, "missing '## Registry' heading")]
    [InlineData(Heading, "empty registry table")]
    [InlineData(Heading + "| CD0002 | no link |\n", "malformed registry row: | CD0002 | no link |")]
    [InlineData(Heading + Row + Row, "duplicated registry code CD0001")]
    public void ABadTableFailsTheBuild(string table, string problem)
    {
        GeneratorDriverRunResult result = Run(table);

        Assert.Equal([problem], result.Diagnostics.Select(diagnostic => diagnostic.GetMessage()));
        Assert.Empty(result.GeneratedTrees);
    }

    [Fact]
    public void AGoodTableGeneratesTheRegistry()
    {
        GeneratorDriverRunResult result = Run(Heading + Row);

        Assert.Empty(result.Diagnostics);
        Assert.Equal(2, result.GeneratedTrees.Length);
    }

    private static GeneratorDriverRunResult Run(string table) => CSharpGeneratorDriver
        .Create([new RegistryGenerator().AsSourceGenerator()], [new Table(table)])
        .RunGenerators(CSharpCompilation.Create("registry"))
        .GetRunResult();

    private sealed class Table(string text) : AdditionalText
    {
        public override string Path => "diagnostics.md";

        public override SourceText GetText(CancellationToken cancellationToken = default) => SourceText.From(text);
    }
}
