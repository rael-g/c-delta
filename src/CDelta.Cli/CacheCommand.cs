using System.Globalization;
using System.Text;
using CDelta.Diagnostics;
using CDelta.Driver;
using CDelta.Toolchain;

namespace CDelta.Cli;

internal static class CacheCommand
{
    private const int Success = 0;
    private const int Failure = 1;
    private const string ProjectPattern = "*.csproj";
    private const string KeptNote = " (kept)";
    private const int UnitStep = 1024;

    private static readonly string[] _units = ["B", "KiB", "MiB", "GiB", "TiB"];

    public static int Run(IProcessRunner runner, bool clean, string directory)
    {
        ProjectPlan? plan = null;
        if (Directory.GetFiles(directory, ProjectPattern) is [var project])
        {
            var loading = new DiagnosticBag();
            plan = ProjectLoader.Load(runner, project, loading);
            if (plan is null)
            {
                DiagnosticStream.Write(loading.Items.Select(DiagnosticFormatter.Format));

                return Failure;
            }
        }

        List<CacheEntry> caches = [.. CacheDirectories.User(BuildPaths.WithCache(Environment.GetEnvironmentVariable, plan?.CacheDirectory))];
        if (plan is not null)
        {
            caches.AddRange(CacheDirectories.Project(plan));
        }

        if (clean)
        {
            CacheDirectories.Clean(caches);
        }

        var text = new StringBuilder();
        foreach (CacheEntry cache in caches)
        {
            text.Append(cache.Scope).Append(' ').Append(cache.Name).Append(": ").Append(Size(cache.Size)).Append(cache.Cleaned ? string.Empty : KeptNote).Append('\n');
        }

        Console.Out.Write(text.ToString());
        return Success;
    }

    private static string Size(long bytes)
    {
        double value = bytes;
        int unit = 0;
        while (value >= UnitStep && unit < _units.Length - 1)
        {
            value /= UnitStep;
            unit++;
        }

        return unit == 0
            ? bytes.ToString(CultureInfo.InvariantCulture) + " B"
            : value.ToString("0.0", CultureInfo.InvariantCulture) + " " + _units[unit];
    }
}
