using System.Xml.Linq;
using CDelta.Diagnostics;
using CDelta.Toolchain;

namespace CDelta.Driver;

public sealed class DependencyEditor(IProcessRunner runner, Func<string, string?> environment, Func<string, string?> find)
{
    private const string ProjectPattern = "*.csproj";
    private const string UrlMark = "://";
    private const char VersionSeparator = '@';
    private const string ItemGroup = "ItemGroup";
    private const string Include = "Include";
    private const string PackageReference = "PackageReference";
    private const string ProjectReference = "ProjectReference";
    private const string SourceReferenceItem = "SourceReference";
    private const string NativeLibraryItem = "NativeLibrary";
    private const string PkgConfigProperty = "NativePkgConfig";
    private const string IncludeDirectory = "CIncludeDir";
    private const string CSource = "CSource";
    private const string CppSource = "CppSource";
    private const string AsmSource = "AsmSource";
    private const string PkgConfigProgram = "pkg-config";
    private const string Indent = "  ";
    private const string RecipesDirectory = "recipes";
    private const string RecipeExtension = ".props";
    private const string RecipeMetadata = "Recipe";

    private static readonly Dictionary<string, string> _sourceItems = new(StringComparer.OrdinalIgnoreCase)
    {
        [".c"] = CSource,
        [".cpp"] = CppSource,
        [".cc"] = CppSource,
        [".cxx"] = CppSource,
        [".s"] = AsmSource,
    };

    private static readonly string[] _headerExtensions = [".h", ".hpp", ".hh", ".hxx"];

    private static readonly string[] _removable =
        [PackageReference, ProjectReference, SourceReferenceItem, NativeLibraryItem, IncludeDirectory, CSource, CppSource, AsmSource];

    public DiagnosticBag Diagnostics { get; } = new();

    public bool Recipe(string directory, string name)
    {
        if (Project(directory, null) is not { } project || ProjectLoader.Load(runner, project, Diagnostics) is not { } plan)
        {
            return false;
        }

        if ((plan.SourceReferences ?? []).FirstOrDefault(item => item.Name == name) is not { } reference)
        {
            return Fail(project, "the project has no SourceReference named " + name);
        }

        string? root = reference.Url is null ? reference.Path : SourceCache.Fetch(runner, reference, project, BuildPaths.WithCache(environment, plan.CacheDirectory), Diagnostics);
        if (root is null || !Directory.Exists(root))
        {
            return reference.Url is null && Fail(project, "the SourceReference " + name + " names no directory");
        }

        string relative = RecipesDirectory + "/" + name + RecipeExtension;
        string recipe = Path.Combine(Path.GetDirectoryName(project)!, RecipesDirectory, name + RecipeExtension);
        if (File.Exists(recipe))
        {
            return Fail(recipe, "the recipe already exists");
        }

        var document = XDocument.Load(project, LoadOptions.PreserveWhitespace);
        List<XElement> items = [.. document.Root!.Elements(ItemGroup).Elements(SourceReferenceItem).Where(element => element.Attribute(Include)?.Value == name)];
        if (items.Count == 0)
        {
            return Fail(project, "the project file does not write the SourceReference " + name);
        }

        foreach (XElement item in items)
        {
            item.SetAttributeValue(RecipeMetadata, relative);
        }

        Directory.CreateDirectory(Path.GetDirectoryName(recipe)!);
        File.WriteAllText(recipe, RecipeDraft.Of(root) + "\n");
        Save(document, project);
        return true;
    }

    public bool Add(string directory, string dependency, bool system, string? linkage, string? name, string? projectPath = null)
    {
        if (Project(directory, projectPath) is not { } project)
        {
            return false;
        }

        if (system)
        {
            return AddSystem(project, dependency, linkage);
        }

        if (dependency.Contains(UrlMark, StringComparison.Ordinal))
        {
            return AddUrl(project, dependency, linkage, name);
        }

        string full = Path.GetFullPath(dependency, directory);
        string relative = Relative(Path.GetDirectoryName(project)!, full);
        if (Directory.Exists(full))
        {
            return AddDirectory(project, full, relative, linkage, name);
        }

        if (_sourceItems.TryGetValue(Path.GetExtension(dependency), out string? item) && (File.Exists(full) || dependency.Contains('*')))
        {
            return Write(project, item, relative, []);
        }

        if (PackageOf(dependency) is { } package)
        {
            return AddPackage(project, package.Name, package.Version, linkage);
        }

        return Fail(project, dependency + " is not a package, a URL, a source file or a directory");
    }

    public bool Remove(string directory, string dependency, string? projectPath = null)
    {
        if (Project(directory, projectPath) is not { } project)
        {
            return false;
        }

        var document = XDocument.Load(project, LoadOptions.PreserveWhitespace);
        string relative = Relative(Path.GetDirectoryName(project)!, Path.GetFullPath(dependency, directory));
        List<XElement> matching =
        [
            .. document.Root!.Elements(ItemGroup).Elements()
                .Where(element => _removable.Contains(element.Name.LocalName)
                    && new[] { element.Attribute(Include)?.Value, element.Attribute("Path")?.Value }
                        .Any(value => value is not null && (value == dependency || Normalized(value) == relative))),
        ];
        if (matching.Count == 0)
        {
            return Fail(project, "no item of the project names " + dependency);
        }

        foreach (XElement element in matching)
        {
            XElement group = element.Parent!;
            Detach(element);
            if (!group.HasElements)
            {
                Detach(group);
            }
        }

        Save(document, project);
        return true;
    }

    private static string Normalized(string path) => path.Replace('\\', '/').TrimEnd('/');

    private static string Relative(string directory, string full) => Normalized(Path.GetRelativePath(directory, full));

    private static void Detach(XElement element)
    {
        if (element.PreviousNode is XText text && string.IsNullOrWhiteSpace(text.Value))
        {
            text.Remove();
        }

        element.Remove();
    }

    private static void Save(XDocument document, string project) => File.WriteAllText(
        project,
        (document.Declaration is { } declaration ? declaration + "\n" : string.Empty) + document.ToString(SaveOptions.DisableFormatting).TrimEnd() + "\n");

    private static bool Write(string project, string item, string include, IReadOnlyList<(string Name, string? Value)> metadata)
    {
        var document = XDocument.Load(project, LoadOptions.PreserveWhitespace);
        var element = new XElement(item, new XAttribute(Include, include));
        foreach ((string name, string? value) in metadata)
        {
            if (value is not null)
            {
                element.SetAttributeValue(name, value);
            }
        }

        XElement root = document.Root!;
        XElement? last = root.Elements(ItemGroup).Where(group => group.Attribute("Condition") is null).Elements(item).LastOrDefault();
        if (last is not null)
        {
            last.AddAfterSelf(new XText("\n" + Indent + Indent), element);
        }
        else
        {
            var group = new XElement(ItemGroup, new XText("\n" + Indent + Indent), element, new XText("\n" + Indent));
            XElement? targets = root.Elements("Import").LastOrDefault(import => import.ElementsBeforeSelf("PropertyGroup").Any());
            if (targets is not null)
            {
                targets.AddBeforeSelf(group, new XText("\n\n" + Indent));
            }
            else
            {
                if (root.LastNode is XText trailing && string.IsNullOrWhiteSpace(trailing.Value))
                {
                    trailing.Remove();
                }

                root.Add(new XText("\n\n" + Indent), group, new XText("\n\n"));
            }
        }

        Save(document, project);
        return true;
    }

    public bool AddToFile(string directory, string file, string dependency, bool system, string? linkage)
    {
        if (Program(directory, file) is not { } program)
        {
            return false;
        }

        if (linkage is not null)
        {
            return Reject(program, "a directive of a file-based program holds no Linkage");
        }

        var directives = FileDirectives.Load(program);
        if (system)
        {
            if (!FoundByPkgConfig(dependency))
            {
                return Fail(program, "pkg-config does not find " + dependency);
            }

            directives.AddEntry(PkgConfigProperty, dependency);
            directives.Save();
            return true;
        }

        if (dependency.Contains(UrlMark, StringComparison.Ordinal))
        {
            return Reject(program, "a URL needs a project");
        }

        string full = Path.GetFullPath(dependency, directory);
        string relative = Relative(Path.GetDirectoryName(program)!, full);
        if (Directory.Exists(full))
        {
            if (Directory.GetFiles(full, ProjectPattern) is [var referenced])
            {
                directives.AddProject(Relative(Path.GetDirectoryName(program)!, referenced));
            }
            else
            {
                List<string> extensions = Extensions(full);
                if (extensions.Any(_sourceItems.ContainsKey))
                {
                    return Reject(program, "a vendored library needs a project");
                }

                if (!extensions.Any(IsHeader))
                {
                    return Fail(program, relative + " holds no project file, C source or header");
                }

                directives.AddEntry(IncludeDirectory, relative);
            }
        }
        else if (_sourceItems.TryGetValue(Path.GetExtension(dependency), out string? item) && (File.Exists(full) || dependency.Contains('*')))
        {
            if (!FileDirectives.Holds(item))
            {
                return Reject(program, "a " + item + " item needs a project");
            }

            directives.AddEntry(item, relative);
        }
        else if (PackageOf(dependency) is { } package)
        {
            directives.AddPackage(package.Name, package.Version);
        }
        else
        {
            return Fail(program, dependency + " is not a package, a source file or a directory");
        }

        directives.Save();
        return true;
    }

    public bool RemoveFromFile(string directory, string file, string dependency)
    {
        if (Program(directory, file) is not { } program)
        {
            return false;
        }

        var directives = FileDirectives.Load(program);
        if (!directives.Remove(dependency, Relative(Path.GetDirectoryName(program)!, Path.GetFullPath(dependency, directory))))
        {
            return Fail(program, "no directive of the file names " + dependency);
        }

        directives.Save();
        return true;
    }

    private static List<string> Extensions(string directory) =>
        [.. Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories).Select(Path.GetExtension).OfType<string>()];

    private static bool IsHeader(string extension) => _headerExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase);

    private static (string Name, string Version)? PackageOf(string dependency)
    {
        int at = dependency.IndexOf(VersionSeparator);
        return at > 0 && !dependency.Contains('/') ? (dependency[..at], dependency[(at + 1)..]) : null;
    }

    private bool FoundByPkgConfig(string name) =>
        find(PkgConfigProgram) is { } program && runner.Run(program, ["--exists", name]).ExitCode == 0;

    private string? Program(string directory, string file)
    {
        string full = Path.GetFullPath(file, directory);
        if (File.Exists(full))
        {
            return full;
        }

        Fail(full, "the file does not exist");
        return null;
    }

    private bool Reject(string path, string note)
    {
        Diagnostics.Add(DiagnosticCode.CD0011, new Location(path, 0, 0), new Note(null, note));
        return false;
    }

    private string? Project(string directory, string? named)
    {
        if (named is not null)
        {
            string full = Path.GetFullPath(named, directory);
            if (File.Exists(full))
            {
                return full;
            }

            Fail(full, "the project file does not exist");
            return null;
        }

        if (Directory.GetFiles(directory, ProjectPattern) is [var only])
        {
            return only;
        }

        Fail(directory, "the directory needs exactly one project file");
        return null;
    }

    private bool AddSystem(string project, string name, string? linkage)
    {
        if (!FoundByPkgConfig(name))
        {
            return Fail(project, "pkg-config does not find " + name);
        }

        return Write(project, NativeLibraryItem, name, [("PkgConfig", name), ("Linkage", linkage)]);
    }

    private bool AddUrl(string project, string url, string? linkage, string? name)
    {
        string? cache = ProjectLoader.Load(runner, project, new DiagnosticBag())?.CacheDirectory;
        if (SourceCache.Add(runner, url, BuildPaths.WithCache(environment, cache), out string hash, out string? failure) is null)
        {
            return Fail(project, url + " could not be fetched: " + failure);
        }

        return WriteUrl(project, name ?? SourceCache.NameOf(url), url, hash, linkage);
    }

    private static bool WriteUrl(string project, string include, string url, string hash, string? linkage)
    {
        var document = XDocument.Load(project, LoadOptions.PreserveWhitespace);
        List<XElement> named =
        [
            .. document.Root!.Elements(ItemGroup).Where(group => group.Attribute("Condition") is null).Elements(SourceReferenceItem)
                .Where(element => element.Attribute("Condition") is null && element.Attribute(Include)?.Value == include),
        ];
        if (named is not [var kept, .. var others])
        {
            return Write(project, SourceReferenceItem, include, [("Url", url), ("Hash", hash), ("Linkage", linkage)]);
        }

        foreach ((string metadata, string? value) in new[] { ("Path", null), ("Url", url), ("Hash", hash), ("Linkage", linkage) })
        {
            if (metadata == "Linkage" && value is null)
            {
                continue;
            }

            foreach (XElement child in kept.Elements(metadata).ToList())
            {
                Detach(child);
            }

            kept.SetAttributeValue(metadata, value);
        }

        foreach (XElement other in others)
        {
            Detach(other);
        }

        Save(document, project);
        return true;
    }

    private bool AddDirectory(string project, string full, string relative, string? linkage, string? name)
    {
        if (Directory.GetFiles(full, ProjectPattern) is [var referenced])
        {
            return Write(project, ProjectReference, Relative(Path.GetDirectoryName(project)!, referenced), [("Linkage", linkage)]);
        }

        List<string> extensions = Extensions(full);
        if (extensions.Any(_sourceItems.ContainsKey))
        {
            return Write(project, SourceReferenceItem, name ?? Path.GetFileName(full), [("Path", relative), ("Linkage", linkage)]);
        }

        if (extensions.Any(IsHeader))
        {
            return Write(project, IncludeDirectory, relative, []);
        }

        return Fail(project, relative + " holds no project file, C source or header");
    }

    private bool AddPackage(string project, string name, string version, string? linkage)
    {
        ToolResult added = runner.Run("dotnet", ["add", project, "package", name, "--version", version]);
        if (added.ExitCode != 0)
        {
            return Fail(project, "dotnet add package failed: " + added.StandardOutput.Trim() + added.StandardError.Trim());
        }

        if (linkage is null)
        {
            return true;
        }

        var document = XDocument.Load(project, LoadOptions.PreserveWhitespace);
        foreach (XElement element in document.Root!.Elements(ItemGroup).Elements(PackageReference).Where(element => element.Attribute(Include)?.Value == name))
        {
            element.SetAttributeValue("Linkage", linkage);
        }

        Save(document, project);
        return true;
    }

    private bool Fail(string path, string note)
    {
        Diagnostics.Add(DiagnosticCode.CD0001, new Location(path, 0, 0), new Note(null, note));
        return false;
    }
}
