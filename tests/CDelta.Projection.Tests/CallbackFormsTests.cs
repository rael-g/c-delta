using CDelta.Tests;

namespace CDelta.Projection.Tests;

public sealed class CallbackFormsTests
{
    private static readonly Fixture _callbacks = new(
        "callbacks",
        "Callbacks",
        ["callbacks.h"],
        [],
        """
        cv_status ann.status(type: cv_status, success: CV_OK)
        cv_tab ann.table(self: self)
        cv_cb_fill.1 ann.sequence(count: 2)
        cv_pump ann.table(self: self)
        cv_pump.start.user_data ann.context(callback: fill, index: 0, scope: call)
        cv_pump.play.user_data ann.context(callback: fill, index: 0, scope: owner)
        cv_shelf ann.table(self: self)
        cv_shelf.get.out ann.typed(table)
        cv_shelf.make.out ann.out ann.typed(table)
        cv_shelf.find ann.typed(table)
        cv_store ann.table(self: self)
        cv_store.at ann.typed
        cv_maker ann.table(self: self)
        cv_maker.make.self ann.optional
        cv_maker.make.first ann.out
        cv_maker.make.second ann.out ann.optional
        cv_cb_seq.1 ann.sequence(count: 2)
        cv_cb_out.1 ann.out ann.optional
        cv_cb_out.2 ann.out
        cv_cb_typed.1 ann.typed
        cv_cb_texts.1 ann.text ann.sequence(count: 2)
        cv_cb_line.0 ann.text
        cv_table.user ann.context(callback: fn, index: 0, scope: call)
        cv_seq.user ann.context(callback: fn, index: 0, scope: call)
        cv_out.user ann.context(callback: fn, index: 0, scope: call)
        cv_typed.user ann.context(callback: fn, index: 0, scope: call)
        cv_texts.user ann.context(callback: fn, index: 0, scope: call)
        cv_cb_tabs.1 ann.sequence(count: 2)
        cv_cb_slots.1 ann.sequence(count: 2)
        cv_tabs.user ann.context(callback: fn, index: 0, scope: call)
        cv_slots.user ann.context(callback: fn, index: 0, scope: call)
        cv_cb_names.1 ann.text(depth: 1) ann.sequence(count: 2)
        cv_cb_labels.1 ann.text(depth: 1) ann.sequence(count: 2)
        cv_names.user ann.context(callback: fn, index: 0, scope: call)
        cv_labels.user ann.context(callback: fn, index: 0, scope: call)
        cv_cb_object.1 ann.typed(table)
        cv_cb_objects.1 ann.typed(table)
        cv_cb_objects.2 ann.typed(table)
        cv_object.user ann.context(callback: fn, index: 0, scope: call)
        cv_objects.user ann.context(callback: fn, index: 0, scope: call)
        cv_listener.user ann.context(callback: on, callback: off, index: 0, scope: kept)
        cv_cb_give.1 ann.out ann.owned(release: cv_res_free)
        cv_cb_offer.1 ann.out ann.optional ann.owned(release: cv_res_free)
        cv_give.user ann.context(callback: fn, index: 0, scope: call)
        cv_offer.user ann.context(callback: fn, index: 0, scope: call)
        cv_cb_reply.1 ann.out ann.text
        cv_cb_hand.1 ann.out ann.owned(release: cv_res_free) ann.text
        cv_reply.user ann.context(callback: fn, index: 0, scope: call)
        cv_hand.user ann.context(callback: fn, index: 0, scope: call)
        cv_beside_table.table ann.typed(table)
        cv_beside_table.user ann.context(callback: fn, index: 0, scope: call)
        cv_beside_memory.value ann.typed
        cv_beside_memory.user ann.context(callback: fn, index: 0, scope: call)
        cv_guest ann.table(self: self)
        cv_guest.visit.user ann.context(callback: fn, index: 0, scope: call)
        cv_once.user ann.context(callback: fn, index: 0, scope: once, last: fn)
        cv_deaf.user ann.context(callback: on, index: 0, scope: kept)
        """,
        "prefix cv_ CV_",
        [Path.Combine(GoldenFile.RepositoryRoot(), "tests", "CDelta.Projection.Tests", "Headers")]);

    [Fact]
    public void AParameterOfACallbackTakesTheFormAFunctionParameterTakes()
    {
        ProjectionAnalysis analysis = _callbacks.Analyze(_callbacks.Import());
        Assert.Equal(CallbackParamRole.Table, Parameters(analysis, "cv_table")[1].Role);
        List<CallbackParamShape> sequence = Parameters(analysis, "cv_seq");
        Assert.Equal((CallbackParamRole.Sequence, 2, true), (sequence[1].Role, sequence[1].Count, sequence[1].ConstPointee));
        Assert.Equal(CallbackParamRole.Count, sequence[2].Role);
        List<CallbackParamShape> outputs = Parameters(analysis, "cv_out");
        Assert.Equal((CallbackParamRole.Out, true, ParamShape.None), (outputs[1].Role, outputs[1].Optional, outputs[1].Table));
        Assert.Equal((CallbackParamRole.Out, analysis.TableOf("cv_tab")), (outputs[2].Role, outputs[2].Table));
        Assert.Equal(CallbackParamRole.Typed, Parameters(analysis, "cv_typed")[1].Role);
    }

    [Fact]
    public void ACallbackWithNoContextOrAnUnformedParameterStaysRaw()
    {
        ProjectionAnalysis analysis = _callbacks.Analyze(_callbacks.Import());
        Assert.Contains(new Refusal("cv_line", "raw pointer"), analysis.Refusals);
        Assert.Contains(new Refusal("cv_texts", "raw pointer"), analysis.Refusals);
    }

    [Fact]
    public void ASequenceOfATableHandedToACallbackIsASpanOfItsValues()
    {
        ProjectionAnalysis analysis = _callbacks.Analyze(_callbacks.Import());
        List<CallbackParamShape> tabs = Parameters(analysis, "cv_tabs");
        Assert.Equal((CallbackParamRole.Sequence, analysis.TableOf("cv_tab"), 2, true), (tabs[1].Role, tabs[1].Table, tabs[1].Count, tabs[1].ConstPointee));
        Assert.Equal(CallbackParamRole.Count, tabs[2].Role);
        Assert.False(Parameters(analysis, "cv_slots")[1].ConstPointee);
    }

    [Fact]
    public void ASequenceOfTextsHandedToACallbackIsASpanOfThem()
    {
        ProjectionAnalysis analysis = _callbacks.Analyze(_callbacks.Import());
        List<CallbackParamShape> names = Parameters(analysis, "cv_names");
        Assert.Equal((CallbackParamRole.TextSpan, 2, true), (names[1].Role, names[1].Count, names[1].ConstPointee));
        Assert.Equal(CallbackParamRole.Count, names[2].Role);
        Assert.False(Parameters(analysis, "cv_labels")[1].ConstPointee);
    }

    [Fact]
    public void ATableChosenByTheCallerMakesTheFunctionGenericOverItsCallback()
    {
        ProjectionAnalysis analysis = _callbacks.Analyze(_callbacks.Import());
        Assert.Equal(CallbackParamRole.TypedTable, Parameters(analysis, "cv_object")[1].Role);
        Assert.True(analysis.Functions.Single(function => function.Key == "cv_object").IsTypedTable);
        foreach (string key in new[] { "cv_objects", "cv_beside_table", "cv_beside_memory" })
        {
            Assert.Contains(new Refusal(key, "ann.typed"), analysis.Refusals);
        }
    }

    [Fact]
    public void ATableChosenByTheCallerStaysRefusedInACallbackOfAStructField()
    {
        ProjectionAnalysis analysis = _callbacks.Analyze(_callbacks.Import());
        Assert.Contains(new Refusal("cv_listener.on", "ann.typed"), analysis.Refusals);
    }

    [Fact]
    public void AnOwnedOutputOfACallbackIsTheOwnerItHandsToC()
    {
        ProjectionAnalysis analysis = _callbacks.Analyze(_callbacks.Import());
        CallbackParamShape given = Parameters(analysis, "cv_give")[1];
        Assert.Equal((CallbackParamRole.Out, true), (given.Role, given.Owned));
        Assert.Equal("cv_res", analysis.Owners[given.Owner].Key);
        CallbackParamShape offered = Parameters(analysis, "cv_offer")[1];
        Assert.Equal((CallbackParamRole.Out, true, true), (offered.Role, offered.Owned, offered.Optional));
    }

    [Fact]
    public void ATextACallbackWouldHandBackIsRefusedAsText()
    {
        ProjectionAnalysis analysis = _callbacks.Analyze(_callbacks.Import());
        Assert.Contains(new Refusal("cv_reply", "ann.text"), analysis.Refusals);
        Assert.Contains(new Refusal("cv_hand", "ann.text"), analysis.Refusals);
    }

    [Fact]
    public void ATableChosenByTheCallerIsRefusedInACallbackOfASlotOrKeptPastTheCall()
    {
        ProjectionAnalysis analysis = _callbacks.Analyze(_callbacks.Import());
        Assert.Contains(new Refusal("cv_guest.visit", "ann.typed"), analysis.Tables[analysis.TableOf("cv_guest")].Refused.Concat(analysis.Refusals));
        Assert.Contains(new Refusal("cv_once", "ann.typed"), analysis.Refusals);
    }

    [Fact]
    public void AStructWhoseEveryCallbackIsRefusedReportsTheRefusal()
    {
        ProjectionAnalysis analysis = _callbacks.Analyze(_callbacks.Import());
        Assert.Single(analysis.Refusals, new Refusal("cv_deaf.on", "ann.typed").Equals);
    }

    [Fact]
    public void ASlotThatTakesACallbackIsCalledAndNoStructImplementsItsTable()
    {
        ProjectionAnalysis analysis = _callbacks.Analyze(_callbacks.Import());
        TableShape pump = analysis.Tables[analysis.TableOf("cv_pump")];
        Assert.Equal(["start", "play"], pump.Slots.Select(slot => slot.Field));
        Assert.All(pump.Slots, slot => Assert.Equal("callback", slot.ReverseRefusal));
        Assert.False(pump.Implementable);
    }

    [Fact]
    public void ATableChosenByTheCallerIsRefusedInASlot()
    {
        ProjectionAnalysis analysis = _callbacks.Analyze(_callbacks.Import());
        TableShape shelf = analysis.Tables[analysis.TableOf("cv_shelf")];
        Assert.Equal(["count"], shelf.Slots.Select(slot => slot.Field));
        Assert.Equal(["cv_shelf.get", "cv_shelf.make", "cv_shelf.find"], shelf.Refused.Select(refusal => refusal.Key));
        Assert.All(shelf.Refused, refusal => Assert.Equal("ann.typed", refusal.Reason));
    }

    [Fact]
    public void ATypedReturnOfASlotIsOverBytes()
    {
        ProjectionAnalysis analysis = _callbacks.Analyze(_callbacks.Import());
        TableShape store = analysis.Tables[analysis.TableOf("cv_store")];
        FunctionShape at = store.Slots.Single().Shape;
        Assert.True(at.ReturnBytes);
        Assert.False(at.IsTyped);
        Assert.True(store.Implementable);
        Assert.Empty(store.Slots.Single().ReverseRefusal);
    }

    [Fact]
    public void ASlotKnowsItsOptionalReceiverAndOutputs()
    {
        ProjectionAnalysis analysis = _callbacks.Analyze(_callbacks.Import());
        FunctionShape make = analysis.Tables[analysis.TableOf("cv_maker")].Slots.Single().Shape;
        Assert.Equal(0, make.OptionalReceiver?.Index);
        Assert.Equal([(1, false), (2, true)], make.Outputs.Select(item => (item.Index, item.Optional)));
    }

    private static List<CallbackParamShape> Parameters(ProjectionAnalysis analysis, string key)
    {
        FunctionShape shape = analysis.Functions.Single(function => function.Key == key);
        Assert.True(shape.IsProjected, shape.Refusal);
        return shape.Params.Single(item => item.Role == ParamRole.Callback).CallbackParams!;
    }
}
