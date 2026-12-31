using System.Diagnostics;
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
    public void TheRawStructsOfBitFieldsHaveTheLayoutOfC()
    {
        const string Probe = """
            namespace Imports
            {
                public static unsafe class Probe
                {
                    public static string Run()
                    {
                        C.holder given = default;
                        C.fill(&given);
                        C.holder written = default;
                        written.mark = 1;
                        written.sizes.tag = 5;
                        written.sizes.wide = 21;
                        written.sizes.half = 301;
                        written.sizes.last = 0x123456789UL;
                        written.after.lead = 2;
                        written.after.rest = -7;
                        written.before.head = -12345;
                        written.before.tail = 3;
                        written.tones.tone = C.tone.TONE_HIGH;
                        written.tones.set = true;
                        written.tones.level = 1234;
                        written.crowded.low = 19;
                        written.crowded.high = 0xABCDEF012345678UL;
                        written.small.value = 0xABCDE;
                        written.gaps.first = 6;
                        written.gaps.second = 7;
                        written.gaps.low = 2;
                        written.gaps.high = 3;
                        written.spaced.first = 8;
                        written.spaced.second = 9;
                        written.signs.below = -3;
                        written.signs.above = 30;
                        written.unsigns.above = 12;
                        written.unsigns.below = -2;
                        written.end = 4;
                        C.holder echoed = C.echo(written);
                        C.sizes sizes = C.same_sizes(written.sizes);
                        return string.Join(" ", sizeof(C.holder) == C.size_of_holder(), C.matches(&written), C.matches(&echoed),
                            sizes.tag, sizes.wide, sizes.half, sizes.last, given.after.rest, given.before.head, given.before.tail,
                            given.tones.tone, given.tones.set, given.tones.level, given.crowded.low, given.crowded.high, given.small.value,
                            sizeof(C.gaps), sizeof(C.spaced), given.gaps.second, given.gaps.high, given.spaced.second, given.end,
                            given.signs.below, given.signs.above, given.unsigns.above, given.unsigns.below);
                    }
                }
            }
            """;
        Assert.SkipUnless(OperatingSystem.IsLinux(), "the C side is built as a Linux shared library");
        string headers = Path.Combine(AppContext.BaseDirectory, "Headers");
        var fixture = new Fixture("bits", "Bits", ["bits.h"], [], string.Empty, "# default policy", [headers], Probe);
        (DotNetProjectionOutput output, string stub) = Generate(fixture);

        Assert.Equal(
            "True 1 1 5 21 301 4886718345 -7 -12345 3 TONE_HIGH True 1234 19 773738358679819896 703710 12 5 7 3 9 4 -3 30 12 -2",
            RunAgainstC(fixture, output, stub, Path.Combine(headers, "bits.c")));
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

    private static string RunAgainstC(Fixture fixture, DotNetProjectionOutput output, string stub, string source)
    {
        string directory = Directory.CreateTempSubdirectory("cdelta-raw").FullName;
        try
        {
            string library = Path.Combine(directory, "lib" + Library + ".so");
            using (var compiler = Process.Start("clang", ["-shared", "-fPIC", "-o", library, source]))
            {
                compiler.WaitForExit();
                Assert.Equal(0, compiler.ExitCode);
            }

            var assembly = Assembly.Load(AssertCompiles(fixture, output, stub));
            nint handle = NativeLibrary.Load(library);
            NativeLibrary.SetDllImportResolver(assembly, (_, _, _) => handle);
            return (string)assembly.GetType(RawNamespace + ".Probe")!.GetMethod("Run")!.Invoke(null, null)!;
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    private static byte[] AssertCompiles(Fixture fixture, DotNetProjectionOutput output, string stub)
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
        return assembly.ToArray();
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
