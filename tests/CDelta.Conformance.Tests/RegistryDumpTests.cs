using CDelta.Diagnostics;

namespace CDelta.Conformance.Tests;

public sealed class RegistryDumpTests
{
    private const string Dump = "registry.txt";

    [Fact]
    public void DumpsTheRegistry()
    {
        if (StageDumps.Root is not { } root)
        {
            return;
        }

        Directory.CreateDirectory(root);
        File.WriteAllText(
            Path.Combine(root, Dump),
            string.Concat(DiagnosticRegistry.Messages.OrderBy(entry => entry.Key).Select(entry => $"{entry.Key} {(int)entry.Key} {entry.Value}\n")));
    }
}
