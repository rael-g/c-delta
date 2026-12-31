using CDelta.Diagnostics;
using CDelta.Driver;
using CDelta.Toolchain;

namespace CDelta.Cli;

internal static class ProjectLifecycle
{
    private const int Success = 0;
    private const int CompileErrors = 1;
    private const string CleanName = "clean";
    private const string ProjectExtension = ".csproj";
    private const string ProjectPattern = "*" + ProjectExtension;

    private static readonly string[] _isolation = ["-nodeReuse:false", "-p:UseSharedCompilation=false"];

    public static int Run(string[] args, IProcessRunner runner, IDotnetHost dotnet)
    {
        string? project = args.FirstOrDefault(argument => argument.EndsWith(ProjectExtension, StringComparison.OrdinalIgnoreCase))
            ?? (Directory.GetFiles(Directory.GetCurrentDirectory(), ProjectPattern) is [var only] ? only : null);
        string[] target = project is null ? [] : [project];
        if (args[0] == CleanName)
        {
            return Clean(args, runner, dotnet);
        }

        switch (args[0])
        {
            case "pack":
                int reference = Program.Dispatch(["refasm", .. target], runner, dotnet);
                return reference != Success ? reference : dotnet.Run([.. args, .. _isolation]);
            case "restore":
                int restored = dotnet.Run([.. args, .. _isolation]);
                return restored != Success || project is null ? restored : DownloadSources(runner, project);
            default:
                RemoveProjectCaches(runner, project);
                return dotnet.Run([.. args, .. _isolation]);
        }
    }

    private static int DownloadSources(IProcessRunner runner, string project)
    {
        var diagnostics = new DiagnosticBag();
        if (PackageGraph.Load(runner, project, diagnostics) is not null)
        {
            return Success;
        }

        DiagnosticStream.Write(diagnostics.Items.Select(DiagnosticFormatter.Format));
        return CompileErrors;
    }

    private static int Clean(string[] args, IProcessRunner runner, IDotnetHost dotnet)
    {
        string[] named = [.. args.Skip(1).Where(argument => argument.EndsWith(ProjectExtension, StringComparison.OrdinalIgnoreCase) || SolutionFile.IsSolution(argument))];
        var diagnostics = new DiagnosticBag();
        IReadOnlyList<string> projects = named.Length == 0
            ? (Directory.GetFiles(Directory.GetCurrentDirectory(), ProjectPattern) is [var only] ? [only] : [])
            : ProjectSetCommand.Expand(named, diagnostics) ?? [];
        DiagnosticStream.Write(diagnostics.Items.Select(DiagnosticFormatter.Format));
        foreach (string project in projects)
        {
            RemoveProjectCaches(runner, project);
        }

        if (named.Count(argument => argument.EndsWith(ProjectExtension, StringComparison.OrdinalIgnoreCase)) < 2)
        {
            return dotnet.Run([.. args, .. _isolation]);
        }

        string[] options = [.. args.Skip(1).Where(argument => !named.Contains(argument))];
        int status = Success;
        foreach (string project in named)
        {
            status = Math.Max(status, dotnet.Run([CleanName, project, .. options, .. _isolation]));
        }

        return status;
    }

    private static void RemoveProjectCaches(IProcessRunner runner, string? project)
    {
        if (project is null)
        {
            return;
        }

        var loading = new DiagnosticBag();
        if (ProjectLoader.Load(runner, project, loading) is { } plan)
        {
            CacheDirectories.Clean(CacheDirectories.Project(plan));
        }
    }
}
