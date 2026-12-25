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
        Assert.Equal([ReturnRole.Ref, ReturnRole.Ref], shelf.Slots.Select(slot => slot.Shape.Return));
        Assert.True(shelf.Implementable);
    }

    private static ProjectionAnalysis Analyze() => Fixtures.Pointers.Analyze(Fixtures.Pointers.Import());

    private static FunctionShape Shape(ProjectionAnalysis analysis, string key) => analysis.Functions.Single(f => f.Key == key);
}
