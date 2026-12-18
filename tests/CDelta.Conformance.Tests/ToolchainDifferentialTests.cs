using CDelta.Frontend.CSharp;
using CDelta.Driver;
using CDelta.Toolchain;

namespace CDelta.Conformance.Tests;

public sealed class ToolchainDifferentialTests
{
    private const string EnabledVariable = "CDELTA_TOOLCHAIN_DIFFERENTIAL";
    private static readonly string[] _toolchains = ["zig", "clang", "gcc"];

    public static IEnumerable<TheoryDataRow<string, string, string>> Cases()
    {
        List<TheoryDataRow<string, string, string>> rows = Environment.GetEnvironmentVariable(EnabledVariable) is { Length: > 0 }
            ? CaseDiscovery.Cases()
                .Where(c => c.Target == CaseDiscovery.Host() && !File.Exists(Path.Combine(CaseDiscovery.Root(), c.RelativePath[..^SourceFiles.Extension.Length] + ".diagnostics")))
                .Select(c => new TheoryDataRow<string, string, string>(c.RelativePath, c.Mode, c.Target))
                .ToList()
            : [];
        return rows.Count > 0 ? rows : [new TheoryDataRow<string, string, string>(string.Empty, string.Empty, string.Empty)];
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void ToolchainsAgree(string relativePath, string mode, string target)
    {
        if (relativePath.Length == 0)
        {
            return;
        }

        string source = Path.Combine(CaseDiscovery.Root(), relativePath);
        bool panics = File.Exists(source[..^SourceFiles.Extension.Length] + ".panic");
        var outcomes = new List<(string Toolchain, int ExitCode, string StandardOutput, string StandardError)>();
        foreach (string toolchain in _toolchains)
        {
            string directory = Directory.CreateTempSubdirectory("cdelta-toolchains").FullName;
            try
            {
                string output = Path.Combine(directory, "program");
                var options = new CompilerOptions([source], target, mode, output, toolchain, false, null, false, false);
                BuildResult result = new BuildPipeline(new ProcessRunner(), IsolatedBuild.Environment(directory)).Build(options);
                Assert.True(result.ExitCode == 0, toolchain + "\n" + string.Join("\n", result.Messages));
                (int exitCode, string standardOutput, string standardError) = ProgramRunner.Run(target, output);
                outcomes.Add((toolchain, exitCode, standardOutput, panics ? standardError.Split('\n')[0] : standardError));
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        foreach ((string toolchain, int exitCode, string standardOutput, string standardError) in outcomes.Skip(1))
        {
            Assert.Equal((outcomes[0].ExitCode, outcomes[0].StandardOutput, outcomes[0].StandardError), (exitCode, standardOutput, standardError));
        }
    }
}
