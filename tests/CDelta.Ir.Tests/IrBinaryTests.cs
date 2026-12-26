using CDelta.Ir;
using CDelta.Tests;

namespace CDelta.Ir.Tests;

public sealed class IrBinaryTests
{
    [Theory]
    [MemberData(nameof(IrRoundTripTests.GoldenFiles), MemberType = typeof(IrRoundTripTests))]
    public void AGoldenFileSurvivesTheBinaryFormat(string relativePath)
    {
        string text = File.ReadAllText(Path.Combine(GoldenFile.RepositoryRoot(), "tests", relativePath));
        byte[] written = IrBinaryWriter.Write(IrParser.Parse(text).Module!);

        Module? read = IrBinaryReader.Read(written);

        Assert.NotNull(read);
        Assert.Equal(text, IrPrinter.Print(read));
        Assert.Equal(written, IrBinaryWriter.Write(read));
    }

    [Fact]
    public void AMessageStartsWithTheMagicAndTheVersion()
    {
        byte[] written = IrBinaryWriter.Write(new Module("Sample"));

        Assert.Equal("CDIR"u8.ToArray(), written[..4]);
        Assert.Equal([1, 0, 0, 0], written[4..8]);
    }

    [Fact]
    public void ABuiltModuleKeepsItsBodyAndItsIds()
    {
        Module module = SampleModules.Arithmetic(ModuleStage.Lowered, ArithMode.Default);

        Module read = IrBinaryReader.Read(IrBinaryWriter.Write(module))!;

        Assert.Equal(IrPrinter.Print(module), IrPrinter.Print(read));
        Assert.Equal(module.Strings, read.Strings);
        Assert.Equal(module.Types, read.Types);
        Assert.Equal(module.Intern("a"), read.Intern("a"));
        Assert.Equal(module.FunctionsByKey, read.FunctionsByKey);
    }

    [Fact]
    public void ABodyAloneKeepsItsTables()
    {
        Body body = SampleModules.Arithmetic(ModuleStage.Lowered, ArithMode.Default).Bodies[0]!;
        byte[] written = IrBinaryWriter.Write(body);

        Body? read = IrBinaryReader.ReadBody(written);

        Assert.NotNull(read);
        Assert.Equal(body.Statements, read.Statements);
        Assert.Equal(written, IrBinaryWriter.Write(read));
    }

    [Fact]
    public void AnAbsentOptionalStaysApartFromNone()
    {
        var module = new Module("Sample");
        var builder = new ModuleBuilder(module);
        OpaqueId absent = builder.DeclareOpaque("Absent", "Absent", SourceSpan.None, Origin.Synthetic);
        OpaqueId none = builder.DeclareOpaque("None", "None", SourceSpan.None, Origin.Synthetic);
        module.Opaques[none.Index] = module.Opaques[none.Index] with { Namespace = StringId.None, Declaring = TypeId.None };

        Module read = IrBinaryReader.Read(IrBinaryWriter.Write(module))!;

        Assert.Null(read.Opaques[absent.Index].Namespace);
        Assert.Equal(StringId.None, read.Opaques[none.Index].Namespace);
        Assert.Equal(TypeId.None, read.Opaques[none.Index].Declaring);
    }

    [Fact]
    public void AnEntryEqualToTheOneBeforeItIsKept()
    {
        var module = new Module("Sample");
        var builder = new ModuleBuilder(module);
        ConstId one = builder.IntConstant(builder.Primitive(TypeKind.I32), 1);
        module.Constants.Add(module.Constants[one.Index]);
        module.Strings.Add("a");
        module.Strings.Add("a");

        Module read = IrBinaryReader.Read(IrBinaryWriter.Write(module))!;

        Assert.Equal(module.Constants, read.Constants);
        Assert.Equal(module.Strings, read.Strings);
    }

    [Fact]
    public void AMessageThatIsNotWholeOrNotOursIsNotRead()
    {
        byte[] written = IrBinaryWriter.Write(SampleModules.Arithmetic(ModuleStage.Lowered, ArithMode.Default));
        byte[] otherMagic = [.. written];
        otherMagic[0]++;
        byte[] otherVersion = [.. written];
        otherVersion[4]++;

        Assert.Null(IrBinaryReader.Read(otherMagic));
        Assert.Null(IrBinaryReader.Read(otherVersion));
        Assert.Null(IrBinaryReader.Read([.. written, 0]));
        for (int length = 0; length < written.Length; length++)
        {
            Assert.Null(IrBinaryReader.Read(written.AsSpan(0, length)));
        }
    }
}
