namespace CDelta.Driver;

public static class LicenseFiles
{
    private static readonly string[] _patterns = ["LICENSE*", "COPYING*", "NOTICE*"];

    public static IEnumerable<string> In(string directory) =>
        _patterns.SelectMany(pattern => Directory.EnumerateFiles(directory, pattern));
}
