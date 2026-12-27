using CDelta.Diagnostics;
using CDelta.Driver;
using CDelta.Tests;
using CDelta.Toolchain;

namespace CDelta.Conformance.Tests;

public sealed class ProjectStageDumpTests
{
    private const string ProjectDumps = "projects";
    private const string RelativeSdk = "../../../sdk";
    private const string SampleRelativeSdk = "../../sdk";
    private const string RelativePackages = "../../../packages";
    private const string GenerateRecord = "hooks-generate";
    private const string CheckRecord = "hooks-check";
    private const string FinalizeOptions = "finalize.options";
    private const string TestOption = "--test";

    [Theory]
    [InlineData("samples/generated-fields", "generated-fields.csproj", false, new[] { GenerateRecord, CheckRecord })]
    [InlineData("tests/e2e/hook-input-location", "app.csproj", false, new[] { CheckRecord })]
    [InlineData("tests/e2e/composition", "app.csproj", true, new[] { GenerateRecord })]
    [InlineData("tests/e2e/substitutes", "app.csproj", true, new[] { GenerateRecord })]
    public void RecordsAndReplaysTheHooksOfAProject(string source, string project, bool test, string[] records)
    {
        string repository = GoldenFile.RepositoryRoot();
        string directory = Directory.CreateTempSubdirectory("cdelta-hooked").FullName;
        try
        {
            string copy = Path.Combine(directory, "project");
            CopyProject(Path.Combine(repository, source), copy);
            Relocate(Path.Combine(copy, project), repository);
            var runner = new ProcessRunner();
            var loading = new DiagnosticBag();
            ProjectPlan? plan = PackageGraph.Load(runner, Path.Combine(copy, project), loading);
            Assert.True(plan is not null, string.Join('\n', loading.Items.Select(DiagnosticFormatter.Format)));
            string target = CaseDiscovery.Host();
            var options = new CompilerOptions(plan.Sources, target, "Debug", StageDumps.Output(directory, target), CaseDiscovery.Toolchain(), false, null, false, false, plan, IsTest: test, DumpEveryStage: true);
            var pipeline = new BuildPipeline(runner, IsolatedBuild.Environment(directory));

            BuildResult result = pipeline.Build(options);

            Assert.True(result.ExitCode == 0, string.Join('\n', result.Messages));
            string name = Path.GetFileName(source);
            string destination = Path.Combine(StageDumps.Root ?? Path.Combine(directory, "dumps"), ProjectDumps, name, $"Debug-{target}");
            StageDumps.CopyDumps(BuildPaths.ProjectIntermediate(plan), destination, pipeline.InstantiationDiagnostics);
            if (test)
            {
                File.WriteAllLines(Path.Combine(destination, FinalizeOptions), [TestOption]);
            }

            foreach (string record in records)
            {
                Assert.Contains("hook \"", File.ReadAllText(Path.Combine(destination, record + BuildPipeline.HookOutputExtension)), StringComparison.Ordinal);
            }
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    private static void CopyProject(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (string file in Directory.GetFiles(source))
        {
            File.Copy(file, Path.Combine(destination, Path.GetFileName(file)));
        }

        foreach (string child in Directory.GetDirectories(source).Where(child => Path.GetFileName(child) is not ("obj" or "bin")))
        {
            CopyProject(child, Path.Combine(destination, Path.GetFileName(child)));
        }
    }

    private static void Relocate(string project, string repository)
    {
        string root = repository.Replace('\\', '/');
        string text = File.ReadAllText(project)
            .Replace(RelativeSdk, root + "/sdk", StringComparison.Ordinal)
            .Replace(RelativePackages, root + "/packages", StringComparison.Ordinal)
            .Replace(SampleRelativeSdk, root + "/sdk", StringComparison.Ordinal);
        File.WriteAllText(project, text);
    }
}
