using CDelta.Core;
using CDelta.Core.Hooks;
using CDelta.Diagnostics;
using CDelta.Driver;
using CDelta.Ir;

namespace CDelta.Conformance.Tests;

internal static class RecordReplay
{
    private const string ComptimeName = "comptime";
    private const string CacheSuffix = "-cache";
    private const string IdentitiesSuffix = "-identities";
    private const string CompilerName = "compiler";

    public static void Check(string recordPath, string instantiatedPath, IReadOnlyList<string> diagnostics)
    {
        byte[] bytes = File.ReadAllBytes(recordPath);
        ProviderRecord? record = ProviderRecordReader.Read(bytes);
        Assert.True(record is not null, $"{recordPath}: the record is not read back");
        Assert.Equal(bytes, ProviderRecordWriter.Write(record));
        RecordedFacts facts = record.Facts;
        var reported = new DiagnosticBag();
        var replay = new ReplayBodyProvider(record, reported);
        string directory = Path.GetDirectoryName(recordPath)!;
        var build = new BuildFacts(
            (BuildMode)facts.Mode,
            facts.Target,
            facts.LinkLibC,
            facts.IsTest,
            Options(facts),
            facts.PackageRoot,
            Roots(facts),
            Path.Combine(directory, ComptimeName + CacheSuffix),
            null,
            CompilerIdentity.Current,
            Identities(directory, ComptimeName));

        Module instantiated = new Instantiator(record.Module, replay, reported, build).Run(RootsPass.Find(record.Module));

        Assert.Equal(File.ReadAllText(instantiatedPath), IrPrinter.Print(instantiated));
        Assert.Equal(diagnostics, reported.Items.Select(DiagnosticFormatter.Format));
        Assert.True(replay.Finished, $"{recordPath}: the replay leaves requests of the record unasked");
    }

    public static void CheckHooks(string recordPath)
    {
        byte[] bytes = File.ReadAllBytes(recordPath);
        ProviderRecord? record = ProviderRecordReader.Read(bytes);
        Assert.True(record is not null, $"{recordPath}: the record is not read back");
        Assert.Equal(bytes, ProviderRecordWriter.Write(record));
        RecordedFacts facts = record.Facts;
        RecordedHook hook = facts.Hook!;
        var reported = new DiagnosticBag();
        var replay = new ReplayBodyProvider(record, reported);
        string directory = Path.GetDirectoryName(recordPath)!;
        string name = Path.GetFileNameWithoutExtension(recordPath);
        var options = new CoreOptions(
            (BuildMode)facts.Mode,
            facts.Target,
            BuildOptions: Options(facts),
            PackageRoot: facts.PackageRoot,
            IsTest: facts.IsTest,
            DependencyRoots: Roots(facts),
            LinkLibC: facts.LinkLibC,
            Compiler: CompilerIdentity.Current,
            Identified: Identities(directory, name));
        List<HookInput> inputs = [.. hook.Inputs.Select(input => new HookInput(input.Path, input.FullPath, input.Contents))];
        var cache = new HookCaching(Path.Combine(directory, name + CacheSuffix), hook.SourcesHash);

        IReadOnlyList<HookResult> results = HookRunner.Run(record.Module, replay, options, (HookKind)hook.Kind, inputs, cache, reported);

        Assert.Equal(File.ReadAllBytes(Path.Combine(directory, name + BuildPipeline.HookOutputExtension)), HookOutputText.Print(results));
        Assert.Equal(
            File.ReadAllText(Path.Combine(directory, name + BuildPipeline.HookReportExtension)),
            string.Concat(reported.Items.Select(item => DiagnosticFormatter.Format(item) + "\n")));
        Assert.True(replay.Finished, $"{recordPath}: the replay leaves requests of the record unasked");
    }

    private static Dictionary<string, BuildOption> Options(RecordedFacts facts) =>
        facts.Options.ToDictionary(option => option.Name, option => new BuildOption(option.Value, option.Type));

    private static EmbedRoot[]? Roots(RecordedFacts facts) =>
        facts.DependencyRoots is { } roots ? [.. roots.Select(root => new EmbedRoot(root.PackageName, root.Directory))] : null;

    private static Action<string, string> Identities(string directory, string name)
    {
        File.WriteAllText(Path.Combine(directory, CompilerName), CompilerIdentity.Current);
        string identities = Path.Combine(directory, name + IdentitiesSuffix);
        Directory.CreateDirectory(identities);
        return (key, text) => File.WriteAllText(Path.Combine(identities, key), text);
    }
}
