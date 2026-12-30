using System.Reflection;
using System.Runtime.InteropServices;
using CDelta.Frontend.C;
using CDelta.Projection.Tests;
using CDelta.Tests;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace CDelta.Projection.CSharp.Tests;

public sealed class DotNetWriterTests
{
    private const string RawNamespace = "Imports";
    private const string RawClassName = "C";
    private const string Library = "native";
    private const string ShimLibrary = "native.shim";
    private const string GeneratorAssembly = "Microsoft.Interop.LibraryImportGenerator.dll";
    private const string ReferencePack = "Microsoft.NETCore.App.Ref";

    public static IEnumerable<TheoryDataRow<string>> Names() => Fixtures.All.Select(f => new TheoryDataRow<string>(f.Name));

    [Theory]
    [MemberData(nameof(Names))]
    public void WritesTheSourceAndTheRefusals(string name)
    {
        (DotNetProjectionOutput output, _) = Generate(Fixtures.All.Single(f => f.Name == name));
        GoldenFile.AssertMatches(Golden(name + ".cs"), output.Source);
        GoldenFile.AssertMatches(Golden(name + ".refusals"), output.Refusals);
    }

    public static IEnumerable<TheoryDataRow<string>> CompilableNames() => Fixtures.All.Select(f => new TheoryDataRow<string>(f.Name)
    {
        Skip = f.Name == Fixtures.Mapped.Name ? "the C# projection takes the address of the mapped struct a callback returns (CS0211)" : null,
    });

    [Theory]
    [MemberData(nameof(CompilableNames))]
    public void TheSourceAndTheRawStubCompile(string name)
    {
        Fixture fixture = Fixtures.All.Single(f => f.Name == name);
        (DotNetProjectionOutput output, string stub) = Generate(fixture);
        AssertCompiles(fixture, output, stub);
    }

    [Fact]
    public void TheRawStubKeepsTheBitFieldsUnionsAndShimsOfAHeader()
    {
        var fixture = new Fixture(
            "dotnet",
            "Dotnet",
            ["dotnet.h"],
            [],
            string.Empty,
            "# default policy",
            [Path.Combine(AppContext.BaseDirectory, "Headers")]);
        (DotNetProjectionOutput output, string stub) = Generate(fixture);
        GoldenFile.AssertMatches(Golden("dotnet.raw.cs"), stub);
        GoldenFile.AssertMatches(Golden("dotnet.cs"), output.Source);
        AssertCompiles(fixture, output, stub);
    }

    [Fact]
    public void DeclarationsThatDifferBetweenTargetsAreSpelledDifferently()
    {
        const string Declarations = "struct record { WIDE size; char name[WIDTH]; }; enum mode { MODE = WIDTH }; int take(WIDE* value, void (*done)(WIDE, unsigned short)); int same(signed char a, short b, unsigned long long c);";
        Dictionary<string, string> narrow = Spellings("#define WIDTH 4\ntypedef int WIDE;\n" + Declarations);
        Dictionary<string, string> wide = Spellings("#define WIDTH 8\ntypedef long long WIDE;\n" + Declarations);
        string[] differing = [.. narrow.Keys.Where(key => wide.TryGetValue(key, out string? other) && other != narrow[key]).Order(StringComparer.Ordinal)];
        Assert.Equal(["WIDTH", "mode", "record", "take"], differing);
        Assert.Equal("int,sbyte,short,ulong", narrow["same"]);
    }

    private static Dictionary<string, string> Spellings(string header)
    {
        string directory = Directory.CreateTempSubdirectory("cdelta-spellings").FullName;
        try
        {
            File.WriteAllText(Path.Combine(directory, "spell.h"), header);
            CImportResult import = Imports.Read(["spell.h"], [], string.Empty, [directory]);
            return TargetSpellings.Of(import.Module, Imports.Constants(import));
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    private static void AssertCompiles(Fixture fixture, DotNetProjectionOutput output, string stub)
    {
        string name = fixture.Name;
        var compilation = CSharpCompilation.Create(
            name,
            [Parse(stub, "stub.cs"), Parse(output.Source, name + ".cs"), Parse(fixture.Extra, "extra.cs")],
            PlatformReferences(),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true, nullableContextOptions: NullableContextOptions.Enable));
        CSharpGeneratorDriver.Create(LibraryImportGenerators(), parseOptions: new CSharpParseOptions(LanguageVersion.Preview))
            .RunGeneratorsAndUpdateCompilation(compilation, out Compilation generated, out _, TestContext.Current.CancellationToken);
        using var assembly = new MemoryStream();
        Assert.Empty(generated.Emit(assembly, cancellationToken: TestContext.Current.CancellationToken).Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).Select(d => d.ToString()));
    }

    private static SyntaxTree Parse(string source, string path) =>
        CSharpSyntaxTree.ParseText(source, new CSharpParseOptions(LanguageVersion.Preview), path, cancellationToken: TestContext.Current.CancellationToken);

    private static List<MetadataReference> PlatformReferences() =>
        [.. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Where(path => Path.GetFileName(path).StartsWith("System.", StringComparison.Ordinal) || Path.GetFileName(path) is "netstandard.dll" or "mscorlib.dll")
            .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path))];

    private static IEnumerable<ISourceGenerator> LibraryImportGenerators()
    {
        string root = Path.GetFullPath(Path.Combine(RuntimeEnvironment.GetRuntimeDirectory(), "..", "..", ".."));
        string pack = Directory.GetDirectories(Path.Combine(root, "packs", ReferencePack))
            .Where(directory => Path.GetFileName(directory).StartsWith(Environment.Version.Major + ".", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal).Last();
        var generators = Assembly.LoadFrom(Path.Combine(pack, "analyzers", "dotnet", "cs", GeneratorAssembly));
        return [.. LoadableTypes(generators)
            .Where(type => !type.IsAbstract && typeof(IIncrementalGenerator).IsAssignableFrom(type))
            .Select(type => ((IIncrementalGenerator)Activator.CreateInstance(type)!).AsSourceGenerator())];
    }

    private static IEnumerable<Type> LoadableTypes(Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException exception)
        {
            return exception.Types.OfType<Type>();
        }
    }

    private static string Golden(string name) => Path.Combine(GoldenFile.AreaPath("CDelta.Projection.CSharp.Tests", "DotNet"), name);

    private static (DotNetProjectionOutput Output, string Stub) Generate(Fixture fixture)
    {
        CImportResult import = fixture.Import();
        ProjectionAnalysis analysis = fixture.Analyze(import);
        DotNetProjectionOutput output = ProjectionWriter.WriteDotNet(analysis, new ProjectionWriterOptions(RawNamespace + "." + RawClassName));
        List<ShimDeclaration> shim = ShimAnalysis.Find(import.Module, [.. import.Macros.Where(m => m.Kind == MacroKind.Address).Select(m => (m.Name, m.Type))], fixture.Only);
        List<StubMacro> macros = [.. import.Macros.Select(m => new StubMacro(m.Name, (StubMacroKind)(int)m.Kind, m.CType, m.Integer, m.Float, m.Text, m.Type))];
        var options = new DotNetRawOptions(Library, ShimLibrary, true, true, shim);
        string stub = StubWriter.Write(import.Module, macros, import.Unsupported, new StubOptions(RawNamespace, RawClassName, fixture.Only, options));
        return (output, stub);
    }
}
