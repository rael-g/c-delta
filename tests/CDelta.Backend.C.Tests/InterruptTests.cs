using CDelta.Core;
using CDelta.Core.Tests;
using CDelta.Diagnostics;
using CDelta.Ir;

namespace CDelta.Backend.C.Tests;

public sealed class InterruptTests
{
    private const string Program = """
        module Interrupts stage lowered

        source 1 "$ROOT/Interrupts.cs" "Interrupts.cs"

        #[cdelta.Export]
        #[cdelta.Interrupt(kind=i32 0)]
        fn Gen.Tick() -> void export("tick") origin source(csharp) @1:1:1 {
        bb0:
          return  @1:1:3
        }

        """;

    private static (Module? Module, DiagnosticBag Diagnostics) Compile(string target)
    {
        IrParseResult parsed = IrParser.Parse(Program);
        Assert.True(parsed.Module is not null, parsed.Error);
        Assert.True(TargetTable.TryGet(target, out Target description));
        var bag = new DiagnosticBag();
        Module? final = CorePipeline.Run(parsed.Module!, new DictionaryBodyProvider(parsed.Module!), new CoreOptions(BuildMode.Debug, description), bag);
        return (final, bag);
    }

    [Fact]
    public void AHandlerGetsTheAttributeOfItsKind()
    {
        (Module? final, DiagnosticBag bag) = Compile("thumbv7em-none-eabi");

        Assert.False(bag.HasError);
        string program = StageGolden.Generate(final!, new BackendOptions(false, false), "InterruptTests.Program").Program;
        Assert.Contains("__attribute__((interrupt(\"IRQ\"))) void tick(void)", program, StringComparison.Ordinal);
        Assert.DoesNotContain("@@", program, StringComparison.Ordinal);
    }

    [Fact]
    public void AKindOfAnotherTargetIsCd6013()
    {
        (_, DiagnosticBag bag) = Compile("riscv32imac-none-elf");

        Assert.Contains(bag.Items, item => item.Code == DiagnosticCode.CD6013);
    }
}
