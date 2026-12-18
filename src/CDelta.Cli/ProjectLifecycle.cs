using CDelta.Diagnostics;
using CDelta.Driver;
using CDelta.Toolchain;

namespace CDelta.Cli;

internal static class ProjectLifecycle
{
    private const int Success = 0;
    private const string ProjectExtension = ".csproj";
    private const string ProjectPattern = "*" + ProjectExtension;

    public static int Run(string[] args, IProcessRunner runner, IDotnetHost dotnet)
    {
        string? project = args.FirstOrDefault(argument => argument.EndsWith(ProjectExtension, StringComparison.OrdinalIgnoreCase))
            ?? (Directory.GetFiles(Directory.GetCurrentDirectory(), ProjectPattern) is [var only] ? only : null);
        string[] target = project is null ? [] : [project];
        switch (args[0])
        {
            case "pack":
                int reference = Program.Dispatch(["refasm", .. target], runner, dotnet);
                return reference != Success ? reference : dotnet.Run(args);
            case "restore":
                int restored = dotnet.Run(args);
                return restored != Success ? restored : Program.Dispatch(["fetch", .. target], runner, dotnet);
            default:
                RemoveProjectCaches(runner, project);
                return dotnet.Run(args);
        }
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
