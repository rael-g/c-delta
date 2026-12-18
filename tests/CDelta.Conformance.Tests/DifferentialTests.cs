using CDelta.Frontend.CSharp;
using CDelta.Driver;
using CDelta.Toolchain;

namespace CDelta.Conformance.Tests;

public sealed class DifferentialTests
{
    private const string Marker = ".differential";

    public static IEnumerable<TheoryDataRow<string, string, string>> Cases()
    {
        var rows = CaseDiscovery.Cases()
            .Where(c => File.Exists(Path.Combine(CaseDiscovery.Root(), c.RelativePath[..^SourceFiles.Extension.Length] + Marker)))
            .Select(c => new TheoryDataRow<string, string, string>(c.RelativePath, c.Mode, c.Target))
            .ToList();
        return rows.Count > 0 ? rows : [new TheoryDataRow<string, string, string>(string.Empty, string.Empty, string.Empty)];
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void ComptimeAgreesWithRunTime(string relativePath, string mode, string target)
    {
        if (relativePath.Length == 0)
        {
            return;
        }

        string directory = Directory.CreateTempSubdirectory("cdelta-differential").FullName;
        try
        {
            string source = Path.Combine(directory, Path.GetFileName(relativePath));
            File.WriteAllText(source, DifferentialProgram.Rewrite(File.ReadAllText(Path.Combine(CaseDiscovery.Root(), relativePath))));
            string output = Path.Combine(directory, "program");
            var options = new CompilerOptions([source], target, mode, output, "auto", false, null, false, false);

            BuildResult result = new BuildPipeline(new ProcessRunner(), IsolatedBuild.Environment(directory)).Build(options);

            Assert.True(result.ExitCode == 0, string.Join("\n", result.Messages));
            if (ProgramRunner.CanRun(target))
            {
                Assert.Equal(0, ProgramRunner.Run(target, output).ExitCode);
            }
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }
}
