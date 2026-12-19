using System.Text.Json;
using System.Xml.Linq;

namespace CDelta.Driver;

internal static class PackageAssets
{
    private const string Folders = "packageFolders";
    private const string Libraries = "libraries";
    private const string Targets = "targets";
    private const string DependenciesKey = "dependencies";
    private const string LibraryPath = "path";
    private const char VersionSeparator = '/';
    private const string Files = "files";
    private const string ManifestPattern = "*.nuspec";
    private const string PackageTypeElement = "packageType";
    private const string TypeName = "name";
    private const string CDeltaType = "CDelta";
    private const string BuildDirectory = "build/";

    private static readonly string[] _msbuildExtensions = [".props", ".targets"];
    private static readonly string[] _metadataExtensions = [".nuspec", ".sha512", ".metadata", ".p7s", ".nupkg"];

    public static IReadOnlyDictionary<string, int> Distances(string assetsFile, IEnumerable<string> direct)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(assetsFile));
        var dependencies = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        if (document.RootElement.TryGetProperty(Targets, out JsonElement targets) && targets.EnumerateObject().FirstOrDefault() is { Value.ValueKind: JsonValueKind.Object } framework)
        {
            foreach (JsonProperty entry in framework.Value.EnumerateObject())
            {
                dependencies[entry.Name.Split(VersionSeparator)[0]] = entry.Value.TryGetProperty(DependenciesKey, out JsonElement listed)
                    ? [.. listed.EnumerateObject().Select(dependency => dependency.Name)]
                    : [];
            }
        }

        var distances = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        List<string> level = [.. direct.Where(name => distances.TryAdd(name, 1))];
        for (int distance = 2; level.Count > 0; distance++)
        {
            level = [.. level.SelectMany(name => dependencies.GetValueOrDefault(name) ?? []).Where(name => distances.TryAdd(name, distance))];
        }

        return distances;
    }

    public static IReadOnlyDictionary<string, PackageAsset> Read(string assetsFile)
    {
        var packages = new Dictionary<string, PackageAsset>(StringComparer.OrdinalIgnoreCase);
        using var document = JsonDocument.Parse(File.ReadAllText(assetsFile));
        List<string> folders = [.. document.RootElement.GetProperty(Folders).EnumerateObject().Select(folder => folder.Name)];
        foreach (JsonProperty library in document.RootElement.GetProperty(Libraries).EnumerateObject())
        {
            if (library.Value.TryGetProperty(LibraryPath, out JsonElement relative)
                && folders.Select(folder => Path.GetFullPath(Path.Combine(folder, relative.GetString()!))).FirstOrDefault(Directory.Exists) is { } found)
            {
                string[] identity = library.Name.Split(VersionSeparator);
                packages[identity[0]] = new PackageAsset(found + Path.DirectorySeparatorChar, IsCDelta(found), HoldsOnlyBuildFiles(library.Value), identity.ElementAtOrDefault(1) ?? string.Empty);
            }
        }

        return packages;
    }

    private static bool IsCDelta(string directory) => Directory.EnumerateFiles(directory, ManifestPattern)
        .Any(manifest => XDocument.Load(manifest).Descendants()
            .Any(element => element.Name.LocalName == PackageTypeElement && (string?)element.Attribute(TypeName) == CDeltaType));

    private static bool HoldsOnlyBuildFiles(JsonElement library)
    {
        List<string> content = [.. library.GetProperty(Files).EnumerateArray()
            .Select(file => file.GetString()!)
            .Where(file => !_metadataExtensions.Contains(Path.GetExtension(file)))];
        return content.Count > 0 && content.All(file => file.StartsWith(BuildDirectory, StringComparison.Ordinal) && _msbuildExtensions.Contains(Path.GetExtension(file)));
    }
}
