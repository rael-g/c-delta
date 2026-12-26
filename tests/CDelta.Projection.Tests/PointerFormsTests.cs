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

    [Fact]
    public void AReturnedSequenceIsASpanWhoseCountLeavesTheSignatureWhenItIsAnOutput()
    {
        ProjectionAnalysis analysis = Analyze();
        FunctionShape list = Shape(analysis, "pt_list");
        Assert.Equal(ReturnRole.Sequence, list.Return);
        Assert.True(list.ReturnConst);
        Assert.Equal(ParamRole.ReturnCount, list.Params[0].Role);
        Assert.Equal(ParamRole.Plain, Shape(analysis, "pt_cells").Params[0].Role);
        Assert.Contains(new Refusal("pt_loose", "ann.sequence"), analysis.Refusals);
        TableShape shelf = analysis.Tables[analysis.TableOf("pt_shelf")];
        Assert.Equal(ReturnRole.Sequence, shelf.Slots.Single(slot => slot.Field == "items").Shape.Return);
        Assert.True(shelf.Implementable);
    }

    [Fact]
    public void ATypedOutputIsAPointerOverTheTypeTheCallerChooses()
    {
        ProjectionAnalysis analysis = Analyze();
        FunctionShape buffer = Shape(analysis, "pt_buffer");
        Assert.Equal(ParamRole.Out, buffer.Params[0].Role);
        Assert.True(buffer.Params[0].TypedOut);
        Assert.True(buffer.IsTyped);
        Assert.True(analysis.Tables[analysis.TableOf("pt_shelf")].Implementable);
    }

    [Fact]
    public void AnOutputStructPointerIsProjectedOnlyWhenItSaysWhoseMemoryItIs()
    {
        ProjectionAnalysis analysis = Analyze();
        ParamShape lent = Shape(analysis, "pt_lend").Params[0];
        Assert.Equal(ParamRole.Out, lent.Role);
        Assert.DoesNotContain(analysis.Refusals, refusal => refusal.Key == "pt_lend");
        Assert.True(lent.PointerOut);
        Assert.False(Shape(analysis, "pt_lend").IsTyped);
        Assert.Contains(new Refusal("pt_keep", ProjectionAnalyzer.ReasonRawPointer), analysis.Refusals);
    }

    [Fact]
    public void ASequenceOfTablesIsASpanOfInterfaceValues()
    {
        ProjectionAnalysis analysis = Analyze();
        FunctionShape sum = Shape(analysis, "pt_sum");
        Assert.Equal(ParamRole.TableSequence, sum.Params[0].Role);
        Assert.Equal(ParamRole.Count, sum.Params[1].Role);
        Assert.True(analysis.Tables[analysis.TableOf("pt_wall")].Implementable);
    }

    [Fact]
    public void AnOwnerEndedBySlotHoldsTheTableThatGaveIt()
    {
        ProjectionAnalysis analysis = Analyze();
        OwnerInfo item = analysis.Owners[analysis.OwnerOf("pt_item")];
        Assert.Equal("pt_store", item.SlotTable);
        Assert.Equal("drop", item.Release);
        TableShape store = analysis.Tables[analysis.TableOf("pt_store")];
        Assert.Equal(["take", "open", "drop"], store.Slots.Select(slot => slot.Field));
        Assert.Equal("drop", store.Slots.Last().Field);
        Assert.True(store.Implementable);
    }

    private static ProjectionAnalysis Analyze() => Fixtures.Pointers.Analyze(Fixtures.Pointers.Import());

    private static FunctionShape Shape(ProjectionAnalysis analysis, string key) => analysis.Functions.Single(f => f.Key == key);
}
