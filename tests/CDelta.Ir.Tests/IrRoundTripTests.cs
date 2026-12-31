using CDelta.Ir;
using CDelta.Tests;

namespace CDelta.Ir.Tests;

public sealed class IrRoundTripTests
{
    public static IEnumerable<TheoryDataRow<string>> GoldenFiles()
    {
        string tests = Path.Combine(GoldenFile.RepositoryRoot(), "tests");
        return Directory.GetFiles(tests, "*.ir", SearchOption.AllDirectories)
            .Where(path => path.Contains("Golden", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)
            .Select(path => new TheoryDataRow<string>(Path.GetRelativePath(tests, path)));
    }

    [Theory]
    [MemberData(nameof(GoldenFiles))]
    public void PrintOfParseIsTheText(string relativePath)
    {
        string text = File.ReadAllText(Path.Combine(GoldenFile.RepositoryRoot(), "tests", relativePath));

        IrParseResult parsed = IrParser.Parse(text);

        Assert.True(parsed.Module is not null, parsed.Error + " (line " + parsed.Line + ")");
        Assert.Equal(text, IrPrinter.Print(parsed.Module!));
    }

    [Fact]
    public void AnArgumentCheckHasItsOwnName()
    {
        Assert.Equal("argument", IrNames.Check(CheckKind.Argument));
        Assert.Equal(CheckKind.Argument, IrNames.ParseCheck("argument"));
        Assert.Equal(CheckKind.Overlap, IrNames.ParseCheck("overlap"));
    }

    [Fact]
    public void AStructAsksForNoMinimumAlignment()
    {
        IrParseResult parsed = IrParser.Parse("module X stage lowered\n\nstruct P layout c minalign 16 @1:1:1 {\n  x: i32\n}\n");

        Assert.Null(parsed.Module);
    }

    [Fact]
    public void ParseOfPrintIsTheSameModule()
    {
        Module module = SampleModules.Arithmetic(ModuleStage.Lowered, ArithMode.Default);

        Module parsed = IrParser.Parse(IrPrinter.Print(module)).Module!;

        Assert.Equal(IrPrinter.Print(module), IrPrinter.Print(parsed));
        Assert.Equal(module.Functions.Count, parsed.Functions.Count);
        Assert.Equal(module.Bodies[0]!.Statements.Count, parsed.Bodies[0]!.Statements.Count);
    }

    [Fact]
    public void ADeclaringTypeSurvivesTheText()
    {
        Module module = SampleModules.Arithmetic(ModuleStage.Lowered, ArithMode.Default);
        var builder = new ModuleBuilder(module);
        StructId inner = builder.BeginStruct("Outer.Inner", "Outer.Inner", SourceSpan.None, Origin.FromSource(module.Intern("csharp")), StructLayoutKind.C, 0, 0, []);
        StructId outer = builder.BeginStruct("Outer", "Outer", SourceSpan.None, Origin.FromSource(module.Intern("csharp")), StructLayoutKind.C, 0, 0, []);
        builder.SetStructTypeParams(outer, ["T"]);
        builder.SetStructTypeParams(inner, ["T"]);
        module.Structs[inner.Index] = module.Structs[inner.Index] with { Declaring = builder.StructType(outer, [builder.ParamType("T")]) };
        string text = IrPrinter.Print(module);

        IrParseResult parsed = IrParser.Parse(text);

        Assert.True(parsed.Module is not null, parsed.Error + " (line " + parsed.Line + ")");
        Assert.Contains(" in struct Outer<param T>", text);
        Assert.Equal(text, IrPrinter.Print(parsed.Module!));
    }

    [Fact]
    public void AMalformedTextIsAnErrorValue()
    {
        IrParseResult parsed = IrParser.Parse("module X stage lowered\n\nfn broken(\n");

        Assert.Null(parsed.Module);
        Assert.NotNull(parsed.Error);
    }

    [Fact]
    public void ANameThatDiffersFromTheKeySurvivesTheText()
    {
        Module module = SampleModules.Arithmetic(ModuleStage.Lowered, ArithMode.Default);
        var builder = new ModuleBuilder(module);
        StructId id = builder.BeginStruct("Dep::Outer`1<i32>", "Outer", SourceSpan.None, Origin.FromSource(module.Intern("csharp")), StructLayoutKind.C, 0, 0, []);

        Module parsed = IrParser.Parse(IrPrinter.Print(module)).Module!;

        Assert.Equal("Outer", parsed.Text(parsed.Structs[id.Index].Name));
    }

    [Fact]
    public void TheItemsOfAnOptionalConstantKeepTheirTypes()
    {
        const string Text = """
            module Sample stage lowered

            struct Pair layout c origin source(csharp) @0:0:0 {
              left: i32
            }

            global Held: optional<struct Pair> = optional<struct Pair> {{1}, true} @0:0:0

            """;

        IrParseResult parsed = IrParser.Parse(Text);

        Assert.True(parsed.Module is not null, parsed.Error + " (line " + parsed.Line + ")");
        Module module = parsed.Module!;
        ConstNode held = module.Constants[module.Globals[0].Initializer.Index];
        ConstNode payload = module.Constants[module.TypeLists[held.Items.Index][0]];
        Assert.Equal(TypeKind.Struct, module.Types[payload.Type.Index].Kind);
    }
}
