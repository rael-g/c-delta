using CDelta.Diagnostics;
using CDelta.Frontend.C;
using CDelta.Ir;
using CDelta.Tests;

namespace CDelta.Projection.Tests;

public sealed class AnalysisTests
{
    [Fact]
    public void FindsTheOwnersReceiversAndReleasesOfSqlite()
    {
        CImportResult import = Fixtures.Sqlite.Import();
        ProjectionAnalysis analysis = Fixtures.Sqlite.Analyze(import);
        Assert.Equal(["sqlite3", "sqlite3_stmt"], analysis.Owners.Select(o => o.Key));
        Assert.Equal(["sqlite3_close", "sqlite3_finalize"], analysis.Owners.Select(o => o.Release));
        FunctionShape exec = Shape(analysis, "sqlite3_exec");
        Assert.Equal(analysis.OwnerOf("sqlite3"), exec.Receiver);
        FunctionShape version = Shape(analysis, "sqlite3_libversion");
        Assert.Equal(FunctionShape.None, version.Receiver);
        Assert.True(Shape(analysis, "sqlite3_close").Release);
        Assert.Equal("Database", analysis.TypeName("sqlite3"));
        Assert.Equal("Statement", analysis.TypeName("sqlite3_stmt"));
    }

    [Fact]
    public void ReadsTheStatusTypesAndTheirSuccesses()
    {
        ProjectionAnalysis analysis = Fixtures.Sqlite.Analyze(Fixtures.Sqlite.Import());
        StatusType status = Assert.Single(analysis.StatusTypes);
        Assert.Equal("SqliteStatus", status.Name);
        Assert.Equal("SqliteStatusError", status.ErrorName);
        Assert.True(status.HasMask);
        string[] names = [.. status.Members.Select(m => m.Name)];
        Assert.Contains("Ok", names);
        Assert.Contains("Busy", names);
        Assert.DoesNotContain("BusyRecovery", names);
        Assert.Equal(["Ok", "Row", "Done"], status.Members.Where(m => m.Success).Select(m => m.Name));
        Assert.Equal([100, 101], Shape(analysis, "sqlite3_step").Successes.Select(v => (int)v));
        Assert.Equal([0], Shape(analysis, "sqlite3_close").Successes.Select(v => (int)v));
    }

    [Fact]
    public void RefusesWhatItCannotProjectWithAReason()
    {
        ProjectionAnalysis analysis = Fixtures.Sqlite.Analyze(Fixtures.Sqlite.Import());
        Assert.Contains(new Refusal("sqlite3_mprintf", ProjectionAnalyzer.ReasonVariadic), analysis.Refusals);
        Assert.Contains(new Refusal("sqlite3_exec", ProjectionAnalyzer.ReasonRawPointer), analysis.Refusals);
        Assert.Contains(new Refusal("sqlite3_prepare_v2", ProjectionAnalyzer.ReasonRawPointer), analysis.Refusals);
        Assert.DoesNotContain(analysis.Refusals, r => r.Key == "sqlite3_close");
    }

    [Fact]
    public void RefusesEveryDeclarationThatNamesASkippedType()
    {
        Fixture fixture = Fixtures.Sqlite with { Options = Fixtures.Sqlite.Options + "\nskip sqlite3_stmt\n" };
        ProjectionAnalysis analysis = fixture.Analyze(fixture.Import());
        Assert.Contains(new Refusal("sqlite3_stmt", "skip"), analysis.Refusals);
        Assert.Contains(new Refusal("sqlite3_step", "skip"), analysis.Refusals);
        Assert.Contains(new Refusal("sqlite3_column_int", "skip"), analysis.Refusals);
        Assert.DoesNotContain(analysis.Refusals, r => r.Key == "sqlite3_close");
        Assert.Equal("skip", ProjectionAnalyzer.ReasonSkip);
        Assert.Equal("variadic", ProjectionAnalyzer.ReasonVariadic);
    }

    [Fact]
    public void ReadsATaggedStructPassedByConstPointer()
    {
        ProjectionAnalysis analysis = Fixtures.Forms.Analyze(Fixtures.Forms.Import());
        FunctionShape configure = Shape(analysis, "configure");
        Assert.True(configure.IsProjected);
        Assert.Equal(ParamRole.Tagged, configure.Params[0].Role);
        Assert.Equal("kind", configure.Params[0].TagField);
        Assert.Equal(7, (int)configure.Params[0].TagValue);
        Assert.Contains(new Refusal("reconfigure", ProjectionAnalyzer.ReasonRawPointer), analysis.Refusals);
        Assert.Contains(analysis.Owners, o => o.Key == "buffer" && o.ValueOwner);
    }

    [Fact]
    public void AnOutParameterThatIsTheOnlyOneIsNotAReceiver()
    {
        ProjectionAnalysis analysis = Fixtures.Stores.Analyze(Fixtures.Stores.Import());
        FunctionShape create = Shape(analysis, "store_create");
        Assert.True(create.IsProjected);
        Assert.Equal(FunctionShape.None, create.Receiver);
        Assert.Equal(ParamRole.Out, create.Params[0].Role);
    }

    [Fact]
    public void TheReceiverIsTheFirstOwnerParameterWhereverItStands()
    {
        ProjectionAnalysis analysis = Fixtures.Lates.Analyze(Fixtures.Lates.Import());
        FunctionShape put = Shape(analysis, "late_put");
        Assert.Equal(analysis.OwnerOf("late"), put.Receiver);
        Assert.Equal(ParamRole.Receiver, put.Params[1].Role);
        FunctionShape pair = Shape(analysis, "late_pair");
        Assert.Equal(ParamRole.Receiver, pair.Params[0].Role);
        Assert.NotEqual(ParamRole.Receiver, pair.Params[1].Role);
    }

    [Fact]
    public void ADefaultFollowedByAProjectedParameterWithoutOneIsMisplaced()
    {
        ProjectionAnalysis analysis = Fixtures.Mixes.Analyze(Fixtures.Mixes.Import());
        Assert.Equal(
            [new MisplacedDefault("mix", string.Empty, 0, "count"), new MisplacedDefault("mix_counted", string.Empty, 0, "items"), new MisplacedDefault("mix_view", "scale", 1, "count")],
            analysis.MisplacedDefaults.OrderBy(m => m.Owner, StringComparer.Ordinal));
    }

    [Fact]
    public void AConstPointerToAPlainStructIsPassedByAddress()
    {
        ProjectionAnalysis analysis = Fixtures.Regions.Analyze(Fixtures.Regions.Import());
        Assert.Equal(ParamRole.ConstRef, Shape(analysis, "region_area").Params[0].Role);
        Assert.Equal(ParamRole.ConstRef, Shape(analysis, "region_chain").Params[0].Role);
        Assert.Equal(ParamRole.OptionalRef, Shape(analysis, "region_area_or_unit").Params[0].Role);
        Assert.Contains(new Refusal("region_keep", ProjectionAnalyzer.ReasonKept), analysis.Refusals);
        Assert.Contains(new Refusal("region_write", ProjectionAnalyzer.ReasonRawPointer), analysis.Refusals);
    }

    [Fact]
    public void AStructOfSlotsAndDataGivesAMethodPerSlotThatTakesItself()
    {
        ProjectionAnalysis analysis = Fixtures.Streams.Analyze(Fixtures.Streams.Import());
        StructMethods set = Assert.Single(analysis.StructMethods);
        Assert.Equal("stream", set.Key);
        Assert.Equal(["Seek", "Tell"], set.Methods.Select(m => m.Method));
        Assert.Contains(new Refusal("stream.raw", ProjectionAnalyzer.ReasonRawPointer), analysis.Refusals);
        Assert.Empty(analysis.Tables);
    }

    [Fact]
    public void ACallbackReceivesAPlainStructAsRefOrIn()
    {
        ProjectionAnalysis analysis = Fixtures.Streams.Analyze(Fixtures.Streams.Import());
        ParamShape callback = Shape(analysis, "stream_each").Params.Single(p => p.Role == ParamRole.Callback);
        Assert.Equal([CallbackParamRole.StructRef, CallbackParamRole.StructRef, CallbackParamRole.Context], callback.CallbackParams!.Select(p => p.Role));
        Assert.Equal([true, false], callback.CallbackParams!.Take(2).Select(p => p.ConstPointee));
    }

    [Fact]
    public void ACallbackTextIsAStringAndOptionalWhenAnnotated()
    {
        ProjectionAnalysis analysis = Fixtures.Texts.Analyze(Fixtures.Texts.Import());
        FunctionShape each = Shape(analysis, "text_each");
        Assert.True(each.IsProjected);
        ParamShape callback = each.Params.Single(p => p.Role == ParamRole.Callback);
        Assert.Equal([CallbackParamRole.Text, CallbackParamRole.Text, CallbackParamRole.Plain, CallbackParamRole.Context], callback.CallbackParams!.Select(p => p.Role));
        Assert.Equal([false, true], callback.CallbackParams!.Take(2).Select(p => p.Optional));
        Assert.Contains(new Refusal("text_bare", ProjectionAnalyzer.ReasonRawPointer), analysis.Refusals);
    }

    [Fact]
    public void ATableTypedVoidPointerIsGenericOverItsInterface()
    {
        ProjectionAnalysis analysis = Fixtures.Registry.Analyze(Fixtures.Registry.Import());
        Assert.Equal(ReturnRole.TypedTable, Shape(analysis, "registry_get").Return);
        Assert.Equal(ParamRole.TypedTable, Shape(analysis, "registry_put").Params[1].Role);
        Assert.True(Shape(analysis, "registry_find").Params[1].TypedTable);
        Assert.Contains(new Refusal("registry_mixed", "ann.typed"), analysis.Refusals);
    }

    [Fact]
    public void AContextKeptPastTheCallIsHeldWithItsCallback()
    {
        ProjectionAnalysis analysis = Fixtures.Kept.Analyze(Fixtures.Kept.Import());
        analysis.RefuseUnheldCallbacks();
        Assert.True(Shape(analysis, "kept_hub_on").Params[1].KeptPastCall);
        ParamShape watch = Shape(analysis, "kept_hub_watch").Params[1];
        Assert.Equal("kept_hub_unwatch", watch.KeptRelease);
        Assert.Equal(0, watch.KeptKey);
        Assert.Equal(0, watch.Holder);
        Assert.Contains(new Refusal("kept_watch_set", ProjectionAnalyzer.ReasonContext), analysis.Refusals);
        Assert.Contains(new Refusal("kept_loose", ProjectionAnalyzer.ReasonContext), analysis.Refusals);
        Assert.Contains(new Refusal("kept_unnamed", ProjectionAnalyzer.ReasonContext), analysis.Refusals);
        ParamShape last = Shape(analysis, "kept_once").Params[0];
        Assert.True(last.KeptPastCall);
        Assert.Equal(CallbackScope.Once, last.Scope);
    }

    [Fact]
    public void ATypedVoidPointerIsGenericOverItsValue()
    {
        ProjectionAnalysis analysis = Fixtures.Typed.Analyze(Fixtures.Typed.Import());
        FunctionShape find = Shape(analysis, "typed_find");
        Assert.Equal(ReturnRole.Typed, find.Return);
        Assert.True(find.ReturnOptional);
        Assert.True(find.IsTyped);
        Assert.Equal(ReturnRole.Typed, Shape(analysis, "typed_must").Return);
        Assert.Equal(ParamRole.Typed, Shape(analysis, "typed_put").Params[1].Role);
        Assert.True(Shape(analysis, "typed_put").Params[1].ConstPointee);
        Assert.False(Shape(analysis, "typed_fill").Params[1].ConstPointee);
        Assert.Contains(new Refusal("typed_plain", ProjectionAnalyzer.ReasonRawPointer), analysis.Refusals);
        Assert.Equal(["Find", "Store"], Assert.Single(analysis.StructMethods).Methods.Select(m => m.Method));
        Assert.All(Assert.Single(analysis.StructMethods).Methods, method => Assert.True(method.Shape.IsTyped));
    }

    [Fact]
    public void AStructOfDataIsProjectedWithAFormPerField()
    {
        ProjectionAnalysis analysis = Fixtures.Structs.Analyze(Fixtures.Structs.Import());
        StructShape item = analysis.Structs[analysis.StructOf("st_item")];
        Assert.Equal([StructFieldRole.Plain, StructFieldRole.Plain, StructFieldRole.Text], item.Fields.Select(f => f.Role));
        StructShape list = analysis.Structs[analysis.StructOf("st_list")];
        Assert.Equal([StructFieldRole.Sequence, StructFieldRole.Count, StructFieldRole.Bool, StructFieldRole.Hidden, StructFieldRole.Plain, StructFieldRole.Array], list.Fields.Select(f => f.Role));
        Assert.True(list.Fields[0].ConstPointee);
        Assert.Equal(1, list.Fields[0].Count);
    }

    [Fact]
    public void AStructThatCannotBeProjectedIsRefusedWithItsReason()
    {
        ProjectionAnalysis analysis = Fixtures.Structs.Analyze(Fixtures.Structs.Import());
        Assert.Contains(new Refusal("st_raw", ProjectionAnalyzer.ReasonRawPointer), analysis.Refusals);
        Assert.Contains(new Refusal("st_wrap", ProjectionAnalyzer.ReasonLayout), analysis.Refusals);
        Assert.Contains(new Refusal("st_bits", ProjectionAnalyzer.ReasonLayout), analysis.Refusals);
        Assert.Contains(new Refusal("st_packed", ProjectionAnalyzer.ReasonLayout), analysis.Refusals);
        Assert.Equal(-1, analysis.StructOf("st_raw"));
    }

    [Fact]
    public void AFunctionPointerFieldBesideItsMethodTakesTheSlotSuffix()
    {
        ProjectionAnalysis analysis = Fixtures.Streams.Analyze(Fixtures.Streams.Import());
        StructShape stream = analysis.Structs[analysis.StructOf("stream")];
        Assert.Equal(["Position", "Flags", "SeekSlot", "TellSlot", "Raw", "Plain"], stream.Fields.Select(f => f.Member));
    }

    [Fact]
    public void TheSlotsOneContextFieldNamesAreAnInterfaceOnTheStruct()
    {
        ProjectionAnalysis analysis = Fixtures.Contexts.Analyze(Fixtures.Contexts.Import());
        TableShape table = Assert.Single(analysis.ContextTables, item => item.Key == "node_desc");
        Assert.Equal("node_desc", table.Key);
        Assert.Equal("IDesc", table.InterfaceName);
        Assert.Equal(TableForm.Context, table.Form);
        Assert.Equal(["Update", "Finish"], table.Slots.Select(s => s.Method));
        Assert.Equal([false, true], table.Slots.Select(s => s.Optional));
        Assert.All(table.Slots, slot => Assert.Equal(ParamRole.Object, slot.Shape.Params[0].Role));
        StructShape desc = analysis.Structs[analysis.StructOf("node_desc")];
        Assert.Equal(0, desc.ContextTable);
        Assert.Equal([StructFieldRole.Text, StructFieldRole.ContextSlot, StructFieldRole.ContextSlot, StructFieldRole.ContextPointer], desc.Fields.Select(f => f.Role));
        Assert.Empty(analysis.StructMethods);
        Assert.Equal(-1, analysis.TableOf("node_desc"));
    }

    [Fact]
    public void ReadsTheCallbacksAndTheirContexts()
    {
        ProjectionAnalysis analysis = Fixtures.Forms.Analyze(Fixtures.Forms.Import());
        FunctionShape visit = Shape(analysis, "visit_all");
        Assert.True(visit.IsProjected);
        Assert.Equal(ParamRole.Callback, visit.Params[2].Role);
        Assert.Equal(ParamRole.Context, visit.Params[3].Role);
        Assert.Equal(2, visit.Params[3].Callback);
        Assert.Equal(3, visit.Params[2].Context);
        Assert.Equal("nonzero", visit.Params[2].Stop);
        Assert.Equal("visit_fn", visit.Params[2].Typedef);
        FunctionShape each = Shape(analysis, "each_value");
        Assert.Equal(string.Empty, each.Params[2].Stop);
        Assert.Equal(string.Empty, each.Params[2].Typedef);
        Assert.Contains(new Refusal("visit_text", ProjectionAnalyzer.ReasonRawPointer), analysis.Refusals);
        Assert.True(Shape(analysis, "scan_later").Params.Single(item => item.Role == ParamRole.Callback).KeptPastCall);
    }

    [Fact]
    public void ReadsTheStatusOfAnEnumAndTheEnumerationsOfVulkan()
    {
        ProjectionAnalysis analysis = Fixtures.Vulkan.Analyze(Fixtures.Vulkan.Import());
        StatusType status = Assert.Single(analysis.StatusTypes);
        Assert.True(status.FromEnum);
        Assert.Equal("ResultCode", status.Name);
        FunctionShape extensions = Shape(analysis, "vkEnumerateInstanceExtensionProperties");
        Assert.True(extensions.EnumerateCount >= 0);
        Assert.Equal(ReturnRole.Status, extensions.Return);
        Assert.Contains(new Refusal("vkEnumeratePhysicalDevices", ProjectionAnalyzer.ReasonRawPointer), analysis.Refusals);
        Assert.Equal(ParamRole.OptionalRef, Shape(analysis, "vkCreateInstance").Params[1].Role);
        Assert.Contains("VkQueueFlagBits", analysis.Enums);
    }

    [Fact]
    public void ReadsTheOwnerWithAStatusRelease()
    {
        ProjectionAnalysis analysis = Fixtures.Zlib.Analyze(Fixtures.Zlib.Import());
        OwnerInfo owner = Assert.Single(analysis.Owners);
        Assert.Equal("gzFile_s", owner.Key);
        Assert.Equal("gzclose", owner.Release);
        Assert.Equal("GzFile", analysis.TypeName("gzFile_s"));
        Assert.Equal(ParamRole.Sequence, Shape(analysis, "gzread").Params[1].Role);
        Assert.Equal(ParamRole.Count, Shape(analysis, "gzread").Params[2].Role);
        Assert.Equal(ParamRole.InOut, Shape(analysis, "compress").Params[1].Role == ParamRole.Count ? ParamRole.InOut : ParamRole.Plain);
    }

    [Fact]
    public void ReadsTheFormsAndTheSlotsOfTheTables()
    {
        ProjectionAnalysis analysis = Fixtures.Tables.Analyze(Fixtures.Tables.Import());
        Assert.Equal(["emitter_table", "logger_table", "meter_table", "source_table"], analysis.Tables.Select(t => t.Key));
        Assert.Equal(TableForm.ContextField, analysis.Tables[analysis.TableOf("logger_table")].Form);
        Assert.Equal("ctx", analysis.Tables[analysis.TableOf("logger_table")].ContextField);
        Assert.Contains(new TableField("meter_holder", "meter", analysis.TableOf("meter_table")), analysis.TableFields);
        Assert.Contains(new TableField("meter_holder", "source", analysis.TableOf("source_table")), analysis.TableFields);
        Assert.Equal([StructFieldRole.Table, StructFieldRole.Table, StructFieldRole.Plain], analysis.Structs[analysis.StructOf("meter_holder")].Fields.Select(f => f.Role));
        TableShape meter = analysis.Tables[analysis.TableOf("meter_table")];
        Assert.Equal(TableForm.Self, meter.Form);
        Assert.Equal("size", meter.SizeField);
        Assert.Equal(["Count", "Reset", "Label", "Tick"], meter.Slots.Select(s => s.Method));
        Assert.Equal([false, false, false, true], meter.Slots.Select(s => s.Optional));
        Assert.Equal(ParamRole.Object, meter.Slots[0].Shape.Params[0].Role);
        Assert.Equal(ReturnRole.Status, meter.Slots[1].Shape.Return);
        Assert.Equal(ParamRole.Out, meter.Slots[1].Shape.Params[1].Role);
        Assert.Equal(ParamRole.Text, meter.Slots[2].Shape.Params[1].Role);
        Assert.Equal(TableForm.Context, analysis.Tables[analysis.TableOf("emitter_table")].Form);
        Assert.True(analysis.Tables[analysis.TableOf("emitter_table")].Slots[0].Shape.Params[2].Bool);
        Assert.Equal(TableForm.Object, analysis.Tables[analysis.TableOf("source_table")].Form);
    }

    [Fact]
    public void RefusesATableWithAnotherFieldOrASlotWithoutItsParameter()
    {
        ProjectionAnalysis analysis = Fixtures.Tables.Analyze(Fixtures.Tables.Import());
        Assert.Contains(new Refusal("data_table", ProjectionAnalyzer.ReasonTable), analysis.Refusals);
        Assert.Contains(new Refusal("stray_table", ProjectionAnalyzer.ReasonTable), analysis.Refusals);
        Assert.Equal(-1, analysis.TableOf("data_table"));
        Assert.Equal(-1, analysis.TableOf("stray_table"));
    }

    [Fact]
    public void PutsTheTableInEveryPlaceTheCDeclarationsHoldIt()
    {
        ProjectionAnalysis analysis = Fixtures.Tables.Analyze(Fixtures.Tables.Import());
        FunctionShape use = Shape(analysis, "meter_use");
        Assert.Equal(ParamRole.Table, use.Params[0].Role);
        Assert.Equal(analysis.TableOf("meter_table"), use.Params[0].Table);
        Assert.Equal(ReturnRole.Table, Shape(analysis, "meter_default").Return);
        Assert.Equal(analysis.TableOf("meter_table"), Shape(analysis, "meter_make").Params[0].Table);
        FunctionShape run = Shape(analysis, "emitter_run");
        Assert.Equal(ParamRole.Table, run.Params[0].Role);
        Assert.Equal(ParamRole.TableContext, run.Params[1].Role);
        Assert.Equal(ParamRole.Table, Shape(analysis, "source_total").Params[0].Role);
        Assert.Equal(analysis.TableOf("source_table"), Shape(analysis, "source_total").Params[0].Table);
    }

    [Fact]
    public void RefusesEveryDeclarationThatNamesASkippedTable()
    {
        Fixture fixture = Fixtures.Tables with { Options = Fixtures.Tables.Options + "\nskip meter_table\n" };
        ProjectionAnalysis analysis = fixture.Analyze(fixture.Import());
        Assert.Contains(new Refusal("meter_table", ProjectionAnalyzer.ReasonSkip), analysis.Refusals);
        Assert.Equal(-1, analysis.TableOf("meter_table"));
        Assert.Contains(new Refusal("meter_use", ProjectionAnalyzer.ReasonRawPointer), analysis.Refusals);
    }

    [Fact]
    public void AParameterOfASlotIsShapedByTheRulesOfAFunction()
    {
        ProjectionAnalysis analysis = Fixtures.Slots.Analyze(Fixtures.Slots.Import());
        TableShape rich = analysis.Tables[analysis.TableOf("rich_table")];
        FunctionShape Slot(string field) => rich.Slots.Single(s => s.Field == field).Shape;
        Assert.Equal(ParamRole.Sequence, Slot("sum").Params[1].Role);
        Assert.Equal(ParamRole.Count, Slot("sum").Params[2].Role);
        Assert.Equal(ParamRole.Plain, Slot("adopt").Params[1].Role);
        Assert.True(Slot("adopt").Params[1].Owner >= 0);
        Assert.Equal(ReturnRole.Owned, Slot("adopt").Return);
        Assert.Equal(ParamRole.Out, Slot("probe").Params[1].Role);
        Assert.True(Slot("probe").Params[1].Owner >= 0);
        Assert.Equal("mode_kind", Slot("configure").Params[1].EnumKey);
        Assert.True(Slot("configure").Params[2].EnumFlags);
        Assert.NotNull(Slot("configure").Params[3].Default);
        Assert.True(Slot("note").Params[2].Optional);
        Assert.Equal(ParamRole.Table, Slot("attach").Params[1].Role);
        Assert.Equal(ParamRole.TableContext, Slot("attach").Params[2].Role);
        Assert.Equal(ReturnRole.Table, Slot("view").Return);
        TableShape walk = analysis.Tables[analysis.TableOf("walk_table")];
        Assert.Equal(ParamRole.TextSequence, walk.Slots[1].Shape.Params[1].Role);
        Assert.Equal(ParamRole.Callback, walk.Slots[2].Shape.Params[1].Role);
    }

    [Fact]
    public void AParameterOfASlotHasTheNameTheDeclaratorGives()
    {
        ProjectionAnalysis analysis = Fixtures.Slots.Analyze(Fixtures.Slots.Import());
        TableShape rich = analysis.Tables[analysis.TableOf("rich_table")];
        Assert.Equal(["self", "items", "count"], rich.Slots[0].Shape.Params.Select(p => p.Name));
        Assert.Equal(["self", "mode", "flags", "level"], rich.Slots.Single(s => s.Field == "configure").Shape.Params.Select(p => p.Name));
        ProjectionAnalysis meters = Fixtures.Tables.Analyze(Fixtures.Tables.Import());
        Assert.Equal(["self", "amount"], meters.Tables[meters.TableOf("meter_table")].Slots[3].Shape.Params.Select(p => p.Name));
    }

    [Fact]
    public void ASlotARoleRefusesLeavesTheTableToBeCalledAndNotImplemented()
    {
        ProjectionAnalysis analysis = Fixtures.Slots.Analyze(Fixtures.Slots.Import());
        TableShape ragged = analysis.Tables[analysis.TableOf("ragged_table")];
        Assert.Equal(["Get"], ragged.Slots.Select(s => s.Method));
        Assert.False(ragged.Implementable);
        Assert.Contains(new Refusal("ragged_table.raw", ProjectionAnalyzer.ReasonRawPointer), analysis.Refusals);
        TableShape walk = analysis.Tables[analysis.TableOf("walk_table")];
        Assert.False(walk.Implementable);
        Assert.Equal(["", "text sequence", ""], walk.Slots.Select(s => s.ReverseRefusal));
        Assert.True(analysis.Tables[analysis.TableOf("rich_table")].Implementable);
    }

    private static FunctionShape Shape(ProjectionAnalysis analysis, string key) => analysis.Functions.Single(f => f.Key == key);
}
