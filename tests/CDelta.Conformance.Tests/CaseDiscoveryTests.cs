namespace CDelta.Conformance.Tests;

public sealed class CaseDiscoveryTests : IDisposable
{
    private const string Host = "x86_64-linux-gnu";
    private const string Foreign = "aarch64-linux-gnu";
    private readonly string _root = Directory.CreateTempSubdirectory("cdelta-discovery").FullName;

    public CaseDiscoveryTests()
    {
        File.WriteAllText(Path.Combine(_root, "plain.csz"), "");
        File.WriteAllText(Path.Combine(_root, "wide.csz"), "");
        File.WriteAllText(Path.Combine(_root, "wide.targets"), $"native {Foreign} x86_64-windows-gnu");
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private string[] Targets(string? targetFilter, bool full) =>
        [.. CaseDiscovery.Discover(_root, Host, null, targetFilter, null, full).Select(c => c.Target).Distinct(StringComparer.Ordinal)];

    [Fact]
    public void TheCiLevelRunsTheHostOnly() =>
        Assert.Equal([Host], Targets(null, full: false));

    [Fact]
    public void TheFullLevelRunsTheForeignTargetsACaseLists() =>
        Assert.Equal(
            new[] { Host, Foreign, "x86_64-windows-gnu" }.Order(StringComparer.Ordinal),
            Targets(null, full: true).Order(StringComparer.Ordinal));

    [Fact]
    public void AskingForATargetRunsItAtTheCiLevel() =>
        Assert.Equal([Foreign], Targets(Foreign, full: false));
}
