namespace CDelta.Projection.Tests;

public sealed class PointerFormsTests
{
    [Fact]
    public void AReturnedStructPointerIsAReference()
    {
        ProjectionAnalysis analysis = Analyze();
        Assert.Equal(ReturnRole.Ref, Shape(analysis, "pt_origin").Return);
        Assert.False(Shape(analysis, "pt_origin").ReturnConst);
        Assert.True(Shape(analysis, "pt_unit").ReturnConst);
        Assert.True(Shape(analysis, "pt_find").ReturnOptional);
        Assert.Equal(ReturnRole.Table, Shape(analysis, "pt_shelf_open").Return);
        TableShape shelf = analysis.Tables[analysis.TableOf("pt_shelf")];
        Assert.Equal([ReturnRole.Ref, ReturnRole.Ref], shelf.Slots.Take(2).Select(slot => slot.Shape.Return));
        Assert.True(shelf.Implementable);
    }

    [Fact]
    public void AnOptionalConstStructPointerIsAnOptionalValue()
    {
        ProjectionAnalysis analysis = Analyze();
        Assert.Equal(ParamRole.OptionalRef, Shape(analysis, "pt_weigh").Params[0].Role);
        TableShape shelf = analysis.Tables[analysis.TableOf("pt_shelf")];
        Assert.Equal(ParamRole.OptionalRef, shelf.Slots.Single(slot => slot.Field == "weigh").Shape.Params[1].Role);
        Assert.True(shelf.Implementable);
    }

    [Fact]
    public void AnOutputTextIsProjectedAsAReturnedOne()
    {
        ProjectionAnalysis analysis = Analyze();
        ParamShape name = Shape(analysis, "pt_name").Params[0];
        Assert.Equal(ParamRole.Out, name.Role);
        Assert.True(name.Text);
        Assert.True(Shape(analysis, "pt_read").Params[0].Optional);
        TableShape sign = analysis.Tables[analysis.TableOf("pt_sign")];
        Assert.Equal("text return", sign.Slots.Single().ReverseRefusal);
    }

    private static ProjectionAnalysis Analyze() => Fixtures.Pointers.Analyze(Fixtures.Pointers.Import());

    private static FunctionShape Shape(ProjectionAnalysis analysis, string key) => analysis.Functions.Single(f => f.Key == key);
}
