using CDelta.Diagnostics;
using CDelta.Frontend.C;
using CDelta.Projection.Tests;
using CDelta.Tests;
using CDelta.Toolchain;

namespace CDelta.Projection.Zig.Tests;

public sealed class ZigProjectionWriterTests
{
    private const string Zig = "zig";
    private const string RootFile = "root.zig";
    private const string RawSuffix = ".raw.zig";
    private const string SourceSuffix = ".zig";

    private const string Root = """
        const std = @import("std");

        fn refAll(comptime T: type) void {
            inline for (comptime std.meta.declarations(T)) |declaration| {
                if (@TypeOf(@field(T, declaration.name)) == type) {
                    switch (@typeInfo(@field(T, declaration.name))) {
                        .@"struct", .@"union", .@"enum", .@"opaque" => if (@field(T, declaration.name) != T) refAll(@field(T, declaration.name)),
                        else => {},
                    }
                }
                _ = &@field(T, declaration.name);
            }
        }

        test {
            @setEvalBranchQuota(1000000);
            refAll(@import("RAW"));
            refAll(@import("API"));
        }

        """;

    public static IEnumerable<TheoryDataRow<string>> Names() => Fixtures.All.Select(f => new TheoryDataRow<string>(f.Name));

    [Theory]
    [MemberData(nameof(Names))]
    public void WritesTheRawLayerTheProjectionAndTheRefusals(string name)
    {
        Generated generated = Generate(Fixtures.All.Single(f => f.Name == name));
        GoldenFile.AssertMatches(Golden(name + RawSuffix), generated.Raw);
        GoldenFile.AssertMatches(Golden(name + SourceSuffix), generated.Output.Source);
        GoldenFile.AssertMatches(Golden(name + ".refusals"), generated.Output.Refusals);
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void TheRawLayerAndTheProjectionCompile(string name)
    {
        Generated generated = Generate(Fixtures.All.Single(f => f.Name == name));
        string directory = Directory.CreateTempSubdirectory("cdelta-zig").FullName;
        try
        {
            File.WriteAllText(Path.Combine(directory, generated.RawFile), generated.Raw);
            File.WriteAllText(Path.Combine(directory, generated.File), generated.Output.Source);
            File.WriteAllText(Path.Combine(directory, RootFile), Root.Replace("RAW", generated.RawFile).Replace("API", generated.File));
            ToolResult result = new ProcessRunner().Run(Zig, ["test", "-fno-emit-bin", "-lc", "-target", Imports.Target, "--cache-dir", Path.Combine(directory, "cache"), Path.Combine(directory, RootFile)]);
            Assert.True(result.ExitCode == 0, result.StandardError);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    private sealed record Generated(string Raw, string RawFile, string File, ZigProjectionOutput Output);

    private static string Golden(string name) => Path.Combine(GoldenFile.AreaPath("CDelta.Projection.Zig.Tests", "Projections"), name);

    private static Generated Generate(Fixture fixture)
    {
        CImportResult import = fixture.Import();
        List<ProjectionConstant> constants = Imports.Constants(import);
        List<ShimDeclaration> shim = ShimAnalysis.Find(import.Module, [.. import.Macros.Where(m => m.Kind == MacroKind.Address).Select(m => (m.Name, m.Type))], fixture.Only);
        var raw = new ZigRawLayer(new ZigImport(
            import.Module,
            [.. import.Macros.Select(m => new ZigMacro(m.Name, (ZigMacroKind)(int)m.Kind, m.CType, m.Integer, m.Float, m.Text, m.Type))],
            import.Unsupported,
            shim,
            fixture.Only));
        var diagnostics = new DiagnosticBag();
        ProjectionOptions options = ProjectionOptionsParser.ParseForLanguage((fixture.Name + ".projection", fixture.Options), (string.Empty, string.Empty), import.Module, constants, fixture.Only, diagnostics, true);
        Assert.False(diagnostics.HasError);
        options.RestylesNames = true;
        options.Styles[(int)NameKind.Types] = CaseStyle.Pascal;
        options.Styles[(int)NameKind.Functions] = CaseStyle.Camel;
        options.Styles[(int)NameKind.Members] = CaseStyle.Snake;
        options.Styles[(int)NameKind.Fields] = CaseStyle.Snake;
        options.Styles[(int)NameKind.Parameters] = CaseStyle.Snake;
        foreach (string key in raw.UnavailableTypes)
        {
            options.Unavailable[key] = ProjectionAnalyzer.ReasonLayout;
        }

        ProjectionAnalysis analysis = ProjectionAnalyzer.Analyze(import.Module, constants, options, fixture.Namespace, fixture.Only);
        string file = fixture.Name + SourceSuffix;
        string rawFile = fixture.Name + RawSuffix;
        return new Generated(raw.Write(), rawFile, file, ZigProjectionWriter.Write(analysis, raw, rawFile, true));
    }
}
