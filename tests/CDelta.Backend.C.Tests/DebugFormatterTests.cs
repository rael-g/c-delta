using CDelta.Core;
using CDelta.Ir;
using CDelta.Tests;

namespace CDelta.Backend.C.Tests;

public sealed class DebugFormatterTests
{
    private const string Program = """
        module Shapes stage lowered

        source 1 "$ROOT/Shapes.cs" "Shapes.cs"

        enum Gen.Color: i32 origin source(csharp) @1:1:1 {
          Red = 0
          Green = 1
          Blue = 2
        }

        struct Gen.A layout c origin source(csharp) @1:2:1 {
          x: i32
        }

        struct Gen.B layout c origin source(csharp) @1:3:1 {
          y: i64
        }

        union Gen.U of interface Gen.IShape @1:4:1 {
          struct Gen.A
          struct Gen.B
        }

        interface Gen.IShape @1:5:1 {
          fn Get() -> i32
        }

        #[cdelta.EntryPoint]
        fn Gen.Main() -> i32 origin source(csharp) @1:6:1 {
          local %0 text: slice<u8> const text user
          local %1 view: slice<i32> user
          local %2 opt: optional<i32> user
          local %3 color: enum Gen.Color user
          local %4 shape: union Gen.U user
          local %5 outcome: result<i32, errorset{Missing}> user
          local %6 buf: array<i32, 2> temp
        bb0:
          %0 = const slice<u8> const text bytes "hi"  @1:6:3
          %6 = aggregate array<i32, 2>(const i32 1, const i32 2)  @1:6:3
          %1 = slice %6, const i32 0, const i32 2  @1:6:3
          %2 = optional.some const i32 7  @1:6:3
          %3 = const enum Gen.Color 1  @1:6:3
          %5 = result.err result<i32, errorset{Missing}> const errorset{Missing} error Missing  @1:6:3
          return const i32 0  @1:6:3
        }

        """;

    private static DebugFormatters Formatters()
    {
        IrParseResult parsed = IrParser.Parse(Program);
        Assert.True(parsed.Module is not null, parsed.Error + " (line " + parsed.Line + ")");
        Module final = CompiledProgram.Final(parsed.Module!, BuildMode.Debug);
        return StageGolden.Generate(final, new BackendOptions(true, true, PackageName: "shapes", DebugSymbols: true), "DebugFormatterTests.Shapes").Formatters!.Value;
    }

    private static void AssertGolden(string name, string text) =>
        GoldenFile.AssertMatches(Path.Combine(GoldenFile.AreaPath("CDelta.Backend.C.Tests", "Formatters"), name), text);

    [Fact]
    public void GdbFormatterIsGeneratedFromTheIr()
    {
        AssertGolden("shapes.gdb.py", Formatters().Gdb);
    }

    [Fact]
    public void LldbFormatterIsGeneratedFromTheIr()
    {
        AssertGolden("shapes.lldb.py", Formatters().Lldb);
    }

    [Fact]
    public void NatvisIsGeneratedFromTheIr()
    {
        AssertGolden("shapes.natvis", Formatters().Natvis);
    }

    [Fact]
    public void NatvisIsWellFormedXmlOfTheNatvisNamespace()
    {
        var document = System.Xml.Linq.XDocument.Parse(Formatters().Natvis);

        Assert.Equal("{http://schemas.microsoft.com/vstudio/debugger/natvis/2010}AutoVisualizer", document.Root!.Name.ToString());
        Assert.All(document.Root.Elements(), element => Assert.Equal("Type", element.Name.LocalName));
        Assert.All(document.Root.Elements(), element => Assert.False(string.IsNullOrEmpty((string?)element.Attribute("Name"))));
    }

    [Fact]
    public void FormattersAreNotGeneratedWithoutDebugSymbols()
    {
        IrParseResult parsed = IrParser.Parse(Program);
        Module final = CompiledProgram.Final(parsed.Module!, BuildMode.Debug);

        Assert.Null(CBackend.Generate(final, new BackendOptions(true, true, PackageName: "shapes")).Formatters);
    }

    [Fact]
    public void EveryNameIsOneTheProgramDeclares()
    {
        IrParseResult parsed = IrParser.Parse(Program);
        Module final = CompiledProgram.Final(parsed.Module!, BuildMode.Debug);
        CBackendOutput output = CBackend.Generate(final, new BackendOptions(true, true, PackageName: "shapes", DebugSymbols: true));

        foreach (string name in new[] { "cd_T_slice_const_uint8_t", "cd_T_slice_int32_t", "cd_T_optional_int32_t", "cd_T_result_int32_t", "cd_T_union_Gen_U" })
        {
            Assert.Contains(name, output.Formatters!.Value.Gdb);
            Assert.Contains(name, output.Program);
        }
    }
}
