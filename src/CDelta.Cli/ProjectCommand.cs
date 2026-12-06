using CDelta.Driver;

namespace CDelta.Cli;

internal static class ProjectCommand
{
    public const string SurfaceFlag = "--surface";
    public const string SurfaceExtension = ".surface";

    private const int Success = 0;
    private const int CompileErrors = 1;

    public static int Run(ProjectPlan plan, IReadOnlyDictionary<string, string> surfaces, string action)
    {
        string directory = Path.GetDirectoryName(Path.GetFullPath(plan.Annotations?.FirstOrDefault() ?? plan.Projections?.FirstOrDefault() ?? plan.ProjectPath))!;
        int status = Success;
        foreach ((string name, string surface) in surfaces.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            string path = Path.Combine(directory, name + SurfaceExtension);
            if (action == SurfaceFlag)
            {
                File.WriteAllText(path, surface);
                continue;
            }

            string committed = File.Exists(path) ? File.ReadAllText(path) : string.Empty;
            if (committed != surface)
            {
                status = CompileErrors;
                Console.Error.Write(Difference(path, committed, surface));
            }
        }

        return status;
    }

    private static string Difference(string path, string committed, string built)
    {
        string[] before = Lines(committed);
        string[] after = Lines(built);
        var text = new System.Text.StringBuilder();
        text.Append("the surface of ").Append(path).Append(" differs from the one the build projects\n");
        foreach (string line in before.Except(after, StringComparer.Ordinal))
        {
            text.Append("- ").Append(line).Append('\n');
        }

        foreach (string line in after.Except(before, StringComparer.Ordinal))
        {
            text.Append("+ ").Append(line).Append('\n');
        }

        return text.ToString();
    }

    private static string[] Lines(string text) => text.Split('\n', StringSplitOptions.RemoveEmptyEntries);
}
