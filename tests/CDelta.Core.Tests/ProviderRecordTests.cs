using CDelta.Diagnostics;
using CDelta.Ir;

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
        System.Collections.Immutable.ImmutableArray<FunctionId> methods = replay.Methods(new StructId(3));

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
        var facts = new RecordedFacts((int)BuildMode.Debug, target, true, false, [new RecordedOption("Name", "value", null)], "/sample", [new RecordedRoot("Dep", "/dep")]);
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

        public System.Collections.Immutable.ImmutableArray<FunctionId> Methods(StructId structure)
        {
            var builder = new ModuleBuilder(module);
            FunctionId added = builder.DeclareFunction("Sample.Added", "Sample.Added", SourceSpan.None, Origin.Synthetic, [], false, builder.Primitive(TypeKind.Void), CallConv.Default, LinkageKind.Internal, null, []);
            return [added];
        }
    }
}
