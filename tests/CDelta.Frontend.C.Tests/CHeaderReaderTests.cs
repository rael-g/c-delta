using System.Text;
using CDelta.Diagnostics;
using CDelta.Frontend.C;
using CDelta.Ir;
using CDelta.Tests;
using CDelta.Toolchain;

namespace CDelta.Frontend.C.Tests;

public sealed class CHeaderReaderTests
{
    private const string Target = "x86_64-linux-gnu";

    [Fact]
    public void ReadsTheDeclarationsOfASampleHeader()
    {
        CImportResult result = ReadSample("sample.h");
        var text = new StringBuilder(IrPrinter.Print(result.Module));
        foreach (ImportedMacro macro in result.Macros.OrderBy(m => m.Name, StringComparer.Ordinal))
        {
            text.Append("macro ").Append(macro.Name).Append(' ').Append(macro.Kind).Append(' ').Append(macro.CType).Append(' ')
                .Append(macro.Kind == MacroKind.Integer ? macro.Integer.ToString() : macro.Kind == MacroKind.Float ? macro.Float.ToString(System.Globalization.CultureInfo.InvariantCulture) : macro.Text).Append('\n');
        }

        foreach ((string key, string reason) in result.Unsupported.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            text.Append("unsupported ").Append(key).Append(": ").Append(reason).Append('\n');
        }

        GoldenFile.AssertMatches(Path.Combine(GoldenFile.AreaPath("CDelta.Frontend.C.Tests", "Headers"), "sample.txt"), text.ToString());
    }

    [Fact]
    public void ReadsStaticConstObjectsAsReadOnlyGlobals()
    {
        CImportResult result = ReadSample("statics.h");
        GoldenFile.AssertMatches(Path.Combine(GoldenFile.AreaPath("CDelta.Frontend.C.Tests", "Headers"), "statics.txt"), IrPrinter.Print(result.Module));
        Assert.False(result.Module.GlobalsByKey.ContainsKey("counter"));
    }

    [Fact]
    public void MapsTheFixedWidthTypedefsEverywhereTheyAppear()
    {
        CImportResult result = ReadSample("fixed.h");
        string text = IrPrinter.Print(result.Module);
        GoldenFile.AssertMatches(Path.Combine(GoldenFile.AreaPath("CDelta.Frontend.C.Tests", "Headers"), "fixed.txt"), text);
        Assert.DoesNotContain("c.ulong", text, StringComparison.Ordinal);
        Assert.DoesNotContain("c.long", text, StringComparison.Ordinal);
    }

    [Fact]
    public void KeysTheParametersOfACallbackFieldAndParameterByNameOrPosition()
    {
        var manifest = new AnnotationManifest("callbacks.ann", "assembly.add_instance.name ann.text\nassembly.add_instance.2 ann.default(value: 0)\nassembly.ping.1 ann.text\nrun_assembly.notify.text ann.text\nassembly.add_instance.missing ann.text\nassembly.add_instance.3 ann.text\n", true);
        var diagnostics = new DiagnosticBag();
        CImportResult result = CHeaderReader.Read("probe", [new ImportRequest(["callbacks.h"], [], [], [])], new ReadOptions(Target, [], [Path.Combine(GoldenFile.RepositoryRoot(), "tests", "CDelta.Frontend.C.Tests", "Headers")], [], [manifest]), diagnostics);
        Assert.Equal([5, 6], diagnostics.Items.Where(item => item.Code == DiagnosticCode.CD6017).Select(item => item.Location.Line).Order());
        GoldenFile.AssertMatches(Path.Combine(GoldenFile.AreaPath("CDelta.Frontend.C.Tests", "Headers"), "callbacks.txt"), IrPrinter.Print(result.Module));
    }

    [Fact]
    public void AFunctionPointerFieldKeepsTheTypedefAndTheDeclaratorNameOfEachParameter()
    {
        var diagnostics = new DiagnosticBag();
        CImportResult result = CHeaderReader.Read("probe", [new ImportRequest(["field_typedefs.h"], [], [], [])], new ReadOptions(Target, [], [Path.Combine(GoldenFile.RepositoryRoot(), "tests", "CDelta.Frontend.C.Tests", "Headers")], [], []), diagnostics);
        Assert.False(diagnostics.HasError, string.Join("\n", diagnostics.Items.Select(i => i.Code + " " + string.Join(",", i.Notes.Select(n => n.Text)))));
        string text = IrPrinter.Print(result.Module);
        Assert.Contains("#[ann.cb0.name(value=slice<u8> const bytes \"message\")]", text, StringComparison.Ordinal);
        Assert.Contains("#[ann.cb1.name(value=slice<u8> const bytes \"visit\")]", text, StringComparison.Ordinal);
        Assert.Contains("#[ann.cb0.cb0.name(value=slice<u8> const bytes \"code\")]", text, StringComparison.Ordinal);
        GoldenFile.AssertMatches(Path.Combine(GoldenFile.AreaPath("CDelta.Frontend.C.Tests", "Headers"), "field_typedefs.txt"), text);
    }

    [Fact]
    public void MarksTheCallbacksThatCarryAnAnnotationBeyondThoseOfTheirTypedef()
    {
        var manifest = new AnnotationManifest("marks.ann", "mark_log.0 ann.text\nmark_shared.data ann.context(callback: log, index: 1, scope: call)\nmark_own.log ann.optional\nmark_own_position.log.0 ann.optional\nmark_nest.nested.0.0 ann.optional\nmark_desc.run.log.0 ann.optional\nmark_desc.nest.nested.0.0 ann.optional\n", true);
        var diagnostics = new DiagnosticBag();
        CImportResult result = CHeaderReader.Read("probe", [new ImportRequest(["marks.h"], [], [], [])], new ReadOptions(Target, [], [Path.Combine(GoldenFile.RepositoryRoot(), "tests", "CDelta.Frontend.C.Tests", "Headers")], [], [manifest]), diagnostics);
        Assert.False(diagnostics.HasError, string.Join("\n", diagnostics.Items.Select(i => i.Code + " " + string.Join(",", i.Notes.Select(n => n.Text)))));
        Module module = result.Module;
        string[] Marks(IdRange range) => [.. Enumerable.Range(range.Start, range.Count).Select(i => module.Text(module.Attributes[i].Name)).Where(name => name.EndsWith("annotated", StringComparison.Ordinal)).Order(StringComparer.Ordinal)];
        string[] OfParameter(string function) => Marks(module.Params[module.Functions[module.FunctionsByKey[function].Index].Params.Start].Attributes);
        string[] OfField(int field) => Marks(module.Fields[module.Structs[module.StructsByKey["mark_desc"].Index].Fields.Start + field].Attributes);
        Assert.Empty(OfParameter("mark_shared"));
        Assert.Equal(["c.annotated"], OfParameter("mark_own"));
        Assert.Equal(["c.annotated"], OfParameter("mark_own_position"));
        Assert.Equal(["c.annotated", "c.cb0.annotated"], OfParameter("mark_nest"));
        Assert.Equal(["c.cb1.annotated"], OfField(0));
        Assert.Equal(["c.cb1.annotated", "c.cb1.cb0.annotated"], OfField(1));
    }

    [Fact]
    public void KeysAnyParameterOfAFunctionByPositionWhateverItsName()
    {
        var manifest = new AnnotationManifest("positions.ann", "by_position.0 ann.text\nby_position.2 ann.out\n", true);
        var diagnostics = new DiagnosticBag();
        CImportResult result = CHeaderReader.Read("probe", [new ImportRequest(["positions.h"], [], [], [])], new ReadOptions(Target, [], [Path.Combine(GoldenFile.RepositoryRoot(), "tests", "CDelta.Frontend.C.Tests", "Headers")], [], [manifest]), diagnostics);
        Assert.False(diagnostics.HasError, string.Join("\n", diagnostics.Items.Select(i => i.Code + " " + string.Join(",", i.Notes.Select(n => n.Text)))));
        GoldenFile.AssertMatches(Path.Combine(GoldenFile.AreaPath("CDelta.Frontend.C.Tests", "Headers"), "positions.txt"), IrPrinter.Print(result.Module));
    }

    [Fact]
    public void AcceptsAFloatingLiteralAsTheDefaultValue()
    {
        var manifest = new AnnotationManifest("defaults.ann", "scaled.count ann.default(value: 2.25)\n", true);
        var diagnostics = new DiagnosticBag();
        CImportResult result = CHeaderReader.Read("probe", [new ImportRequest(["defaults.h"], [], [], [])], new ReadOptions(Target, [], [Path.Combine(GoldenFile.RepositoryRoot(), "tests", "CDelta.Frontend.C.Tests", "Headers")], [], [manifest]), diagnostics);
        Assert.False(diagnostics.HasError, string.Join("\n", diagnostics.Items.Select(i => i.Code + " " + string.Join(",", i.Notes.Select(n => n.Text)))));
        string text = IrPrinter.Print(result.Module);
        GoldenFile.AssertMatches(Path.Combine(GoldenFile.AreaPath("CDelta.Frontend.C.Tests", "Headers"), "defaults.txt"), text);
        Assert.Equal(text, IrPrinter.Print(IrParser.Parse(text).Module!));
    }

    [Fact]
    public void ALoanThatNoCompletionEndsIsRefused()
    {
        var manifest = new AnnotationManifest("loans.ann", "loan_read.dst ann.lent(until: done)\nloan_read.user ann.context(callback: done, index: 0, scope: once)\nloan_write.src ann.lent(until: done)\nloan_write.user ann.context(callback: done, index: 0, scope: call)\nloan_seek.dst ann.lent(until: count)\n", true);
        var diagnostics = new DiagnosticBag();
        CHeaderReader.Read("probe", [new ImportRequest(["loans.h"], [], [], [])], new ReadOptions(Target, [], [Path.Combine(GoldenFile.RepositoryRoot(), "tests", "CDelta.Frontend.C.Tests", "Headers")], [], [manifest]), diagnostics);
        Assert.Equal([3, 5], diagnostics.Items.Where(item => item.Code == DiagnosticCode.CD6017).Select(item => item.Location.Line).Order());
    }

    [Fact]
    public void ReadsTheAnnotationsOfDocTags()
    {
        CImportResult result = ReadSample("annotated.h");
        GoldenFile.AssertMatches(Path.Combine(GoldenFile.AreaPath("CDelta.Frontend.C.Tests", "Headers"), "annotated.txt"), IrPrinter.Print(result.Module));
        IrParseResult parsed = IrParser.Parse(IrPrinter.Print(result.Module));
        Assert.Equal(IrPrinter.Print(result.Module), IrPrinter.Print(parsed.Module!));
    }

    [Fact]
    public void AppliesTheAnnotationsOfATypedefToItsUses()
    {
        var manifest = new AnnotationManifest("config.ann", "flag_bits ann.flags(type: level)\nlevel_value.x ann.bool\n", true);
        var diagnostics = new DiagnosticBag();
        CImportResult result = CHeaderReader.Read("probe", [new ImportRequest(["typedefs.h"], [], [], [])], new ReadOptions(Target, [], [Path.Combine(GoldenFile.RepositoryRoot(), "tests", "CDelta.Frontend.C.Tests", "Headers")], [], [manifest]), diagnostics);
        Assert.True(diagnostics.Items.Count(item => item.Code == DiagnosticCode.CD6017) == 1, string.Join("\n", diagnostics.Items.Select(i => i.Location.Path + ":" + i.Location.Line + " " + string.Join(",", i.Notes.Select(n => n.Text)))));
        GoldenFile.AssertMatches(Path.Combine(GoldenFile.AreaPath("CDelta.Frontend.C.Tests", "Headers"), "typedefs.txt"), IrPrinter.Print(result.Module));
    }

    [Fact]
    public void AnAnnotationOnAParameterOfACallbackTypedefHoldsWhereverTheTypedefIsUsed()
    {
        var manifest = new AnnotationManifest("typedef_callbacks.ann", "flag_fn.1 ann.out\nlabel_text ann.text\nrelabel.field ann.inout\nrelabeler.relabel.field ann.inout\nflag_word ann.bool\nreader.read.name ann.out\nreader.read.ready ann.inout\nreader.visit.found.name ann.out\nread_all.name ann.out\nread_all.ready ann.out\nread_all.kept ann.out ann.text(depth: 0)\n", true);
        var diagnostics = new DiagnosticBag();
        CImportResult result = CHeaderReader.Read("probe", [new ImportRequest(["typedef_callbacks.h"], [], [], [])], new ReadOptions(Target, [], [Path.Combine(GoldenFile.RepositoryRoot(), "tests", "CDelta.Frontend.C.Tests", "Headers")], [], [manifest]), diagnostics);
        Assert.False(diagnostics.HasError, string.Join("\n", diagnostics.Items.Select(i => i.Code + " " + string.Join(",", i.Notes.Select(n => n.Text)))));
        GoldenFile.AssertMatches(Path.Combine(GoldenFile.AreaPath("CDelta.Frontend.C.Tests", "Headers"), "typedef_callbacks.txt"), IrPrinter.Print(result.Module));
    }

    [Fact]
    public void AnAnnotationOfATypedefReachesTheParametersOfACallbackTypedefWhereverItIsUsed()
    {
        var manifest = new AnnotationManifest("typedef_fields.ann", "t_text ann.text\nt_flag ann.bool\nt_out_cb.1 ann.out\nt_out_cb.2 ann.inout\nt_cb.1 ann.text\nt_d.user ann.context(callback: cb, index: 0, scope: owner)\n", true);
        var diagnostics = new DiagnosticBag();
        CImportResult result = CHeaderReader.Read("probe", [new ImportRequest(["typedef_fields.h"], [], [], [])], new ReadOptions(Target, [], [Path.Combine(GoldenFile.RepositoryRoot(), "tests", "CDelta.Frontend.C.Tests", "Headers")], [], [manifest]), diagnostics);
        Assert.False(diagnostics.HasError, string.Join("\n", diagnostics.Items.Select(i => i.Code + " " + string.Join(",", i.Notes.Select(n => n.Text)))));
        GoldenFile.AssertMatches(Path.Combine(GoldenFile.AreaPath("CDelta.Frontend.C.Tests", "Headers"), "typedef_fields.txt"), IrPrinter.Print(result.Module));
    }

    [Fact]
    public void KeysUnnamedParametersByPositionAndRepeatsSuccess()
    {
        var manifest = new AnnotationManifest("unnamed.ann", "unnamed_call.2 ann.context(callback: cb, index: 0, scope: call)\nunnamed_call ann.status(type: unnamed_state, success: zero, success: UNNAMED_MORE) ann.parent(param: 0)\nc:unnamed_call ann.hidden\nunnamed_call.0 ann.out ann.out\nunnamed_call.1 ann.out(always)\n", true);
        var diagnostics = new DiagnosticBag();
        CImportResult result = CHeaderReader.Read("probe", [new ImportRequest(["unnamed.h"], [], [], [])], new ReadOptions(Target, [], [Path.Combine(GoldenFile.RepositoryRoot(), "tests", "CDelta.Frontend.C.Tests", "Headers")], [], [manifest]), diagnostics);
        Assert.Equal([3, 4, 5], diagnostics.Items.Where(item => item.Code == DiagnosticCode.CD6017).Select(item => item.Location.Line).Order());
        GoldenFile.AssertMatches(Path.Combine(GoldenFile.AreaPath("CDelta.Frontend.C.Tests", "Headers"), "unnamed.txt"), IrPrinter.Print(result.Module));
    }

    [Fact]
    public void ReadsTheTableFormsAndNamesTheParameterOfEachSlot()
    {
        var manifest = new AnnotationManifest("tables.ann", "self_table ann.table(self: self, size: size)\ncontext_table ann.table(context: context)\nobject_table ann.table(object: object)\nplain_table ann.table(self: 0)\nnamed_table ann.table(self: self)\nnamed_table.sum.items ann.sequence(count: count)\n", true);
        var diagnostics = new DiagnosticBag();
        CImportResult result = CHeaderReader.Read("probe", [new ImportRequest(["tables.h"], [], [], [])], new ReadOptions(Target, [], [Path.Combine(GoldenFile.RepositoryRoot(), "tests", "CDelta.Frontend.C.Tests", "Headers")], [], [manifest]), diagnostics);
        Assert.False(diagnostics.HasError, string.Join("\n", diagnostics.Items.Select(i => i.Code + " " + string.Join(",", i.Notes.Select(n => n.Text)))));
        string text = IrPrinter.Print(result.Module);
        GoldenFile.AssertMatches(Path.Combine(GoldenFile.AreaPath("CDelta.Frontend.C.Tests", "Headers"), "tables.txt"), text);
        Assert.Equal(text, IrPrinter.Print(IrParser.Parse(text).Module!));
    }

    [Fact]
    public void ReadsTypedOnAVoidPointerReturnAndParameter()
    {
        var manifest = new AnnotationManifest("typed.ann", "typed_get ann.typed ann.optional\ntyped_put.value ann.typed\n", true);
        var diagnostics = new DiagnosticBag();
        CImportResult result = CHeaderReader.Read("probe", [new ImportRequest(["typed.h"], [], [], [])], new ReadOptions(Target, [], [Path.Combine(GoldenFile.RepositoryRoot(), "tests", "CDelta.Frontend.C.Tests", "Headers")], [], [manifest]), diagnostics);
        Assert.False(diagnostics.HasError, string.Join("\n", diagnostics.Items.Select(i => i.Code + " " + string.Join(",", i.Notes.Select(n => n.Text)))));
        string text = IrPrinter.Print(result.Module);
        Assert.Equal(2, text.Split("ann.typed").Length - 1);
        Assert.Equal(text, IrPrinter.Print(IrParser.Parse(text).Module!));
    }

    [Fact]
    public void AFieldContextMayNameSeveralCallbacks()
    {
        var manifest = new AnnotationManifest("contexts.ann", "ctx_desc.user ann.context(callback: update, callback: finish, index: 1, scope: owner)\n", true);
        var diagnostics = new DiagnosticBag();
        CImportResult result = CHeaderReader.Read("probe", [new ImportRequest(["contexts.h"], [], [], [])], new ReadOptions(Target, [], [Path.Combine(GoldenFile.RepositoryRoot(), "tests", "CDelta.Frontend.C.Tests", "Headers")], [], [manifest]), diagnostics);
        Assert.False(diagnostics.HasError, string.Join("\n", diagnostics.Items.Select(i => i.Code + " " + string.Join(",", i.Notes.Select(n => n.Text)))));
        string text = IrPrinter.Print(result.Module);
        Assert.Equal(2, text.Split("callback=").Length - 1);
        Assert.Equal(text, IrPrinter.Print(IrParser.Parse(text).Module!));
    }

    [Fact]
    public void AContextThatLivesOnceNamesItsLastCallback()
    {
        var manifest = new AnnotationManifest("jobs.ann", "job_submit.user ann.context(callback: done, index: 1, scope: once)\njob_each.user ann.context(callback: body, callback: done, index: 1, scope: once, last: done)\n", true);
        var diagnostics = new DiagnosticBag();
        CImportResult result = CHeaderReader.Read("probe", [new ImportRequest(["jobs.h"], [], [], [])], new ReadOptions(Target, [], [Path.Combine(GoldenFile.RepositoryRoot(), "tests", "CDelta.Frontend.C.Tests", "Headers")], [], [manifest]), diagnostics);
        Assert.False(diagnostics.HasError, string.Join("\n", diagnostics.Items.Select(i => i.Code + " " + string.Join(",", i.Notes.Select(n => n.Text)))));
        string text = IrPrinter.Print(result.Module);
        Assert.Single(text.Split("last=").Skip(1));
        Assert.Equal(text, IrPrinter.Print(IrParser.Parse(text).Module!));
    }

    [Fact]
    public void RejectsALastCallbackThatIsMissingOrIsNotOneOfTheCallbacks()
    {
        var manifest = new AnnotationManifest("jobs.ann", "job_each.user ann.context(callback: body, callback: done, index: 1, scope: once)\njob_again.user ann.context(callback: body, index: 1, scope: once, last: done)\njob_third.user ann.context(callback: body, callback: done, index: 1, scope: once, last: missing)\n", true);
        var diagnostics = new DiagnosticBag();
        CHeaderReader.Read("probe", [new ImportRequest(["jobs.h"], [], [], [])], new ReadOptions(Target, [], [Path.Combine(GoldenFile.RepositoryRoot(), "tests", "CDelta.Frontend.C.Tests", "Headers")], [], [manifest]), diagnostics);
        Assert.Equal([1, 2, 3], diagnostics.Items.Where(item => item.Code == DiagnosticCode.CD6017).Select(item => item.Location.Line).Order());
    }

    [Fact]
    public void ASequenceSitsOnAReturnAndOnASlotNamingAParameterOfIt()
    {
        var manifest = new AnnotationManifest("views.ann", "views_list ann.sequence(count: count)\nviews_table.items ann.sequence(count: count)\n", true);
        var diagnostics = new DiagnosticBag();
        CImportResult result = CHeaderReader.Read("probe", [new ImportRequest(["views.h"], [], [], [])], new ReadOptions(Target, [], [Path.Combine(GoldenFile.RepositoryRoot(), "tests", "CDelta.Frontend.C.Tests", "Headers")], [], [manifest]), diagnostics);
        Assert.False(diagnostics.HasError, string.Join("\n", diagnostics.Items.Select(i => i.Code + " " + string.Join(",", i.Notes.Select(n => n.Text)))));
        string text = IrPrinter.Print(result.Module);
        Assert.Equal(2, text.Split("ann.sequence(").Length - 1);
        Assert.Equal(text, IrPrinter.Print(IrParser.Parse(text).Module!));
    }

    [Fact]
    public void RejectsASequenceOfASlotCountingNoParameterOfIt()
    {
        var manifest = new AnnotationManifest("views.ann", "views_table.items ann.sequence(count: items)\n", true);
        var diagnostics = new DiagnosticBag();
        CHeaderReader.Read("probe", [new ImportRequest(["views.h"], [], [], [])], new ReadOptions(Target, [], [Path.Combine(GoldenFile.RepositoryRoot(), "tests", "CDelta.Frontend.C.Tests", "Headers")], [], [manifest]), diagnostics);
        Assert.Single(diagnostics.Items, item => item.Code == DiagnosticCode.CD6017);
    }

    [Fact]
    public void AReleaseOnASlotMayNameASlotOfTheSameStruct()
    {
        var manifest = new AnnotationManifest("views.ann", "views_table.take ann.owned(release: drop)\n", true);
        var diagnostics = new DiagnosticBag();
        CImportResult result = CHeaderReader.Read("probe", [new ImportRequest(["views.h"], [], [], [])], new ReadOptions(Target, [], [Path.Combine(GoldenFile.RepositoryRoot(), "tests", "CDelta.Frontend.C.Tests", "Headers")], [], [manifest]), diagnostics);
        Assert.False(diagnostics.HasError, string.Join("\n", diagnostics.Items.Select(i => i.Code + " " + string.Join(",", i.Notes.Select(n => n.Text)))));
        string text = IrPrinter.Print(result.Module);
        Assert.Contains("ann.owned(", text);
        Assert.Equal(text, IrPrinter.Print(IrParser.Parse(text).Module!));
    }

    [Fact]
    public void RejectsARepeatedArgumentOtherThanSuccessAndCallback()
    {
        var manifest = new AnnotationManifest("contexts.ann", "ctx_desc.user ann.context(callback: update, index: 1, index: 2, scope: owner)\n", true);
        var diagnostics = new DiagnosticBag();
        CHeaderReader.Read("probe", [new ImportRequest(["contexts.h"], [], [], [])], new ReadOptions(Target, [], [Path.Combine(GoldenFile.RepositoryRoot(), "tests", "CDelta.Frontend.C.Tests", "Headers")], [], [manifest]), diagnostics);
        Assert.Single(diagnostics.Items, item => item.Code == DiagnosticCode.CD6017);
    }

    [Fact]
    public void ReportsATableThatNamesNoFormOrMoreThanOneAsCd6017()
    {
        var manifest = new AnnotationManifest("tables.ann", "self_table ann.table\ncontext_table ann.table(self: self, context: context)\nobject_table ann.table(object: object, size: missing)\n", true);
        var diagnostics = new DiagnosticBag();
        CHeaderReader.Read("probe", [new ImportRequest(["tables.h"], [], [], [])], new ReadOptions(Target, [], [Path.Combine(GoldenFile.RepositoryRoot(), "tests", "CDelta.Frontend.C.Tests", "Headers")], [], [manifest]), diagnostics);
        Assert.Equal([1, 2, 3], diagnostics.Items.Where(item => item.Code == DiagnosticCode.CD6017).Select(item => item.Location.Line).Order());
    }

    [Fact]
    public void AcceptsAStringPrefixOfConstantsAsTheStatusType()
    {
        var manifest = new AnnotationManifest("prefixed.ann", "prefixed_call ann.status(type: \"OTHER_\", success: zero)\nprefixed_mixed ann.status(type: \"PFX_\", success: zero)\nprefixed_call.0 ann.out\n", true);
        var diagnostics = new DiagnosticBag();
        CImportResult result = CHeaderReader.Read("probe", [new ImportRequest(["prefixed.h"], [], [], [])], new ReadOptions(Target, [], [Path.Combine(GoldenFile.RepositoryRoot(), "tests", "CDelta.Frontend.C.Tests", "Headers")], [], [manifest]), diagnostics);
        Assert.Equal([2, 3], diagnostics.Items.Where(item => item.Code == DiagnosticCode.CD6017).Select(item => item.Location.Line).Order());
        Assert.Contains("ann.status(type=", IrPrinter.Print(result.Module), StringComparison.Ordinal);
    }

    [Fact]
    public void TakesTheCommentOfARedeclaredDeclarationOnce()
    {
        var diagnostics = new DiagnosticBag();
        CImportResult result = CHeaderReader.Read("probe", [new ImportRequest(["redeclared.h"], [], [], [])], Options(), diagnostics);
        Assert.Empty(diagnostics.Items);
        string text = IrPrinter.Print(result.Module);
        Assert.Equal(2, text.Split("ann.table(").Length - 1);
        Assert.Equal(1, text.Split("A table.").Length - 1);
        Assert.Equal(1, text.Split("A forward declaration documented alone.").Length - 1);
    }

    [Fact]
    public void ReportsAnInvalidDocTagOfARedeclaredTypedefOnce()
    {
        var diagnostics = new DiagnosticBag();
        CHeaderReader.Read("probe", [new ImportRequest(["redeclared_typedef.h"], [], [], [])], Options(), diagnostics);
        Assert.Single(diagnostics.Items, item => item.Code == DiagnosticCode.CD6017);
    }

    [Fact]
    public void TheCommentOfAFunctionPointerFieldOrTypedefAnnotatesItsParametersAsAManifestDoes()
    {
        const string lines = "visit_fn.1 ann.borrowed(scope: call)\nvisit_fn.0 ann.optional\nmake_fn.0 ann.out\nmake_fn.2 ann.inout\nmake_fn.1 ann.text\n"
            + "table.add.total ann.out\ntable.add.2 ann.inout\ntable.add.label ann.text\ntable.add.3 ann.bool\ntable.add ann.optional\n"
            + "table.visit.found.name ann.text\ntable.visit.found.1 ann.borrowed(scope: call)\ntable.unnamed_count.count ann.inout\ntable.anonymous.p0 ann.out\ntable.each.name ann.text\n";

        string commented = ReadSlots("slot_comments.h", null);
        string listed = ReadSlots("slot_plain.h", new AnnotationManifest("slots.ann", lines, true));

        Assert.Equal(listed.Replace("slot_plain", "slot_comments", StringComparison.Ordinal), commented);
    }

    [Fact]
    public void TheCommentOfAFunctionPointerTypedefNamesTheParametersOfANestedCallback()
    {
        Assert.Contains("#[ann.cb0.cb1.text]", ReadSlots("slot_nested.h", null), StringComparison.Ordinal);
    }

    [Fact]
    public void RejectsAnAnnLineNamingAParameterTheFunctionPointerLacks()
    {
        var diagnostics = new DiagnosticBag();
        CHeaderReader.Read("probe", [new ImportRequest(["slot_comments_invalid.h"], [], [], [])], Options(), diagnostics);
        Assert.All(diagnostics.Items, item => Assert.Equal(DiagnosticCode.CD6017, item.Code));
        Assert.Equal([2, 5, 8, 11, 15, 17, 19, 23], diagnostics.Items.Select(item => item.Location.Line).Order());
    }

    private static string ReadSlots(string header, AnnotationManifest? manifest)
    {
        var diagnostics = new DiagnosticBag();
        var options = new ReadOptions(Target, [], [Path.Combine(GoldenFile.RepositoryRoot(), "tests", "CDelta.Frontend.C.Tests", "Headers")], [], manifest is null ? [] : [manifest]);
        CImportResult result = CHeaderReader.Read("probe", [new ImportRequest([header], [], [], [])], options, diagnostics);
        Assert.False(diagnostics.HasError, string.Join("\n", diagnostics.Items.Select(i => i.Location.Line + " " + string.Join(",", i.Notes.Select(n => n.Text)))));
        return IrPrinter.Print(result.Module);
    }

    [Fact]
    public void ReportsInvalidDocTagsAsCd6017()
    {
        var diagnostics = new DiagnosticBag();
        CHeaderReader.Read("probe", [new ImportRequest(["annotated_invalid.h"], [], [], [])], Options(), diagnostics);
        Assert.Equal(3, diagnostics.Items.Count(item => item.Code == DiagnosticCode.CD6017));
        Assert.All(diagnostics.Items, item => Assert.Equal(DiagnosticCode.CD6017, item.Code));
    }

    [Fact]
    public void AppliesAManifestOverDocTagsAndReportsItsInvalidLines()
    {
        var manifest = new AnnotationManifest("notes.ann", "# comment\nnote_open.result ann.out(when: always)\nnote_edit.size ann.inout\nmissing ann.out\nnote_close.value ann.nothing\nnote_close\n", true);
        var diagnostics = new DiagnosticBag();
        CImportResult result = CHeaderReader.Read("probe", [new ImportRequest(["annotated.h"], [], [], [])], new ReadOptions(Target, [], [Path.Combine(GoldenFile.RepositoryRoot(), "tests", "CDelta.Frontend.C.Tests", "Headers")], [], [manifest]), diagnostics);
        Assert.Equal(3, diagnostics.Items.Count(item => item.Code == DiagnosticCode.CD6017));
        Assert.Contains(diagnostics.Items, item => item.Location.Path == "notes.ann" && item.Location.Line == 4);
        string text = IrPrinter.Print(result.Module);
        Assert.Contains("#[ann.out(when=slice<u8> const bytes \"always\")] result", text, StringComparison.Ordinal);
        Assert.DoesNotContain("#[ann.out] result", text, StringComparison.Ordinal);
    }

    [Fact]
    public void ReadsTheCStandardLibraryHeaders()
    {
        var diagnostics = new DiagnosticBag();
        IReadOnlyList<string> system = new ClangProvider(new ProcessRunner(), "clang").SystemIncludeDirectories(Target);
        Assert.NotEmpty(system);
        var options = new ReadOptions(Target, system, [], []);
        CImportResult result = CHeaderReader.Read("probe", [new ImportRequest(["stdio.h"], [], [], [])], options, diagnostics);
        Assert.False(diagnostics.HasError, string.Join("\n", diagnostics.Items.Select(i => i.Code + " " + string.Join(",", i.Notes.Select(n => n.Text)))));
        Assert.True(result.Module.FunctionsByKey.ContainsKey("fopen"), "functions: " + string.Join(",", result.Module.FunctionsByKey.Keys.Take(20)) + " unsupported: " + string.Join(",", result.Unsupported.Keys.Take(10)));
        Assert.True(result.Module.FunctionsByKey.ContainsKey("printf"));
        Assert.True(result.Module.StructsByKey.ContainsKey("FILE"), "structs: " + string.Join(",", result.Module.StructsByKey.Keys) + " opaques: " + string.Join(",", result.Module.OpaquesByKey.Keys));
        Assert.Contains(result.Macros, macro => macro.Name == "EOF" && macro.Integer == -1);
        FunctionDecl printf = result.Module.Functions[result.Module.FunctionsByKey["printf"].Index];
        Assert.True(printf.Variadic);
    }

    [Theory]
    [InlineData("zig", Target)]
    [InlineData("zig", "x86_64-windows-gnu")]
    [InlineData("zig", "aarch64-linux-gnu")]
    [InlineData("clang", Target)]
    [InlineData("gcc", Target)]
    public void ReadsAHeaderThatIncludesTheIntrinsicHeaders(string toolchain, string triple)
    {
        var runner = new ProcessRunner();
        var diagnostics = new DiagnosticBag();
        CImportResult result = CHeaderReader.Read("probe", [new ImportRequest(["intrinsics.h"], [], [], [])], ToolchainOptions(toolchain, triple), diagnostics);
        Assert.False(diagnostics.HasError, string.Join("\n", diagnostics.Items.Select(i => i.Code + " " + i.Location.Path + ":" + i.Location.Line + " " + string.Join(",", i.Notes.Select(n => n.Text)))));
        Assert.True(result.Module.FunctionsByKey.ContainsKey("after_intrinsics"));
    }

    [Fact]
    public void ReadsTheOpenMpHeaderOfTheCompilerThatShipsIt()
    {
        var diagnostics = new DiagnosticBag();
        ReadOptions options = ToolchainOptions("gcc", Target);
        CImportResult result = CHeaderReader.Read("probe", [new ImportRequest(["omp.h"], [], [], [])], options, diagnostics);
        Assert.False(diagnostics.HasError, string.Join("\n", diagnostics.Items.Select(i => i.Code + " " + i.Location.Path + ":" + i.Location.Line + " " + string.Join(",", i.Notes.Select(n => n.Text)))));
        Assert.Contains(Path.Combine(options.BuiltinIncludeDirs![0], "omp.h"), result.OpenedFiles!);
    }

    [Fact]
    public void ReportsAnErrorInAFunctionBodyOfAHeaderOutsideTheToolchain()
    {
        var diagnostics = new DiagnosticBag();
        CHeaderReader.Read("probe", [new ImportRequest(["intrinsics_broken.h"], [], [], [])], ToolchainOptions("zig", Target), diagnostics);
        Diagnostic diagnostic = Assert.Single(diagnostics.Items);
        Assert.Equal(DiagnosticCode.CD6001, diagnostic.Code);
        Assert.EndsWith("intrinsics_broken.h", diagnostic.Location.Path, StringComparison.Ordinal);
    }

    [Fact]
    public void ReportsClangErrorsAsCd6001()
    {
        var diagnostics = new DiagnosticBag();
        CHeaderReader.Read("probe", [new ImportRequest(["missing-header.h"], [], [], [])], Options(), diagnostics);
        Assert.Contains(diagnostics.Items, item => item.Code == DiagnosticCode.CD6001);
    }

    [Fact]
    public void ReportsConflictingDefinesAsCd6009()
    {
        var diagnostics = new DiagnosticBag();
        CHeaderReader.Read(
            "probe",
            [new ImportRequest(["sample.h"], ["LEVEL=1"], [], []), new ImportRequest(["sample.h"], ["LEVEL=2"], [], [])],
            Options(),
            diagnostics);
        Assert.Contains(diagnostics.Items, item => item.Code == DiagnosticCode.CD6009);
    }

    private static CImportResult ReadSample(string header)
    {
        var diagnostics = new DiagnosticBag();
        CImportResult result = CHeaderReader.Read("probe", [new ImportRequest([header], [], [], [])], Options(), diagnostics);
        Assert.False(diagnostics.HasError, string.Join("\n", diagnostics.Items.Select(i => i.Code + " " + string.Join(",", i.Notes.Select(n => n.Text)))));
        return result;
    }

    private static ReadOptions ToolchainOptions(string toolchain, string triple)
    {
        var runner = new ProcessRunner();
        IToolchainProvider provider = toolchain switch
        {
            "zig" => new ZigProvider(runner, "zig"),
            "clang" => new ClangProvider(runner, "clang"),
            _ => new GccProvider(runner, "gcc"),
        };
        var directories = ImportDirectories.Of(provider, triple);
        return Options() with { Target = triple, SystemIncludeDirs = directories.System, BuiltinIncludeDirs = directories.Builtin };
    }

    private static ReadOptions Options() =>
        new(Target, [], [Path.Combine(GoldenFile.RepositoryRoot(), "tests", "CDelta.Frontend.C.Tests", "Headers")], []);
}
