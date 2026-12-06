using CDelta.Diagnostics;
using CDelta.Ir;
using CDelta.Tests;

namespace CDelta.Core.Tests;

public sealed class CorePipelineTests
{
    private static Module Run(BuildMode mode, SafetyOverride safety = SafetyOverride.Default)
    {
        Module lowered = LoweredPrograms.DivideAndMain(safety);
        TargetTable.TryGet("x86_64-linux-gnu", out Target target);
        var bag = new DiagnosticBag();
        Module? final = CorePipeline.Run(lowered, new DictionaryBodyProvider(lowered), new CoreOptions(mode, target), bag);

        Assert.False(bag.HasError);
        return final!;
    }

    private static void AssertGolden(string name, Module module)
    {
        string path = Path.Combine(GoldenFile.AreaPath("CDelta.Core.Tests", "Passes"), name + ".ir");
        GoldenFile.AssertMatches(path, IrPrinter.Print(module).Replace(GoldenFile.RepositoryRoot(), "$ROOT"));
    }

    [Fact]
    public void DebugTrapsAndChecks() => AssertGolden("debug", Run(BuildMode.Debug));

    [Fact]
    public void ReleaseFastWrapsButStillChecksDivision() => AssertGolden("release-fast", Run(BuildMode.ReleaseFast));

    [Fact]
    public void SafetyOverrideTurnsChecksOffInDebug() => AssertGolden("safety-off", Run(BuildMode.Debug, SafetyOverride.Off));

    [Fact]
    public void OnlyReachableFunctionsRemain()
    {
        Module final = Run(BuildMode.Debug);

        Assert.DoesNotContain(final.Functions, f => final.Text(f.Key) == "Sample.Program.Unused");
        Assert.Contains(final.Functions, f => final.Text(f.Key) == "synthetic:main");
    }

    [Fact]
    public void ResultIsFinalAndVerifies()
    {
        Module final = Run(BuildMode.Debug);

        Assert.Equal(ModuleStage.Final, final.Stage);
        Assert.False(IrVerifier.Verify(final, ModuleStage.Final).HasError);
    }

    [Fact]
    public void CopiesAnEnumWhoseAttributeNamesItself()
    {
        Module lowered = LoweredPrograms.DivideAndMain();
        var builder = new ModuleBuilder(lowered);
        SourceId source = builder.AddSource("$ROOT/Status.cs", "Status.cs");
        var span = new SourceSpan(source, 1, 1);
        var origin = Origin.FromSource(lowered.Intern("csharp"));
        TypeId i32 = builder.Primitive(TypeKind.I32);
        EnumId status = builder.DeclareEnum("Sample.Status", "Sample.Status", span, origin, i32, true, [("Ok", 0), ("Failed", 1)]);
        TypeId statusType = builder.EnumType(status);
        lowered.Enums[status.Index] = lowered.Enums[status.Index] with
        {
            ExportName = lowered.Intern("Status"),
            Attributes = builder.AppendAttribute(lowered.Enums[status.Index].Attributes, "ann.status", [("type", builder.TypeConstant(statusType)), ("success", builder.TextConstant("zero"))]),
        };
        TargetTable.TryGet("x86_64-linux-gnu", out Target target);
        var bag = new DiagnosticBag();

        Module? final = CorePipeline.Run(lowered, new DictionaryBodyProvider(lowered), new CoreOptions(BuildMode.Debug, target), bag);

        Assert.False(bag.HasError, string.Join("\n", bag.Items.Select(i => i.Code + " " + string.Join(",", i.Notes.Select(n => n.Text)))));
        Assert.Contains(final!.Enums, e => final.Text(e.Key) == "Sample.Status" && e.Attributes.Count == 1);
    }
}
