using CDelta.Driver;
using CDelta.Toolchain;

namespace CDelta.Conformance.Tests;

public sealed class EmulatedInt128Tests
{
    [Theory]
    [InlineData("memory/int128-ops.csz", "Debug")]
    [InlineData("memory/int128-ops.csz", "ReleaseFast")]
    [InlineData("memory/std-checked-wide.csz", "Debug")]
    public void TheEmulatedTypesAgreeWithTheNativeOnes(string relativePath, string mode)
    {
        string directory = Directory.CreateTempSubdirectory("cdelta-int128").FullName;
        try
        {
            string source = Path.Combine(directory, Path.GetFileName(relativePath));
            File.Copy(Path.Combine(CaseDiscovery.Root(), relativePath), source);
            string output = Path.Combine(directory, "program");
            var options = new CompilerOptions([source], CaseDiscovery.Host(), mode, output, "auto", false, null, false, false, EmulatedInt128: true);

            BuildResult result = new BuildPipeline(new ProcessRunner(), IsolatedBuild.Environment(directory)).Build(options);

            Assert.True(result.ExitCode == 0, string.Join("\n", result.Messages));
            Assert.Equal(0, ProgramRunner.Run(CaseDiscovery.Host(), output).ExitCode);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }
}
