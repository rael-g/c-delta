namespace CDelta.Projection.Tests;

public sealed class ViewFormsTests
{
    [Fact]
    public void ASequenceOfPointersToAStructThatCGivesIsAView()
    {
        ProjectionAnalysis analysis = Analyze(Fixtures.Views);
        Assert.All(["vw_list", "vw_first", "vw_cells", "vw_read_only", "vw_writable"], key => Assert.Equal(ReturnRole.View, Shape(analysis, key).Return));
        Assert.Equal(ParamRole.ReturnCount, Shape(analysis, "vw_list").Params[0].Role);
        Assert.Equal(ParamRole.Plain, Shape(analysis, "vw_first").Params[0].Role);
        Assert.True(Shape(analysis, "vw_fill").Params[0].View);
        Assert.Equal(ParamRole.ReturnCount, Shape(analysis, "vw_fill").Params[1].Role);
        Assert.Equal(ParamRole.Plain, Shape(analysis, "vw_counted").Params[1].Role);
        Assert.True(Shape(analysis, "vw_query").Params[0].View);
    }

    [Fact]
    public void ASequenceOfPointersToAStructThatIsNotGivenByCIsRefused()
    {
        ProjectionAnalysis analysis = Analyze(Fixtures.Views);
        Assert.All(
            ["vw_take", "vw_array", "vw_loose", "vw_holder", "vw_each"],
            key => Assert.Contains(new Refusal(key, ProjectionAnalyzer.ReasonSequence), analysis.Refusals));
        TableShape table = analysis.Tables[analysis.TableOf("vw_table")];
        Assert.All(table.Slots, slot => Assert.Equal(ProjectionAnalyzer.ReasonSequence, slot.ReverseRefusal));
    }

    private static ProjectionAnalysis Analyze(Fixture fixture) => fixture.Analyze(fixture.Import());

    private static FunctionShape Shape(ProjectionAnalysis analysis, string key) => analysis.Functions.Single(f => f.Key == key);
}
