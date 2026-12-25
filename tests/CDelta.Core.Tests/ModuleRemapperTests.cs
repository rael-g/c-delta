using CDelta.Diagnostics;
using CDelta.Ir;

namespace CDelta.Core.Tests;

public sealed class ModuleRemapperTests
{
    private const string Header = """
        module Sample stage lowered target x86_64-linux-gnu

        source 1 "Program.cs" "Program.cs"


        """;

    [Fact]
    public void AConstantNamingAFunctionNamesTheSameFunctionAfterTheRemap()
    {
        string printed = Remap("""
            fn unused() -> void extern origin source(csharp) @1:1:1

            fn keeper(#[ann.kept(release=fn() -> void fn release)] value: i32) -> void extern origin source(csharp) @1:1:1

            fn release() -> void extern origin source(csharp) @1:1:1

            fn other() -> void extern origin source(csharp) @1:1:1

            fn Sample.Entry() -> void origin source(csharp) @1:1:1 {
            bb0:
              call direct keeper(const i32 1)  @1:1:1
              call direct other()  @1:1:1
              return  @1:1:1
            }
            """);

        Assert.Contains("release=fn() -> void fn release)", printed);
    }

    [Fact]
    public void AConstantNamingAGlobalAddressesTheSameGlobalAfterTheRemap()
    {
        string printed = Remap("""
            global Sample.Unused: i32 mutable = i32 0 origin source(csharp) @1:1:1

            global Sample.Target: i32 mutable = i32 1 origin source(csharp) @1:1:1

            global Sample.First: i32 mutable export("first") = i32 2 origin source(csharp) @1:1:1

            global Sample.Second: i32 mutable export("second") = i32 3 origin source(csharp) @1:1:1

            fn keeper(#[ann.kept(data=ptr<i32> &Sample.Target)] value: i32) -> void extern origin source(csharp) @1:1:1

            fn Sample.Entry() -> void origin source(csharp) @1:1:1 {
            bb0:
              call direct keeper(const i32 1)  @1:1:1
              return  @1:1:1
            }
            """);

        Assert.Contains("data=ptr<i32> &Sample.Target)", printed);
    }

    [Fact]
    public void DeclarationsThatNameThemselvesAreRemappedOnce()
    {
        string printed = Remap("""
            global Sample.Loop: ptr<u8> export("loop") = ptr<u8> &Sample.Loop origin source(csharp) @1:1:1

            fn release(#[ann.kept(release=fn(i32) -> void fn release)] value: i32) -> void extern origin source(csharp) @1:1:1

            fn Sample.Entry() -> void origin source(csharp) @1:1:1 {
            bb0:
              call direct release(const i32 1)  @1:1:1
              return  @1:1:1
            }
            """);

        Assert.Contains("release=fn(i32) -> void fn release)", printed);
        Assert.Contains("= ptr<u8> &Sample.Loop", printed);
    }

    private static string Remap(string declarations)
    {
        IrParseResult parsed = IrParser.Parse(
            Header + declarations,
            name => TargetTable.TryGet(name, out Target found) ? found : null);
        Assert.Null(parsed.Error);
        Module source = parsed.Module!;
        var diagnostics = new DiagnosticBag();

        var bodies = new DictionaryBodyProvider(source);
        Module remapped = new Instantiator(source, bodies, diagnostics)
            .Run([source.FunctionsByKey["Sample.Entry"]]);

        Assert.False(diagnostics.HasError);
        return IrPrinter.Print(remapped);
    }
}
