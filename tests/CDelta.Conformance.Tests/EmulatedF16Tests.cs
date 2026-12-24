using CDelta.Driver;
using CDelta.Toolchain;

namespace CDelta.Conformance.Tests;

public sealed class EmulatedF16Tests
{
    [Theory]
    [InlineData("types/half.csz", "Debug")]
    [InlineData("types/half.csz", "ReleaseFast")]
    public void TheEmulatedHalfAgreesWithDotNet(string relativePath, string mode)
    {
        string directory = Directory.CreateTempSubdirectory("cdelta-f16").FullName;
        try
        {
            string source = Path.Combine(directory, Path.GetFileName(relativePath));
            File.Copy(Path.Combine(CaseDiscovery.Root(), relativePath), source);
            string output = Path.Combine(directory, "program");
            var options = new CompilerOptions([source], CaseDiscovery.Host(), mode, output, "auto", false, null, false, false, EmulatedF16: true);

            BuildResult result = new BuildPipeline(new ProcessRunner(), IsolatedBuild.Environment(directory)).Build(options);

            Assert.True(result.ExitCode == 0, string.Join("\n", result.Messages));
            (int ExitCode, string StandardOutput, string StandardError) run = ProgramRunner.Run(CaseDiscovery.Host(), output);
            Assert.Equal(0, run.ExitCode);
            Assert.Equal(File.ReadAllText(Path.ChangeExtension(Path.Combine(CaseDiscovery.Root(), relativePath), ".stdout")), run.StandardOutput);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }
}
