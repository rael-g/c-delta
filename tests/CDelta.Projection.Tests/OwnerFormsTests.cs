using CDelta.Tests;

namespace CDelta.Projection.Tests;

public sealed class OwnerFormsTests
{
    private const string Tables = """
        ow_status ann.status(type: ow_status, success: OW_OK)
        ow_alpha ann.table(self: self)
        ow_beta ann.table(self: self)
        ow_alpha.take ann.owned(release: drop)
        ow_beta.take ann.owned(release: drop)

        """;

    [Theory]
    [InlineData("ow_make ann.owned(release: ow_free)", new[] { "Pix", "AlphaPix", "BetaPix" })]
    [InlineData("", new[] { "AlphaPix", "BetaPix" })]
    public void EachReleaseThatEndsAStructHasItsOwner(string function, string[] names)
    {
        ProjectionAnalysis analysis = Analyze(function);
        Assert.Equal(names, Enumerable.Range(0, analysis.Owners.Count).Select(analysis.OwnerName));
    }

    [Fact]
    public void APlainPointerIsTheOwnerThatKeepsTheStructsName()
    {
        ProjectionAnalysis analysis = Analyze("ow_make ann.owned(release: ow_free)");
        Assert.True(analysis.Functions.Single(function => function.Key == "ow_show").IsProjected);
    }

    [Fact]
    public void APlainPointerBetweenSeveralSlotOwnersIsRaw()
    {
        ProjectionAnalysis analysis = Analyze(string.Empty);
        Assert.Contains(new Refusal("ow_show", "raw pointer"), analysis.Refusals);
    }

    [Fact]
    public void AStructWithOneReleaseKeepsItsName()
    {
        ProjectionAnalysis analysis = Fixture(Tables.Replace("ow_beta.take ann.owned(release: drop)", string.Empty, StringComparison.Ordinal)).Run();
        Assert.Equal(["Pix"], Enumerable.Range(0, analysis.Owners.Count).Select(analysis.OwnerName));
    }

    private static ProjectionAnalysis Analyze(string function) => Fixture(Tables + function).Run();

    private static Fixture Fixture(string manifest) => new(
        "owners",
        "Owners",
        ["owners.h"],
        [],
        manifest,
        "prefix ow_ OW_",
        [Path.Combine(GoldenFile.RepositoryRoot(), "tests", "CDelta.Projection.Tests", "Headers")]);
}

internal static class FixtureRun
{
    public static ProjectionAnalysis Run(this Fixture fixture) => fixture.Analyze(fixture.Import());
}
