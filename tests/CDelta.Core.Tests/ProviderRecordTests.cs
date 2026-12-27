using CDelta.Diagnostics;
using CDelta.Ir;
using System.Collections.Immutable;

namespace CDelta.Core.Tests;

public sealed class ProviderRecordTests
{
    [Fact]
    public void AReplayAnswersWhatWasRecordedAndGrowsTheModule()
    {
        ProviderRecord record = ProviderRecordReader.Read(Recorded())!;
        var diagnostics = new DiagnosticBag();
        var replay = new ReplayBodyProvider(record, diagnostics);
        int functions = record.Module.Functions.Count;

        Body? body = replay.Lower(new FunctionId(0));
        ImmutableArray<FunctionId> methods = replay.Methods(new StructId(3));

        Assert.NotNull(body);
        Assert.Equal([new FunctionId(functions)], methods);
        Assert.Equal(new FunctionId(functions), record.Module.FunctionsByKey["Sample.Added"]);
        Diagnostic reported = Assert.Single(diagnostics.Items);
        Assert.Equal((DiagnosticCode.CD9001, "Program.csz", 3, 5), (reported.Code, reported.Location.Path, reported.Location.Line, reported.Location.Column));
        Assert.Equal("detail", Assert.Single(reported.Notes).Text);
        Assert.True(replay.Finished);
    }

    [Fact]
    public void ARecordIsWrittenAsItWasRead()
    {
        byte[] recorded = Recorded();

        Assert.Equal(recorded, ProviderRecordWriter.Write(ProviderRecordReader.Read(recorded)!));
    }

    [Fact]
    public void ARequestOutOfOrderFails()
    {
        var replay = new ReplayBodyProvider(ProviderRecordReader.Read(Recorded())!, new DiagnosticBag());

        InvalidOperationException failure = Assert.Throws<InvalidOperationException>(() => replay.Methods(new StructId(3)));

        Assert.Contains("request 0", failure.Message);
    }

    [Fact]
    public void ARequestPastTheEndFails()
    {
        var replay = new ReplayBodyProvider(ProviderRecordReader.Read(Recorded())!, new DiagnosticBag());
        replay.Lower(new FunctionId(0));
        replay.Methods(new StructId(3));

        Assert.Throws<InvalidOperationException>(() => replay.HasErrors(new FunctionId(0)));
    }

    [Fact]
    public void EveryRequestKindIsRecordedAndReplayed()
    {
        var module = new Module("Sample");
        var diagnostics = new DiagnosticBag();
        Target target = TargetTable.TryGet("x86_64-linux-gnu", out Target found) ? found : default;
        var facts = new RecordedFacts((int)BuildMode.Debug, target, true, false, [], "/sample", null);
        var recording = new RecordingBodyProvider(new Answering(), module, diagnostics, facts);
        List<string> asked = Ask(recording);

        var replay = new ReplayBodyProvider(ProviderRecordReader.Read(recording.Record())!, diagnostics);

        Assert.Equal(asked, Ask(replay));
        Assert.True(replay.Finished);
    }

    private static List<string> Ask(IBodyProvider provider) =>
    [
        provider.Lower(new FunctionId(1))?.ToString() ?? "none",
        string.Join(' ', provider.Methods(new StructId(2))),
        string.Join(' ', provider.Methods(new InterfaceId(3))),
        string.Join(' ', provider.Interfaces(new StructId(4))),
        string.Join(' ', provider.GenericMethods(new StructId(5))),
        string.Join(' ', provider.Constructors(new StructId(6))),
        string.Join(' ', provider.GenericMethods(new InterfaceId(7))),
        provider.HasErrors(new FunctionId(8)).ToString(),
        string.Join(' ', provider.References(new StructId(9))),
        string.Join(' ', provider.References(new EnumId(10))),
        string.Join(' ', provider.References(new UnionId(11))),
        string.Join(' ', provider.References(new InterfaceId(12))),
        string.Join(' ', provider.References(new FunctionId(13))),
    ];

    private sealed class Answering : IBodyProvider
    {
        public Body? Lower(FunctionId function) => null;

        public ImmutableArray<FunctionId> Methods(StructId structure) => [new(2)];

        public ImmutableArray<FunctionId> Methods(InterfaceId contract) => [new(3)];

        public ImmutableArray<TypeId> Interfaces(StructId structure) => [new(4)];

        public ImmutableArray<FunctionId> GenericMethods(StructId structure) => [new(5)];

        public ImmutableArray<FunctionId> Constructors(StructId structure) => [new(6)];

        public ImmutableArray<FunctionId> GenericMethods(InterfaceId contract) => [new(7)];

        public bool HasErrors(FunctionId function) => true;

        public ImmutableArray<Reference> References(StructId structure) => Use(9);

        public ImmutableArray<Reference> References(EnumId enumeration) => Use(10);

        public ImmutableArray<Reference> References(UnionId union) => Use(11);

        public ImmutableArray<Reference> References(InterfaceId contract) => Use(12);

        public ImmutableArray<Reference> References(FunctionId function) => Use(13);

        private static ImmutableArray<Reference> Use(int within) => [new(new TypeId(within), SourceSpan.None)];
    }

    [Fact]
    public void ATruncatedRecordIsNotReadOrEndsEarly()
    {
        byte[] recorded = Recorded();
        int whole = ProviderRecordReader.Read(recorded)!.Exchanges.Count;

        for (int length = 0; length < recorded.Length; length++)
        {
            ProviderRecord? cut = ProviderRecordReader.Read(recorded.AsSpan(0, length));
            Assert.True(cut is null || cut.Exchanges.Count < whole, "cut at " + length);
        }
    }

    private static byte[] Recorded()
    {
        Target target = TargetTable.TryGet("x86_64-linux-gnu", out Target found) ? found : default;
        var module = new Module("Sample") { Target = target };
        var builder = new ModuleBuilder(module);
        TypeId i32 = builder.Primitive(TypeKind.I32);
        FunctionId twice = builder.DeclareFunction("Sample.Twice", "Sample.Twice", SourceSpan.None, Origin.Synthetic, [], false, i32, CallConv.Default, LinkageKind.Internal, null, []);
        var body = new Body();
        var f = new FunctionBuilder(module, body);
        f.SetBlock(f.NewBlock());
        f.Return(f.Const(builder.IntConstant(i32, 2)), SourceSpan.None);
        builder.SetBody(twice, body);
        var diagnostics = new DiagnosticBag();
        var facts = new RecordedFacts((int)BuildMode.Debug, target, true, false, [new RecordedOption("Name", "value", null)], "/sample", [new RecordedRoot("Dep", "/dep")], new RecordedHook(1, [new RecordedInput("data.txt", "/sample/data.txt", [1, 2])], "abc"));
        var recording = new RecordingBodyProvider(new Growing(module, diagnostics), module, diagnostics, facts);
        recording.Lower(new FunctionId(0));
        recording.Methods(new StructId(3));
        return recording.Record();
    }

    private sealed class Growing(Module module, DiagnosticBag diagnostics) : IBodyProvider
    {
        public Body? Lower(FunctionId function)
        {
            diagnostics.Add(DiagnosticCode.CD9001, new Location("Program.csz", 3, 5), new Note(null, "detail"));
            return module.Bodies[function.Index];
        }

        public ImmutableArray<FunctionId> Methods(StructId structure)
        {
            var builder = new ModuleBuilder(module);
            FunctionId added = builder.DeclareFunction("Sample.Added", "Sample.Added", SourceSpan.None, Origin.Synthetic, [], false, builder.Primitive(TypeKind.Void), CallConv.Default, LinkageKind.Internal, null, []);
            return [added];
        }
    }
}
