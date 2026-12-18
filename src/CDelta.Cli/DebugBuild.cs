using CDelta.Diagnostics;
using CDelta.Driver;
using CDelta.Toolchain;

namespace CDelta.Cli;

/// <summary>A program built in Debug for a debugger: where it is, where it runs, and the formatters written beside it.</summary>
internal sealed record DebugBuild(bool Succeeded, IReadOnlyList<string> Messages, string Executable = "", string Directory = "", string? GdbFormatter = null, string? LldbFormatter = null);

internal interface IDebugBuilder
{
    DebugBuild Build(string program, string? test, string outputDirectory);
}

internal sealed class CdcDebugBuilder(IProcessRunner runner) : IDebugBuilder
{
    private const string NativeTarget = "native";
    private const string DebugMode = "Debug";
    private const string AutoToolchain = "auto";
    private const string ProjectExtension = ".csproj";
    private const string WindowsMarker = "-windows-";
    private const string ExecutableName = "debuggee";

    public DebugBuild Build(string program, string? test, string outputDirectory)
    {
        string path = Path.GetFullPath(program);
        if (System.IO.Directory.Exists(path))
        {
            string[] projects = System.IO.Directory.GetFiles(path, "*" + ProjectExtension);
            if (projects.Length != 1)
            {
                return Failed($"{program} holds {projects.Length} project files; give the project or the source file");
            }

            path = projects[0];
        }

        if (!File.Exists(path))
        {
            return Failed($"{program} does not exist");
        }

        ProjectPlan? plan = null;
        if (path.EndsWith(ProjectExtension, StringComparison.OrdinalIgnoreCase))
        {
            var loading = new DiagnosticBag();
            plan = PackageGraph.Load(runner, path, loading);
            if (plan is null)
            {
                return new DebugBuild(false, [.. loading.Items.Select(DiagnosticFormatter.Format)]);
            }
        }

        string target = plan?.Target is { } planned ? planned : NativeTarget;
        string resolved = target == NativeTarget ? HostTarget.Resolve() ?? NativeTarget : target;
        string executable = Path.Combine(outputDirectory, ExecutableName + (resolved.Contains(WindowsMarker, StringComparison.Ordinal) ? ".exe" : string.Empty));
        var options = new CompilerOptions(
            plan?.Sources ?? [path],
            target,
            DebugMode,
            executable,
            plan?.Toolchain ?? AutoToolchain,
            false,
            null,
            false,
            false,
            plan,
            IsTest: test is not null);
        BuildResult result = new BuildPipeline(runner, Environment.GetEnvironmentVariable).Build(options);
        if (result.ExitCode != 0)
        {
            return new DebugBuild(false, result.Messages);
        }

        if (test is not null && !result.Tests.Contains(test, StringComparer.Ordinal))
        {
            return new DebugBuild(false, [.. result.Messages, $"{path} has no test named {test}"]);
        }

        return new DebugBuild(
            true,
            result.Messages,
            executable,
            plan?.Directory ?? Path.GetDirectoryName(path)!,
            FormatterIn(outputDirectory, BuildPipeline.GdbFormatterExtension),
            FormatterIn(outputDirectory, BuildPipeline.LldbFormatterExtension));
    }

    private static DebugBuild Failed(string message) => new(false, [message]);

    private static string? FormatterIn(string directory, string extension) =>
        System.IO.Directory.GetFiles(directory, "*" + extension).FirstOrDefault();
}
