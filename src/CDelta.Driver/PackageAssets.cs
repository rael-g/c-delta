using System.Text.Json;

namespace CDelta.Driver;

internal static class PackageAssets
{
    private const string Folders = "packageFolders";
    private const string Libraries = "libraries";
    private const string LibraryPath = "path";
    private const char VersionSeparator = '/';

    public static IReadOnlyDictionary<string, string> Directories(string assetsFile)
    {
        var directories = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        using var document = JsonDocument.Parse(File.ReadAllText(assetsFile));
        List<string> folders = [.. document.RootElement.GetProperty(Folders).EnumerateObject().Select(folder => folder.Name)];
        foreach (JsonProperty library in document.RootElement.GetProperty(Libraries).EnumerateObject())
        {
            if (library.Value.TryGetProperty(LibraryPath, out JsonElement relative)
                && folders.Select(folder => Path.GetFullPath(Path.Combine(folder, relative.GetString()!))).FirstOrDefault(Directory.Exists) is { } found)
            {
                directories[library.Name.Split(VersionSeparator)[0]] = found + Path.DirectorySeparatorChar;
            }
        }

        return directories;
    }
}
