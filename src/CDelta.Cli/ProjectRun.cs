using System.Diagnostics;
using CDelta.Driver;
using CDelta.Toolchain;

namespace CDelta.Cli;

internal static class ProjectRun
{
    public const string DefaultTarget = "native";

    private const string DefaultMode = "Debug";
    private const string DefaultToolchain = "auto";

    public static ProjectPreparation? Preparation(CommandLine command) =>
        command.Command is "build" or "run" or "test" or "publish" or "host"
            ? new ProjectPreparation(command.Mode == DefaultMode ? null : command.Mode)
            : null;

    public static CompilerOptions Options(CommandLine command, ProjectPlan? plan, long loadBegan) =>
        new(
            plan?.Sources ?? command.Files,
            command.Target == DefaultTarget && plan?.Target is { } projectTarget ? projectTarget : command.Target,
            command.Mode == DefaultMode && plan?.OptimizeMode is { } projectMode ? projectMode : command.Mode,
            command.Output,
            command.Toolchain == DefaultToolchain && plan?.Toolchain is { } projectToolchain ? projectToolchain : command.Toolchain,
            command.EmitC || plan?.EmitC == true,
            command.DumpIr,
            command.Verbose,
            command.Time,
            plan,
            command.Command is "cimport" or "project",
            command.BuildOptions,
            command.Command == "test",
            command.Command == "refasm",
            GenerateOnly: command.Command == "generate",
            LoadTime: Stopwatch.GetElapsedTime(loadBegan),
            OutputInCache: command.Command == "run",
            ProjectionLanguage: command.Language,
            DependencyFilePath: command.DependencyFile);

    public static int Execute(IProcessRunner runner, CommandLine command, CompilerOptions options)
    {
        if (command.Command == "publish")
        {
            return PublishCommand.Run(runner, options, command.Output);
        }

        if (command.Command == "test")
        {
            return TestCommand.Run(runner, options, command.Filter, command.Runner, new TestOutput(command.List, command.Json, command.JunitReport));
        }

        BuildResult result = new BuildPipeline(runner, Environment.GetEnvironmentVariable).Build(options);
        DiagnosticStream.Write(result.Messages);
        return result.ExitCode;
    }
}
