using CDelta.Core;
using CDelta.Ir;

namespace CDelta.Conformance.Tests;

internal static class BinaryDumps
{
    private const string Extension = ".cdir";

    public static void Write(string textPath, string beside)
    {
        string text = File.ReadAllText(textPath);
        IrParseResult parsed = IrParser.Parse(text, triple => TargetTable.TryGet(triple, out Target target) ? target : null);
        Assert.True(parsed.Module is not null, $"{textPath}({parsed.Line}): {parsed.Error}");
        byte[] written = IrBinaryWriter.Write(parsed.Module!);
        Module? read = IrBinaryReader.Read(written);
        Assert.True(read is not null, $"{textPath}: the binary form is not read back");
        Assert.Equal(text, IrPrinter.Print(read));
        File.WriteAllBytes(Path.ChangeExtension(beside, Extension), written);
    }
}
