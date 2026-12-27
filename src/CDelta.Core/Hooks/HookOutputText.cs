using System.Text;
using CDelta.Ir;

namespace CDelta.Core.Hooks;

public static class HookOutputText
{
    /// <summary>The results of the hooks of one kind as the text the two versions of the stage are compared on; the bytes of a source follow its line.</summary>
    public static byte[] Print(IReadOnlyList<HookResult> results)
    {
        var output = new List<byte>();
        foreach (HookResult result in results)
        {
            Line(output, $"hook {IrPrinter.Quote(result.Key)}");
            Line(output, $"directory {IrPrinter.Quote(result.Method)}");
            foreach (HookSource source in result.Sources)
            {
                Line(output, $"source {IrPrinter.Quote(source.Name)} {source.Contents.Length}");
                output.AddRange(source.Contents);
                output.Add((byte)'\n');
            }

            foreach (HookDiagnostic item in result.Diagnostics)
            {
                string severity = item.IsError ? "error" : "warning";
                Line(output, $"diagnostic {IrPrinter.Quote(item.Id)} {severity} {IrPrinter.Quote(item.Path)} {item.Line} {item.Column} {IrPrinter.Quote(item.Message)}");
            }
        }

        return [.. output];
    }

    private static void Line(List<byte> output, string line)
    {
        output.AddRange(Encoding.UTF8.GetBytes(line));
        output.Add((byte)'\n');
    }
}
