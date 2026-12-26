using CDelta.Core;
using CDelta.Diagnostics;
using CDelta.Ir;

namespace CDelta.Conformance.Tests;

internal static class RecordReplay
{
    public static void Check(string recordPath, string instantiatedPath, IReadOnlyList<string> diagnostics)
    {
        byte[] bytes = File.ReadAllBytes(recordPath);
        ProviderRecord? record = ProviderRecordReader.Read(bytes);
        Assert.True(record is not null, $"{recordPath}: the record is not read back");
        Assert.Equal(bytes, ProviderRecordWriter.Write(record));
        RecordedFacts facts = record.Facts;
        var reported = new DiagnosticBag();
        var replay = new ReplayBodyProvider(record, reported);
        var build = new BuildFacts(
            (BuildMode)facts.Mode,
            facts.Target,
            facts.LinkLibC,
            facts.IsTest,
            facts.Options.ToDictionary(option => option.Name, option => new BuildOption(option.Value, option.Type)),
            facts.PackageRoot,
            facts.DependencyRoots is { } roots ? [.. roots.Select(root => new EmbedRoot(root.PackageName, root.Directory))] : null);

        Module instantiated = new Instantiator(record.Module, replay, reported, build).Run(RootsPass.Find(record.Module));

        Assert.Equal(File.ReadAllText(instantiatedPath), IrPrinter.Print(instantiated));
        Assert.Equal(diagnostics, reported.Items.Select(DiagnosticFormatter.Format));
        Assert.True(replay.Finished, $"{recordPath}: the replay leaves requests of the record unasked");
    }
}
