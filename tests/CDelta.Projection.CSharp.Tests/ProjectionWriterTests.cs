using CDelta.Frontend.C;
using CDelta.Frontend.CSharp;
using CDelta.Frontend.CSharp.Rules;
using CDelta.Projection.Tests;
using CDelta.Tests;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace CDelta.Projection.CSharp.Tests;

public sealed class ProjectionWriterTests
{
    private const string RawNamespace = "Imports";
    private const string RawClassName = "C";

    public static IEnumerable<TheoryDataRow<string>> Names() => Fixtures.All.Select(f => new TheoryDataRow<string>(f.Name));

    [Theory]
    [MemberData(nameof(Names))]
    public void WritesTheSourceAndTheSurface(string name)
    {
        Fixture fixture = Fixtures.All.Single(f => f.Name == name);
        (ProjectionOutput output, _) = Generate(fixture);
        GoldenFile.AssertMatches(Golden(name + SourceFiles.Extension), output.Source);
        GoldenFile.AssertMatches(Golden(name + ".surface"), output.Surface);
    }

    [Theory]
    [MemberData(nameof(Names))]
    public async Task TheSourceBindsAndPassesTheSubsetChecker(string name)
    {
        Fixture fixture = Fixtures.All.Single(f => f.Name == name);
        (ProjectionOutput output, string stub) = Generate(fixture);
        string std = Path.Combine(GoldenFile.RepositoryRoot(), "lib", "std");
        List<SourceInput> sources = [.. Directory.GetFiles(std, "*" + SourceFiles.Extension, SearchOption.AllDirectories).Order(StringComparer.Ordinal)
            .Select(file => new SourceInput(file, Path.GetRelativePath(std, file), File.ReadAllText(file)))];
        sources.Add(new SourceInput("stub.cs", "stub.cs", stub));
        sources.Add(new SourceInput("access.cs", "access.cs", "namespace " + RawNamespace + " { public static unsafe partial class " + RawClassName + " { } }"));
        sources.Add(new SourceInput("extra.cs", "extra.cs", fixture.Extra));
        sources.Add(new SourceInput(name + ".projection.cs", name + ".projection.cs", output.Source));
        CSharpCompilation compilation = CompilationFactory.Create(sources, MetadataReference.CreateFromFile(Path.Combine(AppContext.BaseDirectory, "CDelta.Corelib.dll")), "Projected", [], []);
        System.Collections.Immutable.ImmutableArray<Diagnostic> all = await compilation.WithAnalyzers(SubsetAnalyzers.Create()).GetAllDiagnosticsAsync(TestContext.Current.CancellationToken);
        string[] errors = [.. all.Where(d => d.Severity == DiagnosticSeverity.Error && StoredArrayDiagnostics.Reports(compilation, d) && d.Location.SourceTree?.FilePath is { } path && (path == "stub.cs" || path.EndsWith(".projection.cs", StringComparison.Ordinal)))
            .Select(d => d.Location.SourceTree!.FilePath + ":" + (d.Location.GetLineSpan().StartLinePosition.Line + 1) + " " + d.Id + " " + d.GetMessage())];
        Assert.True(errors.Length == 0, string.Join("\n", errors));
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void InternalAccessibilityLeavesNoPublicType(string name)
    {
        Fixture fixture = Fixtures.All.Single(f => f.Name == name);
        ProjectionAnalysis analysis = fixture.Analyze(fixture.Import());
        ProjectionOutput output = ProjectionWriter.Write(analysis, new ProjectionWriterOptions(RawNamespace + "." + RawClassName, ProjectionAccessibility.Internal));
        string[] declarations = [.. output.Source.Split('\n').Where(line => line.StartsWith("    public ", StringComparison.Ordinal))];
        Assert.Empty(declarations);
        Assert.Contains("    internal ", output.Source);
    }

    [Fact]
    public void UnknownFollowsTheHighestValueOfTheStatusTypeOrTheSmallestUnusedOne()
    {
        (ProjectionOutput output, _) = Generate(Fixtures.Status);
        Assert.Contains("Unknown = 6,", output.Source);
        Assert.Contains("Unknown = 2,", output.Source);
    }

    [Fact]
    public void AMaskLeavesTheMembersWithBitsOutsideItOutOfTheStatusEnums()
    {
        (ProjectionOutput output, _) = Generate(Fixtures.Status);
        int errors = output.Source.IndexOf("enum MaskedStatusError", StringComparison.Ordinal);
        string body = output.Source[errors..output.Source.IndexOf('}', errors)];
        Assert.Contains("Unknown = 3,", body);
        Assert.DoesNotContain("Wide", body);
    }

    [Fact]
    public void AReturnedStructPointerIsWrittenAsAReference()
    {
        (ProjectionOutput output, _) = Generate(Fixtures.Pointers);
        Assert.Contains("public static ref Vec Origin()", output.Source);
        Assert.Contains("public static ref readonly Vec Unit()", output.Source);
        Assert.Contains("return ref Unsafe.AsRef<Vec>((void*)raw);", output.Source);
        Assert.Contains("return (Imports.C.pt_vec*)Unsafe.AsPointer(ref Unsafe.AsRef(in cdResult));", output.Source);
    }

    [Fact]
    public void AnOptionalConstStructPointerIsPassedAsTheAddressOfACopy()
    {
        (ProjectionOutput output, _) = Generate(Fixtures.Pointers);
        Assert.Contains("public static int Weigh(Vec? vec = default)", output.Source);
        Assert.Contains("Vec vecCopy = vec.HasValue ? vec.Value : default;", output.Source);
        Assert.Contains("vec.HasValue ? (Imports.C.pt_vec*)Unsafe.AsPointer(ref vecCopy) : null", output.Source);
        Assert.Contains("vec == null ? null : (Vec?)", output.Source);
    }

    [Fact]
    public void AnOutputTextIsDecodedAfterTheCall()
    {
        (ProjectionOutput output, _) = Generate(Fixtures.Pointers);
        Assert.Contains("public static void Name(out string text)", output.Source);
        Assert.Contains("text = Api.ToText((byte*)textRaw);", output.Source);
        Assert.Contains("public static Result<string?, StatusError> Read()", output.Source);
        Assert.Contains("return Api.ToOptionalText((byte*)textRaw);", output.Source);
    }

    [Fact]
    public void AReturnedSequenceIsWrittenAsASpanOverWhatCHolds()
    {
        (ProjectionOutput output, _) = Generate(Fixtures.Pointers);
        Assert.Contains("public static ReadOnlySpan<int> List()", output.Source);
        Assert.Contains("return raw == null ? default : new ReadOnlySpan<int>((int*)raw, checked((int)countRaw));", output.Source);
        Assert.Contains("public static Span<float> Cells(uint count)", output.Source);
        Assert.Contains("public static ReadOnlySpan<byte> Bytes()", output.Source);
        Assert.Contains("*count = checked((uint)cdResult.Length);", output.Source);
    }

    [Fact]
    public void ATypedOutputIsWrittenAsAGenericOutPointer()
    {
        (ProjectionOutput output, _) = Generate(Fixtures.Pointers);
        Assert.Contains("public static void Buffer<T>(out T* data) where T : unmanaged", output.Source);
        Assert.Contains("data = (T*)dataRaw;", output.Source);
        Assert.Contains("cdThis.Mapped(out cdResult1);", output.Source);
        Assert.Contains("void Mapped(out byte* data);", output.Source);
    }

    [Fact]
    public void ATypedSlotParameterIsOverBytes()
    {
        (ProjectionOutput output, _) = Generate(Fixtures.Pointers);
        Assert.Contains("void Note(ref byte data);", output.Source);
        Assert.Contains("int Peek(in byte data);", output.Source);
        Assert.Contains("cdThis.Note(ref Unsafe.AsRef<byte>((void*)data));", output.Source);
    }

    [Fact]
    public void ASequenceOfTablesIsPassedAsItIs()
    {
        (ProjectionOutput output, _) = Generate(Fixtures.Pointers);
        Assert.Contains("public static int Sum(ReadOnlySpan<ISign> signs)", output.Source);
        Assert.Contains("public static void Reorder(Span<ISign> signs)", output.Source);
        Assert.Contains("(Imports.C.pt_sign**)Unsafe.AsPointer(in signs.GetPinnableReference())", output.Source);
        Assert.Contains("cdThis.Hang(new ReadOnlySpan<ISign>((void*)signs, checked((int)count)));", output.Source);
    }

    [Fact]
    public void AnOwnerEndedBySlotCallsThatSlotOfItsSource()
    {
        (ProjectionOutput output, _) = Generate(Fixtures.Pointers);
        Assert.Contains("public IStore Source;", output.Source);
        Assert.Contains("Source.Drop(this);", output.Source);
        Assert.Contains("Source = cdSelf", output.Source);
        Assert.Contains("void Drop(Item item);", output.Source);
        Assert.DoesNotContain("no implementation pt_store", output.Surface);
    }

    [Fact]
    public void TheDefaultBodyOfAnOptionalSlotThatReturnsWhatItFillsReturnsDefault()
    {
        var fixture = new Fixture(
            "fills",
            "Fills",
            ["fills.h"],
            [],
            """
            fills_table ann.table(self: self)
            fills_table.drain ann.optional
            fills_table.drain.items ann.sequence(count: capacity, written: written)
            """,
            "prefix fills_\nname fills_table Fills",
            [Path.Combine(GoldenFile.RepositoryRoot(), "tests", "CDelta.Projection.Tests", "Headers")]);
        (ProjectionOutput output, _) = Generate(fixture);
        Assert.Contains("return default;", InterfaceBody(output.Source, "IFills"));
    }

    [Fact]
    public void AnOptionalSlotNoStructCanAnswerLeavesTheTableItsOf()
    {
        Fixture fixture = Fixtures.Slots with { Manifest = Fixtures.Slots.Manifest + "\nwalk_table.labels ann.optional" };
        (ProjectionOutput output, _) = Generate(fixture);
        Assert.DoesNotContain("no implementation walk_table", output.Surface);
        Assert.Contains("public static IWalk Of<T>(ref T", output.Source);
        Assert.Contains("typeof(WalkBridge), LeftNull = [\"Labels\"])]", output.Source);
        Assert.DoesNotContain("cdTable->labels = ", output.Source);
        Assert.Contains("cdTable->each = ", output.Source);
    }

    [Fact]
    public void ARequiredSlotNoStructCanAnswerStillLeavesTheTableWithNoOf()
    {
        (ProjectionOutput output, _) = Generate(Fixtures.Slots);
        Assert.Contains("no implementation walk_table.labels: text sequence", output.Surface);
        Assert.DoesNotContain("public static IWalk Of<T>(ref T", output.Source);
    }

    [Fact]
    public void TheDelegateOfACallbackInAStructFieldIsNamedAfterTheStructTheFieldAndTheParameter()
    {
        var fixture = new Fixture(
            "hooks",
            "Hooks",
            ["hooks.h"],
            [],
            """
            hooks_desc.user ann.context(callback: each, callback: scan, index: 0, scope: owner)
            hooks_desc.each.data ann.context(callback: visit, index: 1, scope: call)
            hooks_desc.scan.data ann.context(callback: 1, index: 1, scope: call)
            hooks_pump.drain.data ann.context(callback: visit, index: 1, scope: call)
            """,
            "prefix hooks_",
            [Path.Combine(GoldenFile.RepositoryRoot(), "tests", "CDelta.Projection.Tests", "Headers")]);
        (ProjectionOutput output, _) = Generate(fixture);
        string[] delegates = [.. output.Source.Split('\n').Where(line => line.Contains(" delegate int ", StringComparison.Ordinal)).Select(line => line.Trim())];
        Assert.Equal(["public unsafe delegate int DescEachVisit(int value);", "public unsafe delegate int DescScanArg1(int value);", "public unsafe delegate int PumpDrainVisit(int value);"], delegates.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void TheDelegateOfACallbackInAStructFieldIsNamedAfterItsTypedef()
    {
        var fixture = new Fixture(
            "slot_typedefs",
            "Slots",
            ["slot_typedefs.h"],
            [],
            """
            slots_desc.user ann.context(callback: walk, callback: each, index: 0, scope: owner)
            slots_desc.walk.data ann.context(callback: visit, index: 1, scope: call)
            slots_desc.each.data ann.context(callback: visit, index: 1, scope: call)
            slots_pump.drain.data ann.context(callback: visit, index: 1, scope: call)
            slots_table ann.table(self: self)
            slots_table.tick.data ann.context(callback: visit, index: 1, scope: call)
            """,
            "prefix slots_",
            [Path.Combine(GoldenFile.RepositoryRoot(), "tests", "CDelta.Projection.Tests", "Headers")]);
        (ProjectionOutput output, _) = Generate(fixture);
        string[] delegates = [.. output.Source.Split('\n').Where(line => line.Contains(" delegate int ", StringComparison.Ordinal)).Select(line => line.Trim())];
        Assert.Equal(["public unsafe delegate int DescEachVisit(int value);", "public unsafe delegate int DrainVisitor(int value);", "public unsafe delegate int TickVisitor(int value);", "public unsafe delegate int WalkVisitor(int value);"], delegates.Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CallbacksOfOneTypedefShareItsDelegateOnlyWhenTheyProjectAlike(bool dotNet)
    {
        var fixture = new Fixture(
            "shared_typedefs",
            "Shared",
            ["shared_typedefs.h"],
            [],
            """
            shared_each.data ann.context(callback: visit, index: 1, scope: call)
            shared_same.data ann.context(callback: visit, index: 1, scope: call)
            shared_stop.visit ann.stop(when: nonzero)
            shared_stop.data ann.context(callback: visit, index: 1, scope: call)
            shared_all.visit ann.stop(when: nonzero)
            shared_all.data ann.context(callback: visit, index: 1, scope: call)
            shared_note.0 ann.text
            shared_say.data ann.context(callback: note, index: 1, scope: call)
            shared_warn.data ann.context(callback: note, index: 1, scope: call)
            shared_desc.user ann.context(callback: run, index: 0, scope: owner)
            shared_desc.run.log.0 ann.text
            shared_desc.run.data ann.context(callback: log, index: 1, scope: call)
            shared_table ann.table(self: self)
            shared_table.tell.log.0 ann.text ann.optional
            shared_table.tell.data ann.context(callback: log, index: 1, scope: call)
            """,
            "prefix shared_",
            [Path.Combine(GoldenFile.RepositoryRoot(), "tests", "CDelta.Projection.Tests", "Headers")]);
        string source = dotNet
            ? ProjectionWriter.WriteDotNet(fixture.Analyze(fixture.Import()), new ProjectionWriterOptions(RawNamespace + "." + RawClassName)).Source
            : Generate(fixture).Output.Source;
        string[] delegates = [.. source.Split('\n').Where(line => line.Contains(" delegate ", StringComparison.Ordinal) && line.EndsWith(");", StringComparison.Ordinal) && !line.Contains("delegate*", StringComparison.Ordinal)).Select(line => line.Trim()[line.Trim().IndexOf(" delegate ", StringComparison.Ordinal)..].Trim())];
        string text = dotNet ? "string" : "CString";
        string[] field = ["delegate void DescRun(DescRunLog log);", "delegate void DescRunLog(" + text + " message);"];
        Assert.Equal(["delegate bool AllVisit(int value);", "delegate bool StopVisit(int value);", "delegate int Step(int value);", .. field, "delegate void Note(" + text + " message);", "delegate void TableTellLog(" + text + "? message);"], delegates.Order(StringComparer.Ordinal));
        Assert.Contains("StopVisitTrampoline", source, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheParametersOfADelegateAreNamedAsTheDeclaratorNamesThem(bool dotNet)
    {
        var fixture = new Fixture(
            "param_names",
            "Names",
            ["param_names.h"],
            [],
            """
            names_each.data ann.context(callback: visit, index: 1, scope: call)
            names_inline.data ann.context(callback: report, index: 2, scope: call)
            names_listen.data ann.context(callback: note, index: 2, scope: once)
            names_desc.user ann.context(callback: run, index: 0, scope: owner)
            names_desc.run.data ann.context(callback: step, index: 1, scope: call)
            names_table ann.table(self: self)
            names_table.tick.log.0 ann.text
            names_table.tick.data ann.context(callback: log, index: 1, scope: call)
            """,
            "prefix names_",
            [Path.Combine(GoldenFile.RepositoryRoot(), "tests", "CDelta.Projection.Tests", "Headers")]);
        string source = dotNet
            ? ProjectionWriter.WriteDotNet(fixture.Analyze(fixture.Import()), new ProjectionWriterOptions(RawNamespace + "." + RawClassName)).Source
            : Generate(fixture).Output.Source;
        Assert.Contains(" delegate int Visit(int itemValue);", source, StringComparison.Ordinal);
        Assert.Contains(" delegate int InlineReport(int code, int arg1);", source, StringComparison.Ordinal);
        Assert.Contains(" delegate int DescRunStep(int amount);", source, StringComparison.Ordinal);
        Assert.Contains(" delegate void TableTickLog(" + (dotNet ? "string" : "CString") + " message);", source, StringComparison.Ordinal);
        if (!dotNet)
        {
            Assert.Contains(" delegate void ListenNote(int self, int @params);", source, StringComparison.Ordinal);
            Assert.DoesNotContain("void* self, int self", source, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void ATableBecomesAnInterfaceMarkedWithItsFormAndBridge()
    {
        (ProjectionOutput output, _) = Generate(Fixtures.Tables);
        Assert.Contains("[CTable(typeof(Imports.C.meter_table), CTableForm.Self, typeof(MeterBridge))]\n    public interface IMeter", output.Source);
        Assert.Contains("[CTable(typeof(Imports.C.emitter_table), CTableForm.Context, typeof(EmitterBridge))]\n    public interface IEmitter", output.Source);
        Assert.Contains("[CTable(typeof(Imports.C.source_table), CTableForm.Object, typeof(SourceBridge))]\n    public interface ISource", output.Source);
        Assert.DoesNotContain("internal", InterfaceBody(output.Source, "IMeter"));
        Assert.DoesNotContain("IData", output.Source);
        Assert.DoesNotContain("IStray", output.Source);
    }

    [Fact]
    public void AnOptionalSlotIsAMethodWithADefaultBodyAndIsCheckedAgainstTheSize()
    {
        (ProjectionOutput output, _) = Generate(Fixtures.Tables);
        Assert.Contains("void Tick(int amount)\n        {\n        }", output.Source);
        Assert.Contains("if (cdTable->tick == null || (nuint)((byte*)&cdTable->tick - (byte*)cdTable) + (nuint)sizeof(void*) > (nuint)cdTable->size)", output.Source);
        Assert.Contains("cdTable->size = checked((nuint)sizeof(Imports.C.meter_table));", output.Source);
        Assert.Contains("if ((cdImplemented & 8UL) != 0)", output.Source);
    }

    [Fact]
    public void EveryPlaceTheCDeclarationsHoldATableHoldsTheInterface()
    {
        (ProjectionOutput output, _) = Generate(Fixtures.Tables);
        Assert.Contains("public static IMeter Default()", output.Source);
        Assert.Contains("public static void Make(out IMeter result)", output.Source);
        Assert.Contains("public static int Use(IMeter meter)", output.Source);
        Assert.Contains("public static void Run(IEmitter table, int count)", output.Source);
        Assert.Contains("public static int Total(ISource source, int count)", output.Source);
        Assert.Contains("(void*)EmitterBridge.RawSelf(table)", output.Source);
    }

    [Fact]
    public void ASlotFunctionFindsTheStructFromTheAddressItReceivesAndAnswersTheStatus()
    {
        (ProjectionOutput output, _) = Generate(Fixtures.Tables);
        Assert.Contains("ref T cdThis = ref Unsafe.AsRef<T>(self);", output.Source);
        Assert.Contains("return (Imports.C.slot_status)(long)cdResult.Error;", output.Source);
        Assert.Contains("*previous = cdResult.Value;", output.Source);
        Assert.Contains("return (Imports.C.slot_status)0L;", output.Source);
    }

    [Fact]
    public void ATableChosenByTheCallerIsGenericOverItsInterface()
    {
        (ProjectionOutput output, _) = Generate(Fixtures.Registry);
        Assert.Contains("public static T Get<[CTableValue] T>(CString name)", output.Source);
        Assert.Contains("Unsafe.BitCast<nint, T>((nint)raw)", output.Source);
        Assert.Contains("public static void Put<[CTableValue] T>(CString name, T table)", output.Source);
        Assert.Contains("public static Result<T, StatusError> Find<[CTableValue] T>(CString name)", output.Source);
        Assert.Contains("skip registry_mixed: ann.typed\n", output.Surface);
    }

    [Fact]
    public void ACallbackKeptPastTheCallIsADelegateWhoseCellItsOwnerFrees()
    {
        (ProjectionOutput output, _) = Generate(Fixtures.Kept);
        Assert.Contains("[AllocationPanic]\n        public void HubOn(IAllocator allocator, [Stored] Hook hook)", output.Source);
        Assert.Contains("CallbackCells.Chain(ref _callbacks, cdCell2);", output.Source);
        Assert.Contains("CallbackCells.FreeChain(ref _callbacks);", output.Source);
        Assert.Contains("return new Hub { Handle = raw, _callbacks = cdCell1 };", output.Source);
        Assert.Contains("skip kept_loose: ann.context\n", output.Surface);
        Assert.Contains("skip kept_watch_set: ann.context\n", output.Surface);
    }

    private static string InterfaceBody(string source, string name)
    {
        int start = source.IndexOf("interface " + name, StringComparison.Ordinal);
        return source[start..source.IndexOf('}', start)];
    }

    private static string Golden(string name) => Path.Combine(GoldenFile.AreaPath("CDelta.Projection.CSharp.Tests", "Projections"), name);

    private static (ProjectionOutput Output, string Stub) Generate(Fixture fixture)
    {
        CImportResult import = fixture.Import();
        ProjectionAnalysis analysis = fixture.Analyze(import);
        ProjectionOutput output = ProjectionWriter.Write(analysis, new ProjectionWriterOptions(RawNamespace + "." + RawClassName));
        List<StubMacro> macros = [.. import.Macros.Select(m => new StubMacro(m.Name, (StubMacroKind)(int)m.Kind, m.CType, m.Integer, m.Float, m.Text, m.Type))];
        string stub = StubWriter.Write(import.Module, macros, import.Unsupported, new StubOptions(RawNamespace, RawClassName, fixture.Only));
        return (output, stub);
    }
}
