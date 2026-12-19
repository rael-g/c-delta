using System.Collections.Concurrent;
using System.Collections.Immutable;
using CDelta.Diagnostics;
using CDelta.Frontend.CSharp.Rules;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace CDelta.Frontend.CSharp.Tests;

public sealed class DependencyCacheTests
{
    private const string CorelibFileName = "CDelta.Corelib.dll";
    private const string CleanText = "public static class Lib { public static int One() => 1; }";
    private const string BrokenText = "public static class Lib { public static int One() => \"one\"; }";
    private const string Main = "int x = Lib.One();";
    private const int ParallelBuilds = 8;

    private static readonly string[] _noSymbols = [];

    private sealed class MemoryVerdicts : IVerdictStore
    {
        public ConcurrentDictionary<string, IReadOnlyList<string>> Entries { get; } = new();

        public IReadOnlyList<string>? TryRead(string key) => Entries.GetValueOrDefault(key);

        public void Write(string key, IReadOnlyList<string> errors) => Entries[key] = errors;
    }

    [Fact]
    public void TheSameContentInTwoBuildsMakesOneCompilation()
    {
        var cache = new DependencyCache();

        Build(cache, Package(CleanText));
        Build(cache, Package(CleanText));

        Assert.Equal(1, cache.Created);
    }

    [Fact]
    public void AChangedTextSymbolReferenceOrNameMakesAnotherCompilation()
    {
        var cache = new DependencyCache();
        Build(cache, Package(CleanText));

        Build(cache, Package(CleanText + " "));
        Assert.Equal(2, cache.Created);

        Build(cache, Package(CleanText), ["EXTRA"]);
        Assert.Equal(3, cache.Created);

        Build(cache, Package(CleanText, "Other"));
        Assert.Equal(4, cache.Created);

        SourcePackage first = Package(CleanText, "First");
        SourcePackage second = new("Second", [new SourceInput("/p/second.cs", "second.cs", "public static class Two { }")], ["First"]);
        Build(cache, first, second);
        int before = cache.Created;
        SourcePackage firstEdited = Package(CleanText + " ", "First");
        Build(cache, firstEdited, second);
        Assert.Equal(before + 2, cache.Created);
    }

    [Fact]
    public void ABoundedNumberOfCompilationsIsKept()
    {
        var cache = new DependencyCache();
        for (int i = 0; i <= DependencyCache.Capacity; i++)
        {
            Build(cache, Package(CleanText + new string(' ', i)));
        }

        int before = cache.Created;
        Build(cache, Package(CleanText));

        Assert.Equal(before + 1, cache.Created);
    }

    [Fact]
    public void AKnownVerdictSkipsTheAnalysisOfAFreshProcess()
    {
        var verdicts = new MemoryVerdicts();
        var first = new DependencyCache();
        var fresh = new DependencyCache();

        Build(first, Package(CleanText), verdicts: verdicts);
        Build(fresh, Package(CleanText), verdicts: verdicts);

        Assert.Equal(1, first.Analyzed);
        Assert.Equal(0, fresh.Analyzed);
    }

    [Fact]
    public void ADependencyWithAnErrorReportsTheSameLinesFromItsKnownVerdict()
    {
        var verdicts = new MemoryVerdicts();
        var first = new DependencyCache();
        var fresh = new DependencyCache();

        IReadOnlyList<string> analyzed = Build(first, Package(BrokenText), verdicts: verdicts).BindingErrors;
        IReadOnlyList<string> remembered = Build(fresh, Package(BrokenText), verdicts: verdicts).BindingErrors;

        Assert.NotEmpty(analyzed);
        Assert.Equal(analyzed, remembered);
        Assert.Equal(0, fresh.Analyzed);
    }

    [Fact]
    public void AnEditedDependencyIsAnalyzedAgainAndItsErrorIsReported()
    {
        var verdicts = new MemoryVerdicts();
        Build(new DependencyCache(), Package(CleanText), verdicts: verdicts);
        var fresh = new DependencyCache();

        IReadOnlyList<string> errors = Build(fresh, Package(BrokenText), verdicts: verdicts).BindingErrors;

        Assert.Equal(1, fresh.Analyzed);
        Assert.NotEmpty(errors);
    }

    [Fact]
    public void AnotherSetOfAnalyzersIsNotAnsweredByTheVerdictOfThisOne()
    {
        var verdicts = new MemoryVerdicts();
        Build(new DependencyCache(), Package(CleanText), verdicts: verdicts);
        var fresh = new DependencyCache();

        Build(fresh, Package(CleanText), verdicts: verdicts, analyzers: SubsetAnalyzers.Create());

        Assert.Equal(1, fresh.Analyzed);
    }

    [Fact]
    public void ParallelBuildsOfOneContentShareOneCompilationAndOneAnalysis()
    {
        var cache = new DependencyCache();
        var verdicts = new MemoryVerdicts();

        List<IReadOnlyList<string>> results = [.. Enumerable.Range(0, ParallelBuilds).AsParallel().WithDegreeOfParallelism(ParallelBuilds)
            .Select(_ => Build(cache, Package(BrokenText), verdicts: verdicts).BindingErrors)];

        Assert.Equal(1, cache.Created);
        Assert.Equal(1, cache.Analyzed);
        Assert.All(results, errors => Assert.Equal(results[0], errors));
        Assert.NotEmpty(results[0]);
    }

    [Fact]
    public void EveryProjectSeesASharedPackageThroughTheSameAssembly()
    {
        var cache = new DependencyCache();
        SourcePackage package = Package(CleanText);
        string corelib = Path.Combine(AppContext.BaseDirectory, CorelibFileName);
        var first = new CSharpProject([new SourceInput("/p/a.cs", "a.cs", Main)], corelib, "A", _noSymbols, default, [package], null, cache);
        var second = new CSharpProject([new SourceInput("/p/b.cs", "b.cs", Main)], corelib, "B", _noSymbols, default, [package], null, cache);
        MetadataReference shared = first.Compilation.References.Single(reference => reference is CompilationReference);

        Assert.Same(first.Compilation.GetAssemblyOrModuleSymbol(shared), second.Compilation.GetAssemblyOrModuleSymbol(second.Compilation.References.Single(reference => reference is CompilationReference)));
    }

    [Fact]
    public void IndependentRootPackagesAreSeenThroughTheSameCorelibAssembly()
    {
        var cache = new DependencyCache();
        SourcePackage left = new("Left", [new SourceInput("/p/left.cs", "left.cs", "public static class LeftType { public static int One() => 1; }")], []);
        SourcePackage right = new("Right", [new SourceInput("/p/right.cs", "right.cs", "public static class RightType { public static int Two() => 2; }")], []);
        string corelib = Path.Combine(AppContext.BaseDirectory, CorelibFileName);
        var project = new CSharpProject([new SourceInput("/p/m.cs", "m.cs", "int x = LeftType.One() + RightType.Two();")], corelib, "M", _noSymbols, default, [left, right], null, cache);

        foreach ((SourcePackage root, string typeName) in new[] { (left, "LeftType"), (right, "RightType") })
        {
            Microsoft.CodeAnalysis.CSharp.CSharpCompilation owned = cache.Get(root, corelib, _noSymbols, []).Compilation;
            INamedTypeSymbol seenType = project.Compilation.GetTypeByMetadataName(typeName)!;

            Assert.Equal(owned.Assembly.Identity, seenType.ContainingAssembly.Identity);
            Assert.Same(project.Compilation.GetSpecialType(SpecialType.System_Object), seenType.BaseType);
        }
    }

    [Fact]
    public void ACorelibTouchedBetweenLookupsIsStillTheSameReference()
    {
        string directory = Directory.CreateTempSubdirectory().FullName;
        string corelib = Path.Combine(directory, CorelibFileName);
        File.Copy(Path.Combine(AppContext.BaseDirectory, CorelibFileName), corelib);
        try
        {
            MetadataReference before = DependencyCache.Corelib(corelib, _noSymbols);
            File.SetLastWriteTimeUtc(corelib, DateTime.UtcNow.AddMinutes(1));

            Assert.Same(before, DependencyCache.Corelib(corelib, _noSymbols));
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    private static SourcePackage Package(string text, string name = "Lib") =>
        new(name, [new SourceInput("/p/" + name + ".cs", name + ".cs", text)], []);

    private static CSharpFrontend Build(
        DependencyCache cache,
        SourcePackage package,
        IReadOnlyList<string>? symbols = null,
        IVerdictStore? verdicts = null,
        ImmutableArray<DiagnosticAnalyzer> analyzers = default) =>
        Build(cache, [package], symbols, verdicts, analyzers);

    private static CSharpFrontend Build(DependencyCache cache, SourcePackage package, SourcePackage second) =>
        Build(cache, [package, second], null, null, default);

    private static CSharpFrontend Build(
        DependencyCache cache,
        IReadOnlyList<SourcePackage> packages,
        IReadOnlyList<string>? symbols,
        IVerdictStore? verdicts,
        ImmutableArray<DiagnosticAnalyzer> analyzers) =>
        new CSharpProject(
            [new SourceInput("/p/main.cs", "main.cs", Main)],
            Path.Combine(AppContext.BaseDirectory, CorelibFileName),
            "Main",
            symbols ?? _noSymbols,
            analyzers,
            packages,
            verdicts,
            cache).Bind(new DiagnosticBag());
}
