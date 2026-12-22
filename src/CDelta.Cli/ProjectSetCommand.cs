using System.Diagnostics;
using CDelta.Diagnostics;
using CDelta.Driver;
using CDelta.Toolchain;

namespace CDelta.Cli;

internal static class ProjectSetCommand
{
    private const int Success = 0;
    private const int CompileErrors = 1;
    private const int InvalidInvocation = 2;
    private const string ProjectExtension = ".csproj";

    public static bool Applies(IReadOnlyList<string> files) =>
        files.Count > 0
        && files.All(file => file.EndsWith(ProjectExtension, StringComparison.OrdinalIgnoreCase) || SolutionFile.IsSolution(file))
        && (files.Count > 1 || SolutionFile.IsSolution(files[0]));

    public static IReadOnlyList<string>? Expand(IReadOnlyList<string> files, DiagnosticBag diagnostics)
    {
        var projects = new List<string>();
        foreach (string file in files)
        {
            IReadOnlyList<string>? listed = SolutionFile.IsSolution(file) ? SolutionFile.Projects(file, diagnostics) : [Path.GetFullPath(file)];
            if (listed is null)
            {
                return null;
            }

            projects.AddRange(listed.Where(project => !projects.Contains(project, StringComparer.Ordinal)));
        }

        return projects;
    }

    public static int Run(IProcessRunner runner, CommandLine command)
    {
        long began = Stopwatch.GetTimestamp();
        var diagnostics = new DiagnosticBag();
        if (Expand(command.Files, diagnostics) is not { } projects)
        {
            return Fail(diagnostics, CompileErrors);
        }

        if (projects.Count == 0)
        {
            diagnostics.Add(DiagnosticCode.CD0001, new Location(command.Files[0], 0, 0), new Note(null, "the solution holds no project"));
            return Fail(diagnostics, CompileErrors);
        }

        if (projects.Count > 1 && (command.Output is not null || command.JunitReport is not null))
        {
            Console.Error.WriteLine("-o and --report name one file, and " + projects.Count + " projects would write it");
            return InvalidInvocation;
        }

        bool publishing = command.Command == "publish";
        ProjectSetPlan set = PackageGraph.LoadSet(runner, projects, diagnostics, command.Target == ProjectRun.DefaultTarget ? null : command.Target, publishing ? PublishCommand.Configuration : null, command.Properties, ProjectRun.Preparation(command));
        DiagnosticStream.Write(diagnostics.Items.Select(DiagnosticFormatter.Format));
        int status = set.Failed.Count > 0 ? CompileErrors : Success;

        var compiledHosts = new Dictionary<string, string>(StringComparer.Ordinal);
        var ready = new List<ProjectPlan>();
        foreach (ProjectPlan plan in set.Plans)
        {
            var hostMessages = new List<string>();
            bool hosted = HostBuilds.Build(runner, Environment.GetEnvironmentVariable, plan, hostMessages, compiledHosts) is not null;
            DiagnosticStream.Write(hostMessages);
            if (hosted)
            {
                ready.Add(plan);
            }
            else
            {
                status = CompileErrors;
            }
        }

        return Math.Max(status, Build(runner, command, ready, began));
    }

    private static int Build(IProcessRunner runner, CommandLine command, IReadOnlyList<ProjectPlan> plans, long began)
    {
        bool ordered = command.Command != "test";
        var byPath = plans.ToDictionary(plan => plan.ProjectPath, StringComparer.Ordinal);
        List<ScheduledProject> nodes =
        [
            .. plans.Select(plan => new ScheduledProject(
                plan.ProjectPath,
                ordered ? [.. (plan.Dependencies ?? []).Select(dependency => dependency.ProjectPath)] : [],
                plan.Prefix))
        ];
        object gate = new();
        using var console = new ProjectConsole();
        IReadOnlyDictionary<string, int> codes = ProjectScheduler.Run(
            nodes,
            Environment.ProcessorCount,
            path =>
            {
                ProjectPlan plan = byPath[path];
                if (command.Verbose)
                {
                    lock (gate)
                    {
                        console.Log("start " + plan.ProjectPath);
                    }
                }

                (int code, string output, string error) = console.Capture(() => ProjectRun.Execute(runner, command, ProjectRun.Options(command, plan, began)));
                lock (gate)
                {
                    console.Release(output, error);
                    if (command.Verbose)
                    {
                        console.Log("end " + plan.ProjectPath + " " + code);
                    }
                }

                return code;
            },
            (path, failed) =>
            {
                lock (gate)
                {
                    console.Log(path + ": skipped, it depends on " + failed + ", which failed");
                }
            });
        return codes.Count == 0 ? Success : codes.Values.Max();
    }

    private static int Fail(DiagnosticBag diagnostics, int code)
    {
        DiagnosticStream.Write(diagnostics.Items.Select(DiagnosticFormatter.Format));
        return code;
    }
}
