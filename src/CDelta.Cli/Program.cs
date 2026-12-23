using System.Diagnostics;
using CDelta.Core;
using CDelta.Diagnostics;
using CDelta.Driver;
using CDelta.Toolchain;

namespace CDelta.Cli;

internal static class Program
{
    private const int Success = 0;
    private const int CompileErrors = 1;
    private const int InvalidInvocation = 2;
    private const int ForwardedBytes = 4096;
    private const string HelpOption = "--help";
    private const string InfoOption = "--info";
    private const string ProgramArgumentsSeparator = "--";
    private const string SourceExtension = ".csz";

    private static int Main(string[] args) => Dispatch(args, new ProcessRunner(), new DotnetHost());

    internal static int Dispatch(string[] args, IProcessRunner runner, IDotnetHost dotnet)
    {
        switch (CommandRoutes.Of(args))
        {
            case Route.Wrapped:
                return dotnet.Run(CommandRoutes.DotnetArguments(args));
            case Route.Refused:
                DiagnosticStream.Write([DiagnosticFormatter.Format(CommandRoutes.Refusal(args))]);
                return InvalidInvocation;
            case Route.Own when args is ["help"] || args is [_, .., HelpOption] && !args.Contains(ProgramArgumentsSeparator):
                Console.Out.WriteLine(CommandLine.Usage);
                return Success;
        }

        if (args is [InfoOption])
        {
            int shown = VersionCommand.Run(runner);
            return shown != Success ? shown : dotnet.Run(args);
        }

        if (args is ["new", ..])
        {
            return NewCommand.Run(args, Directory.GetCurrentDirectory());
        }

        if (args is ["deps", ..])
        {
            return GraphCommand.Run(runner, args, Directory.GetCurrentDirectory());
        }

        if (args is ["pack" or "restore" or "clean", ..])
        {
            return ProjectLifecycle.Run(args, runner, dotnet);
        }

        if (args is [var source, ..] && source.EndsWith(SourceExtension, StringComparison.Ordinal))
        {
            args = ["run", .. args];
        }

        if (args is ["format", ..])
        {
            args = ["fmt", .. args[1..]];
        }

        if (args is ["add" or "remove", ..])
        {
            return DependencyCommand.Run(runner, args, Directory.GetCurrentDirectory());
        }

        if (args is ["cache"] or ["cache", "clean"])
        {
            return CacheCommand.Run(runner, args.Length == 2, Directory.GetCurrentDirectory());
        }

        if (args is ["targets"])
        {
            foreach (string triple in TargetTable.Triples)
            {
                Console.WriteLine(triple + " tier " + TargetTable.TierOf(triple));
            }

            return Success;
        }

        if (args is ["cmake"])
        {
            Console.WriteLine(LibraryLocator.CMakePackage(Environment.GetEnvironmentVariable));
            return Success;
        }

        if (args is ["version"])
        {
            return VersionCommand.Run(runner);
        }

        if (args is ["toolchain", ..] && args is not ["toolchain", "install", ..])
        {
            return ToolchainCommand.Run(runner, args[1..]);
        }

        if (args is ["fmt", ..])
        {
            return FormatCommand.Run(args[1..], Directory.GetCurrentDirectory());
        }

        if (args is ["lsp"])
        {
            return new LanguageServer(runner, Console.OpenStandardInput(), Console.OpenStandardOutput()).Run();
        }

        if (args is ["dap"])
        {
            return DapCommand.Run(runner);
        }

        if (args is ["recipe", var named])
        {
            return DependencyCommand.Recipe(runner, named, Directory.GetCurrentDirectory());
        }

        CommandLine? command = CommandLineParser.Parse(args);
        if (command is null)
        {
            Console.Error.WriteLine(CommandLine.Usage);
            return InvalidInvocation;
        }

        DiagnosticStream.Mode = command.Color;
        if (command.Command == "init")
        {
            return InitCommand.Run(Directory.GetCurrentDirectory(), command.Library);
        }

        if (command.Command == "symbolize")
        {
            return SymbolizeCommand.Run(runner, command.Files.Count == 0 ? null : command.Files[0], command.Output!);
        }

        if (command.Command is "build" or "test" or "publish" && ProjectSetCommand.Applies(command.Files))
        {
            return ProjectSetCommand.Run(runner, command);
        }

        bool publishing = command.Command == "publish";
        ProjectPlan? plan = null;
        long loadBegan = Stopwatch.GetTimestamp();
        if (command.Files.Count == 1 && command.Files[0].EndsWith(".csproj", StringComparison.OrdinalIgnoreCase))
        {
            var loading = new DiagnosticBag();
            string? target = command.Target == ProjectRun.DefaultTarget ? null : command.Target;
            plan = command.Command == "host"
                ? PackageGraph.LoadHostTools(runner, command.Files[0], loading, target, command.Properties, ProjectRun.Preparation(command))
                : PackageGraph.Load(runner, command.Files[0], loading, target, publishing ? PublishCommand.Configuration : null, command.Properties, ProjectRun.Preparation(command));
            if (plan is null)
            {
                DiagnosticStream.Write(loading.Items.Select(DiagnosticFormatter.Format));

                return CompileErrors;
            }
        }

        if (command.Command == "fetch")
        {
            return Success;
        }

        if (plan is not null && command.Command is "host" or "build" or "run" or "test" or "publish")
        {
            var hostMessages = new List<string>();
            IReadOnlyList<(string Name, string Path)>? tools = HostBuilds.Build(runner, Environment.GetEnvironmentVariable, plan, hostMessages);
            DiagnosticStream.Write(hostMessages);
            if (tools is null)
            {
                return CompileErrors;
            }
        }

        if (command.Command == "host")
        {
            return Success;
        }

        CompilerOptions options = ProjectRun.Options(command, plan, loadBegan);
        if (publishing)
        {
            return PublishCommand.Run(runner, options, command.Output);
        }

        if (command.Command == "test")
        {
            return TestCommand.Run(runner, options, command.Filter, command.Runner, new TestOutput(command.List, command.Json, command.JunitReport));
        }

        if (command.Command == "run" && plan?.OutputType == BuildPipeline.NoOutputType)
        {
            var refused = new Diagnostic(DiagnosticCode.CD0001, new Location(plan.ProjectPath, 0, 0), [new Note(null, "a package of OutputType None has no program to run")]);
            DiagnosticStream.Write([DiagnosticFormatter.Format(refused)]);
            return CompileErrors;
        }

        var pipeline = new BuildPipeline(runner, Environment.GetEnvironmentVariable);
        BuildResult result = pipeline.Build(options);
        DiagnosticStream.Write(result.Messages);

        if (args[0] == "ir" && result.ExitCode == Success && pipeline.DumpedIr is { } printed)
        {
            Console.Out.Write(printed);
        }

        if (command.Command == "project")
        {
            if (result.ExitCode != 0)
            {
                return result.ExitCode;
            }

            return command.Language is null
                ? ProjectCommand.Run(plan!, result.Surfaces, command.SurfaceAction!)
                : ProjectionDirectory.Run(command.LanguageDirectory!, result.ProjectionFiles, command.SurfaceAction is not null);
        }

        if (result.ExitCode != 0 || command.Command is "build" or "cimport" or "refasm" or "generate")
        {
            return result.ExitCode;
        }

        return RunProgram(result.OutputPath!, command.ProgramArguments, Resolver(runner, result.Symbols, result.OutputPath!));
    }

    internal static StackResolver Resolver(IProcessRunner runner, string? symbols, string binary) =>
        new(runner, PathSearch.Find, symbols is not null && StackSymbols.Read(symbols, binary) is { } build ? [build] : []);

    private static int RunProgram(string path, IReadOnlyList<string> arguments, StackResolver resolver)
    {
        var start = new ProcessStartInfo(path) { UseShellExecute = false, RedirectStandardError = true };
        foreach (string argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        using Process process = Process.Start(start)!;
        using (Stream errors = Console.OpenStandardError())
        {
            var filter = new StackFilter(resolver, errors);
            byte[] buffer = new byte[ForwardedBytes];
            int read;
            while ((read = process.StandardError.BaseStream.Read(buffer)) > 0)
            {
                filter.Write(buffer.AsSpan(0, read));
            }

            filter.Complete();
        }

        process.WaitForExit();
        return process.ExitCode;
    }
}
