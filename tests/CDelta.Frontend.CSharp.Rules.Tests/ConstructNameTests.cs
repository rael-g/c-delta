using CDelta.Frontend.CSharp;
using CDelta.Frontend.CSharp.Rules;
using CDelta.Tests;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace CDelta.Frontend.CSharp.Rules.Tests;

public sealed class ConstructNameTests
{
    private const string Source = "static class Check<T> where T : class { }";

    [Fact]
    public async Task RefusalNamesTheConstruct()
    {
        CSharpCompilation compilation = CompilationFactory.Create(
            [new SourceInput("Check.cs", "Check.cs", Source)],
            MetadataReference.CreateFromFile(Path.Combine(AppContext.BaseDirectory, "CDelta.Corelib.dll")),
            "Rules",
            [],
            []);

        System.Collections.Immutable.ImmutableArray<Diagnostic> all = await compilation
            .WithAnalyzers(SubsetAnalyzers.Create())
            .GetAllDiagnosticsAsync(TestContext.Current.CancellationToken);

        Diagnostic refused = Assert.Single(all, d => d.Id == "CD1000");
        Assert.Equal("the C# construct 'class constraint' is not part of CΔ", refused.GetMessage(System.Globalization.CultureInfo.InvariantCulture));
    }
}
