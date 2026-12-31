namespace CDelta.Projection.Tests;

public sealed class SizedFormsTests
{
    [Fact]
    public void ASizedStructPassedByValueOrByConstPointerIsACopyWithItsSize()
    {
        ProjectionAnalysis analysis = Analyze(Fixtures.Sized);
        Assert.All(["sz_take", "sz_copy", "sz_maybe", "sz_chain"], key => Assert.True(Shape(analysis, key).Params[0].Sized));
        Assert.Equal(ParamRole.Tagged, Shape(analysis, "sz_chain").Params[0].Role);
        Assert.False(Shape(analysis, "sz_read").Params[0].Sized);
        Assert.Equal(ReturnRole.Plain, Shape(analysis, "sz_make").Return);
        Assert.Equal(ReturnRole.Ref, Shape(analysis, "sz_peek").Return);
        Assert.Equal(ParamRole.Dropped, Shape(analysis, "sz_drop").Params[0].Role);
    }

    [Fact]
    public void ASizedStructPassedAnotherWayIsRefused()
    {
        ProjectionAnalysis analysis = Analyze(Fixtures.Sized);
        Assert.All(
            ["sz_edit", "sz_poke", "sz_sum", "sz_wrap", "sz_odd_take", "sz_hooked.run", "sz_many", "sz_link"],
            key => Assert.Contains(new Refusal(key, ProjectionAnalyzer.ReasonSize), analysis.Refusals));
    }

    [Fact]
    public void AStructWhoseSizeFieldIsNotAnIntegerIsRefused()
    {
        ProjectionAnalysis analysis = Analyze(Fixtures.Sized);
        Assert.Contains(new Refusal("sz_odd", ProjectionAnalyzer.ReasonSize), analysis.Refusals);
        Assert.DoesNotContain(analysis.Structs, shape => shape.Key == "sz_odd");
    }

    private static ProjectionAnalysis Analyze(Fixture fixture) => fixture.Analyze(fixture.Import());

    private static FunctionShape Shape(ProjectionAnalysis analysis, string key) => analysis.Functions.Single(f => f.Key == key);
}
