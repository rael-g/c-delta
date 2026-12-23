using CDelta.Driver;

namespace CDelta.Cli;

internal static class ProjectCommand
{
    public const string SurfaceFlag = "--surface";
    public const string CheckFlag = "--check";
    public const string SurfaceExtension = ".surface";

    private const int Success = 0;
    private const int CompileErrors = 1;

    public static int Run(ProjectPlan plan, IReadOnlyDictionary<string, string> surfaces, string action)
    {
        int status = Success;
        foreach ((string name, string surface) in surfaces.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            string path = Path.Combine(DirectoryOf(plan, name), name + SurfaceExtension);
            if (action == SurfaceFlag)
            {
                File.WriteAllText(path, surface);
                continue;
            }

            string committed = File.Exists(path) ? File.ReadAllText(path) : string.Empty;
            if (committed != surface)
            {
                status = CompileErrors;
                Console.Error.Write("the surface of " + path + " differs from the one the build projects\n" + SurfaceDiff.Between(committed, surface));
            }
        }

        return status;
    }

    private static string DirectoryOf(ProjectPlan plan, string name)
    {
        string? projection = plan.Projections?.FirstOrDefault(path => Path.GetFileNameWithoutExtension(path) == name);
        return Path.GetDirectoryName(Path.GetFullPath(projection ?? plan.ProjectPath))!;
    }
}
