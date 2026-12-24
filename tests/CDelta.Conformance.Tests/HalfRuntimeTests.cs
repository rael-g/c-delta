using System.Text;
using CDelta.Driver;
using CDelta.Toolchain;

namespace CDelta.Conformance.Tests;

public sealed class HalfRuntimeTests
{
    private const string MinGwTarget = "x86_64-windows-gnu";

    private static readonly string[] _halfRuntimeRoutines =
        ["__extendhfsf2", "__truncsfhf2", "__truncdfhf2", "__gnu_h2f_ieee", "__gnu_f2h_ieee"];

    [Fact]
    public void HalfForMinGwConvertsWithoutTheRuntimeOfTheCompiler()
    {
        string directory = Directory.CreateTempSubdirectory("cdelta-f16-runtime").FullName;
        try
        {
            string source = Path.Combine(directory, "half.csz");
            File.Copy(Path.Combine(CaseDiscovery.Root(), "types", "half.csz"), source);
            var options = new CompilerOptions([source], MinGwTarget, "Debug", Path.Combine(directory, "program"), "zig", true, null, false, false);
            var runner = new ProcessRunner();

            BuildResult result = new BuildPipeline(runner, IsolatedBuild.Environment(directory)).Build(options);

            Assert.True(result.ExitCode == 0, string.Join("\n", result.Messages));
            string[] sources = [.. result.GeneratedC.Where(file => file.EndsWith(".c", StringComparison.Ordinal))];
            Assert.NotEmpty(sources);
            var referenced = new List<string>();
            foreach (string generated in sources)
            {
                string output = Path.Combine(directory, Path.GetFileNameWithoutExtension(generated) + ".o");
                ToolResult compiled = runner.Run("zig", ["cc", "-target", MinGwTarget, "-std=c11", "-O0", "-c", generated, "-o", output]);
                Assert.True(compiled.ExitCode == 0, compiled.CommandLine + "\n" + compiled.StandardError);
                string bytes = Encoding.Latin1.GetString(File.ReadAllBytes(output));
                referenced.AddRange(_halfRuntimeRoutines.Where(routine => bytes.Contains(routine, StringComparison.Ordinal)));
            }

            Assert.Empty(referenced);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }
}
