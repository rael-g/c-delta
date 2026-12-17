using System.Globalization;
using System.Text;
using CDelta.Driver;

namespace CDelta.Cli;

internal static class CacheCommand
{
    private const int Success = 0;
    private const string ProjectPattern = "*.csproj";
    private const string KeptNote = " (kept)";
    private const int UnitStep = 1024;

    private static readonly string[] _units = ["B", "KiB", "MiB", "GiB", "TiB"];

    public static int Run(bool clean, string directory)
    {
        List<CacheEntry> caches = [.. CacheDirectories.User(Environment.GetEnvironmentVariable)];
        if (Directory.GetFiles(directory, ProjectPattern) is [_])
        {
            caches.AddRange(CacheDirectories.Project(directory));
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
