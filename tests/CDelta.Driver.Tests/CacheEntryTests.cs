using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using CDelta.Core;
using CDelta.Core.Hooks;
using CDelta.Diagnostics;
using CDelta.Driver;
using CDelta.Frontend.CSharp;
using CDelta.Ir;
using CDelta.Toolchain;

namespace CDelta.Driver.Tests;

public sealed class CacheEntryTests
{
    private const int HashSize = 32;
    private const int WideSize = 16;

    private static (string Directory, BuildResult Result) Build(string source)
    {
        string directory = Directory.CreateTempSubdirectory("cdelta-entry").FullName;
        string path = Path.Combine(directory, "Program.csz");
        File.WriteAllText(path, source);
        return (directory, Rebuild(directory));
    }

    private static BuildResult Rebuild(string directory)
    {
        var options = new CompilerOptions([Path.Combine(directory, "Program.csz")], "x86_64-linux-gnu", "Debug", Path.Combine(directory, "out"), "auto", false, null, false, false, CheckOnly: true);
        Func<string, string?> environment = BuildPaths.WithCache(Environment.GetEnvironmentVariable, Path.Combine(directory, "cache"));
        return new BuildPipeline(new ProcessRunner(), environment).Build(options);
    }

    private static List<byte[]> Payloads(string directory, string cache) =>
    [
        .. Directory.EnumerateDirectories(directory, cache, SearchOption.AllDirectories)
            .SelectMany(Directory.EnumerateFiles)
            .Where(file => Path.GetFileName(file).Length == HashSize * 2)
            .Select(file => File.ReadAllBytes(file)[HashSize..]),
    ];

    private static void Int(List<byte> output, int value)
    {
        Span<byte> bytes = stackalloc byte[sizeof(int)];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, value);
        output.AddRange(bytes);
    }

    private static void Text(List<byte> output, string value)
    {
        Int(output, Encoding.UTF8.GetByteCount(value));
        output.AddRange(Encoding.UTF8.GetBytes(value));
    }

    [Fact]
    public void AComptimeEntryIsWrittenInTheEncodingOfTheBinaryIr()
    {
        (string directory, BuildResult result) = Build("static class P { static readonly int Total = Twice(21); static int Twice(int v) => v + v; static int Main() => Total; }");

        Assert.Equal(0, result.ExitCode);
        var expected = new List<byte>();
        Int(expected, 0);
        Int(expected, (int)ConstKind.Int);
        Int(expected, (int)TypeKind.I32);
        Int(expected, (int)TypeFlags.None);
        Int(expected, 0);
        Int(expected, 0);
        Span<byte> value = stackalloc byte[WideSize];
        BinaryPrimitives.WriteInt128LittleEndian(value, 42);
        expected.AddRange(value);
        Assert.Contains(Payloads(directory, "comptime"), payload => payload.SequenceEqual(expected));
    }

    [Fact]
    public void ASecondBuildAddsNoComptimeEntryWhenAnEarlierResultLaidOutAStruct()
    {
        (string directory, BuildResult result) = Build(
            "struct Pair { public int Left; public int Right; } static class P { static readonly int First = Sum(1); static readonly int Second = Sum(2); static int Sum(int v) { Pair pair = default; pair.Left = v; pair.Right = v; return pair.Left + pair.Right; } static int Main() => First + Second; }");
        Assert.Equal(0, result.ExitCode);
        int stored = Payloads(directory, "comptime").Count;

        BuildResult second = Rebuild(directory);

        Assert.Equal(0, second.ExitCode);
        Assert.Equal(stored, Payloads(directory, "comptime").Count);
    }

    [Fact]
    public void AComptimeResultIsComputedAgainWhenTheHeaderChangesTheLayoutOfAStruct()
    {
        string directory = Directory.CreateTempSubdirectory("cdelta-entry").FullName;
        string header = Path.Combine(directory, "api.h");
        File.WriteAllText(header, "struct item { int value; };\n");
        File.WriteAllText(
            Path.Combine(directory, "Program.csz"),
            "using CDelta; [Import(\"api.h\", IncludeDirs = [\".\"])] static partial class Api; static unsafe class P { static readonly int Width = Measure(); static int Measure() { Api.item* items = stackalloc Api.item[2]; return (int)((byte*)(items + 1) - (byte*)items); } static int Main() => Width; }");
        Assert.Equal(0, Rebuild(directory).ExitCode);
        int stored = Payloads(directory, "comptime").Count;

        File.WriteAllText(header, "struct __attribute__((aligned(16))) item { int value; };\n");
        BuildResult second = Rebuild(directory);

        Assert.Equal(0, second.ExitCode);
        Assert.Equal(stored + 1, Payloads(directory, "comptime").Count);
    }

    [Fact]
    public void AHookEntryIsWrittenInTheEncodingOfTheBinaryIr()
    {
        const string Added = "partial struct Pair { public int Right; }";
        (string directory, BuildResult result) = Build(
            "partial struct Pair { public int Left; } static class P { [CompilationHook] static void Generate(Compilation compilation, SourceOutput sources, DiagnosticOutput diagnostics) { sources.Add(\"Pair\", \"" + Added + "\"u8); } static void Main() { } }");

        Assert.Equal(0, result.ExitCode);
        var expected = new List<byte>();
        Text(expected, string.Empty);
        Int(expected, 1);
        Text(expected, "Pair");
        Text(expected, Added);
        Int(expected, 0);
        Assert.Equal(expected, Assert.Single(Payloads(directory, BuildPaths.HooksDirectory)));
    }

    [Fact]
    public void AHookThatEmbedsAFileIsCachedByItsContent()
    {
        const string Source = "static class P { [CompilationHook] static void Check(Compilation compilation, DiagnosticOutput diagnostics) { diagnostics.Report(\"NT0001\"u8, Severity.Warning, compilation.Types[0].Location, Embed(\"note.txt\")); } static void Main() { } }";
        string directory = Directory.CreateTempSubdirectory("cdelta-entry").FullName;
        File.WriteAllText(Path.Combine(directory, "Program.csz"), Source);
        File.WriteAllText(Path.Combine(directory, "note.txt"), "first");

        BuildResult first = Rebuild(directory);
        Assert.Equal(0, first.ExitCode);
        Assert.Contains(first.Messages, message => message.EndsWith("NT0001: first", StringComparison.Ordinal));
        byte[] stored = Assert.Single(Payloads(directory, BuildPaths.HooksDirectory));

        File.WriteAllText(Path.Combine(directory, "note.txt"), "other");
        BuildResult second = Rebuild(directory);
        Assert.Contains(second.Messages, message => message.EndsWith("NT0001: other", StringComparison.Ordinal));
        Assert.NotEqual(stored, Assert.Single(Payloads(directory, BuildPaths.HooksDirectory)));
    }

    [Fact]
    public void TheIdentityOfAHookStartsWithTheCompilerOfTheHostAndWritesLowercaseHex()
    {
        const string Source = "static class P { [CompilationHook] static void Check(Compilation compilation, DiagnosticOutput diagnostics) { } static void Main() { } }";
        byte[] contents = [1, 2, 3];
        var diagnostics = new DiagnosticBag();
        string corelib = LibraryLocator.Corelib(Environment.GetEnvironmentVariable);
        CSharpFrontend frontend = new CSharpProject([new SourceInput("/p/Program.csz", "Program.csz", Source)], corelib, "app", [], default).Bind(diagnostics);
        Assert.True(frontend.DeclareHooks(false));
        Assert.True(TargetTable.TryGet("x86_64-linux-gnu", out Target target));
        var identities = new List<(string Key, string Text)>();
        var options = new CoreOptions(BuildMode.Debug, target, Compiler: "the compiler", Identified: (key, text) => identities.Add((key, text)));
        var cache = new HookCaching(Directory.CreateTempSubdirectory("cdelta-entry").FullName, "sources");

        HookRunner.Run(frontend.Module, frontend, options, HookKind.Check, [new HookInput("data.txt", "/sample/data.txt", contents)], cache, diagnostics);

        (string key, string text) = Assert.Single(identities);
        Assert.StartsWith("the compiler\n", text, StringComparison.Ordinal);
        Assert.Contains("data.txt\0" + Convert.ToHexStringLower(SHA256.HashData(contents)), text, StringComparison.Ordinal);
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text))), key);
    }

    [Fact]
    public void TheSourcesHashOfAHookThatAsksForReferencesIsLowercaseHex()
    {
        (string directory, BuildResult result) = Build(
            "static class P { [CompilationHook] static void Check(Compilation compilation, DiagnosticOutput diagnostics) { _ = compilation.References(compilation.Types[0]).Length; } static void Main() { } }");

        Assert.Equal(0, result.ExitCode);
        byte[] payload = Assert.Single(Payloads(directory, BuildPaths.HooksDirectory));
        string sources = Encoding.UTF8.GetString(payload, sizeof(int), BinaryPrimitives.ReadInt32LittleEndian(payload));
        Assert.Matches("^[0-9a-f]{64}$", sources);
    }
}
