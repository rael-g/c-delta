using CDelta.Ir;

namespace CDelta.Core.Tests;

public sealed class ReachabilityCleanupTests
{
    private const string Text = """
        module Sample stage instantiated target x86_64-linux-gnu

        source 1 "Program.cs" "Program.cs"

        fn dropped() -> void extern origin source(csharp) @1:1:1

        fn keeper(#[ann.kept(release=fn() -> void fn release)] value: i32) -> void extern origin source(csharp) @1:1:1

        fn release() -> void extern origin source(csharp) @1:1:1

        fn Sample.Entry() -> void origin source(csharp) @1:1:1 {
        bb0:
          call direct keeper(const i32 1)  @1:1:1
          return  @1:1:1
        }
        """;

    [Fact]
    public void AFunctionNamedByAnAnnotationStaysAndKeepsItsName()
    {
        IrParseResult parsed = IrParser.Parse(Text, _ => TargetTable.TryGet("x86_64-linux-gnu", out Target found) ? found : null);
        Assert.Null(parsed.Error);
        Module module = parsed.Module!;

        ReachabilityCleanup.Run(module, [module.FunctionsByKey["Sample.Entry"]]);

        string printed = IrPrinter.Print(module);
        Assert.Contains("release=fn() -> void fn release)", printed);
        Assert.DoesNotContain("fn dropped", printed);
    }
}
