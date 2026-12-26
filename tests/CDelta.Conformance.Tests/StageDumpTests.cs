using CDelta.Ir;

namespace CDelta.Conformance.Tests;

public sealed class StageDumpTests
{
    public static IEnumerable<TheoryDataRow<string, string, string>> Cases()
    {
        var rows = (StageDumps.Wanted ? CaseDiscovery.ComparedOnly() : [])
            .Select(c => new TheoryDataRow<string, string, string>(c.RelativePath, c.Mode, c.Target))
            .ToList();
        return rows.Count > 0 ? rows : [new TheoryDataRow<string, string, string>(string.Empty, string.Empty, string.Empty)];
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void DumpsTheStagesOfACaseThatIsNotRun(string relativePath, string mode, string target)
    {
        if (relativePath.Length == 0)
        {
            return;
        }

        string directory = Directory.CreateTempSubdirectory("cdelta-dumps").FullName;
        var elapsed = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            (_, IReadOnlyList<string> instantiation) = StageDumps.Build(Path.Combine(CaseDiscovery.Root(), relativePath), mode, target, directory, true);
            StageDumps.Copy(relativePath, mode, target, directory, instantiation);
        }
        finally
        {
            Directory.Delete(directory, true);
            CaseTimes.Record(elapsed.Elapsed, $"stage dumps {relativePath} {mode} {target}");
        }
    }

    [Fact]
    public void WritesTheBinaryOfEveryGoldenFile() => StageDumps.WriteGoldenBinaries();

    [Fact]
    public void WritesARecordOfEveryRequestKind()
    {
        byte[] written = ProviderRecordWriter.Write(HandBuiltRecord.EveryRequestKind());

        ProviderRecord? read = ProviderRecordReader.Read(written);

        Assert.NotNull(read);
        Assert.Equal(Enum.GetValues<RequestKind>(), read.Exchanges.Select(exchange => exchange.Request.Kind));
        Assert.Equal(written, ProviderRecordWriter.Write(read));
        StageDumps.WriteHandBuiltRecord(written);
    }
}
