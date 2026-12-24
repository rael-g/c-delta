using System.Text.Json;
using CDelta.Core;
using CDelta.Diagnostics;
using CDelta.Toolchain;

namespace CDelta.Driver;

public static class ProjectLoader
{
    private const string Properties = "OutputType,OptimizeMode,PackageName,CToolchain,EmitC,CDeltaTarget,EntrySymbol,LinkerScript,LinkerArgs,LibraryKind,Soname,Version,IsTestProject,AllocationPanics,TestRunner,StackTraces,DebugSymbols,PkgConfig,ProjectAssetsFile,NoWarn,WarningsAsErrors,LinkLibC,UseArtifactsOutput,ArtifactsPath,CDeltaCacheDir,CDeltaPrefix";
    public const string SourceKey = "source:";
    public const string PackageKey = "package:";
    public const string NativeKey = "native:";
    private const string AlwaysMode = "Always";
    private const string PreserveNewestMode = "PreserveNewest";
    private const string ParentPrefix = "..";
    private const string Items = "Compile,CSource,CppSource,AsmSource,CIncludeDir,CDefine,NativeLibrary,NativeLibraryDir,BuildOption,ProjectReference,SourceReference,PkgConfigPath,CConfigHeader,CHeader,PackageReference,CDeltaPackage,CDeltaInput,CAnnotations,CProjection,Content,None,PrebuiltLibrary";

    public static ProjectPlan? Load(IProcessRunner runner, string projectPath, DiagnosticBag diagnostics, string? configuration = null, IReadOnlyDictionary<string, string>? globalProperties = null)
    {
        string full = Path.GetFullPath(projectPath);
        ToolResult result = runner.Run("dotnet", ["msbuild", full, "-getProperty:" + Properties, "-getItem:" + Items, "-nologo", "-nodeReuse:false", "-p:UseSharedCompilation=false", .. configuration is null ? Array.Empty<string>() : ["-property:Configuration=" + configuration], .. (globalProperties ?? new Dictionary<string, string>()).Select(pair => "-property:" + pair.Key + "=" + pair.Value)]);
        if (result.ExitCode != 0)
        {
            diagnostics.Add(DiagnosticCode.CD0001, new Location(projectPath, 0, 0), new Note(null, "the project could not be evaluated: " + result.StandardOutput.Trim() + result.StandardError.Trim()));
            return null;
        }

        using var document = JsonDocument.Parse(result.StandardOutput);
        JsonElement properties = document.RootElement.GetProperty("Properties");
        JsonElement items = document.RootElement.GetProperty("Items");
        string? explicitName = Property(properties, "PackageName");
        string? name = explicitName is null ? PackageNames.Derive(Path.GetFileNameWithoutExtension(full))
            : PackageNames.IsValid(explicitName) ? explicitName : null;
        if (name is null)
        {
            string reason = explicitName is null
                ? "no package name can be derived from the project file name; set PackageName"
                : "the PackageName " + explicitName + " is not ASCII letters, digits, '.', '-' and '_' starting with a letter";
            diagnostics.Add(DiagnosticCode.CD0001, new Location(projectPath, 0, 0), new Note(null, reason));
            return null;
        }

        string directory = Path.GetDirectoryName(full)!;
        string[] sources = [.. Entries(items, "Compile").Where(e => Metadata(e, "CDeltaGenerated") != "true").Select(e => Full(e, directory)).Order(StringComparer.Ordinal)];
        string[] repeated = [.. sources.GroupBy(source => source, StringComparer.Ordinal).Where(group => group.Count() > 1).Select(group => group.Key)];
        foreach (string source in repeated)
        {
            diagnostics.Add(DiagnosticCode.CD0001, new Location(projectPath, 0, 0), new Note(null, Path.GetRelativePath(directory, source).Replace('\\', '/') + " is a Compile item more than once"));
        }

        string[] options = [.. Entries(items, "BuildOption").GroupBy(Identity, StringComparer.Ordinal).Where(group => group.Count() > 1).Select(group => group.Key)];
        foreach (string option in options)
        {
            diagnostics.Add(DiagnosticCode.CD0001, new Location(projectPath, 0, 0), new Note(null, option + " is a BuildOption item more than once"));
        }

        if (repeated.Length > 0 || options.Length > 0)
        {
            return null;
        }

        return new ProjectPlan(
            full,
            name,
            Property(properties, "CDeltaTarget"),
            Property(properties, "OptimizeMode"),
            Property(properties, "CToolchain"),
            string.Equals(Property(properties, "EmitC"), "true", StringComparison.OrdinalIgnoreCase),
            sources,
            [.. Entries(items, "CSource").Select(e => (Full(e, directory), Metadata(e, "Flags") ?? string.Empty))],
            [.. Entries(items, "CppSource").Select(e => (Full(e, directory), Metadata(e, "Flags") ?? string.Empty))],
            [.. Entries(items, "CIncludeDir").Select(e => Full(e, directory))],
            [.. Entries(items, "CDefine").Select(e => Metadata(e, "Value") is { Length: > 0 } value ? Identity(e) + "=" + value : Identity(e))],
            [.. Own(items, "NativeLibrary").Select(e => (Identity(e), string.Equals(Metadata(e, "Linkage"), "Static", StringComparison.OrdinalIgnoreCase), Metadata(e, "PkgConfig")))],
            [.. Entries(items, "NativeLibraryDir").Select(e => Full(e, directory))],
            [.. Entries(items, "AsmSource").Select(e => (Full(e, directory), Metadata(e, "Flags") ?? string.Empty))],
            Property(properties, "EntrySymbol"),
            Property(properties, "LinkerScript") is { } script ? Path.GetFullPath(script, directory) : null,
            [.. (Property(properties, "LinkerArgs") ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries)],
            Property(properties, "OutputType"),
            Property(properties, "LibraryKind"),
            Property(properties, "Version") ?? "1.0.0",
            Entries(items, "BuildOption").ToDictionary(Identity, e => new BuildOption(Metadata(e, "Value") ?? string.Empty, Metadata(e, "Type") is { Length: > 0 } type ? type : null), StringComparer.Ordinal),
            string.Equals(Property(properties, "IsTestProject"), "true", StringComparison.OrdinalIgnoreCase),
            [.. Own(items, "ProjectReference").Select(e => (Full(e, directory), Metadata(e, "Linkage") ?? string.Empty))],
            AllocationPanics: Property(properties, "AllocationPanics"),
            TestRunner: Property(properties, "TestRunner"),
            StackTraces: Property(properties, "StackTraces"),
            DebugSymbols: Property(properties, "DebugSymbols"),
            SourceReferences: [.. Own(items, "SourceReference").Select(e => new SourceReference(
                Identity(e),
                Set(e, "Url"),
                Set(e, "Path") is { } vendored ? Path.GetFullPath(vendored, directory) : null,
                Set(e, "Sources"),
                Set(e, "IncludeDirs"),
                Set(e, "Defines"),
                Set(e, "Recipe"),
                Set(e, "Linkage"),
                Set(e, "Hash"),
                Set(e, "PkgConfig")))],
            PkgConfigPaths: [.. Entries(items, "PkgConfigPath").Select(e => Full(e, directory))],
            ConfigHeaders: [.. Entries(items, "CConfigHeader").Select(e => new ConfigHeader(Full(e, directory), Set(e, "Style"), Set(e, "Header"), Set(e, "Values")))],
            PkgConfig: Property(properties, "PkgConfig"),
            Soname: Property(properties, "Soname"),
            PackageReferences: [.. Own(items, "PackageReference").Select(e => (Identity(e), Metadata(e, "Linkage") ?? string.Empty))],
            CarriedPackages: [.. Entries(items, "CDeltaPackage").Select(e => Full(e, directory))],
            AssetsFile: Property(properties, "ProjectAssetsFile") is { } assets ? Path.GetFullPath(assets, directory) : null,
            LinkLibC: Property(properties, "LinkLibC"),
            Headers: [.. Entries(items, "CHeader").Select(e => Full(e, directory))],
            Annotations: [.. Entries(items, "CAnnotations").Select(e => Full(e, directory))],
            Projections: [.. Entries(items, "CProjection").Select(e => Full(e, directory))],
            TestReferences:
            [
                .. Own(items, "ProjectReference").Where(IsTest).Select(e => Full(e, directory)),
                .. Own(items, "SourceReference").Where(IsTest).Select(e => SourceKey + Identity(e)),
                .. Own(items, "PackageReference").Where(IsTest).Select(e => PackageKey + Identity(e)),
                .. Own(items, "NativeLibrary").Where(IsTest).Select(e => NativeKey + Identity(e)),
            ],
            Inputs: [.. Entries(items, "CDeltaInput").Select(e => (Identity(e), Full(e, directory)))],
            NoWarn: Ids(Property(properties, "NoWarn")),
            WarningsAsErrors: Ids(Property(properties, "WarningsAsErrors")),
            ArtifactsPath: string.Equals(Property(properties, "UseArtifactsOutput"), "true", StringComparison.OrdinalIgnoreCase) && Property(properties, "ArtifactsPath") is { } artifacts ? Path.GetFullPath(artifacts, directory) : null,
            CacheDirectory: Property(properties, "CDeltaCacheDir") is { } cache ? Path.GetFullPath(cache, directory) : null,
            Prefix: Property(properties, "CDeltaPrefix") is { Length: > 0 } prefix ? Path.GetFullPath(prefix, directory) : null,
            NativeLinkages: [.. Own(items, "NativeLibrary").Select(e => (Identity(e), Metadata(e, "Linkage") ?? string.Empty))],
            Content: [.. ContentItems(items, directory, name)],
            HostReferences: [.. HostReferences(items, directory)],
            PrebuiltLibraries: [.. Entries(items, "PrebuiltLibrary").Select(e => new PrebuiltLibrary(
                Identity(e),
                Set(e, "Url"),
                Set(e, "Hash"),
                Ids(Metadata(e, "Targets")),
                Set(e, "Linkage"),
                string.Equals(Metadata(e, "Optional"), "true", StringComparison.OrdinalIgnoreCase)))]);
    }

    private static IEnumerable<ContentFile> ContentItems(JsonElement items, string directory, string owner) =>
        Entries(items, "Content").Concat(Entries(items, "None"))
            .Where(e => CopyMode(e) is not null)
            .Select(e => new ContentFile(owner, Full(e, directory), ContentPath(e, directory), CopyMode(e) == AlwaysMode));

    private static string? CopyMode(JsonElement entry) =>
        Metadata(entry, "CopyToOutputDirectory") is { } mode
            ? new[] { AlwaysMode, PreserveNewestMode }.FirstOrDefault(known => string.Equals(known, mode, StringComparison.OrdinalIgnoreCase))
            : null;

    private static string ContentPath(JsonElement entry, string directory)
    {
        if (Set(entry, "Link") is { } link)
        {
            return link;
        }

        string relative = Path.GetRelativePath(directory, Full(entry, directory));
        return relative.StartsWith(ParentPrefix, StringComparison.Ordinal) || Path.IsPathRooted(relative) ? Path.GetFileName(relative) : relative;
    }

    private static bool IsTest(JsonElement entry) => string.Equals(Metadata(entry, "Test"), "true", StringComparison.OrdinalIgnoreCase);

    private static string[] Ids(string? listed) =>
        (listed ?? string.Empty).Split([';', ',', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static string? Property(JsonElement properties, string name) =>
        properties.TryGetProperty(name, out JsonElement value) && value.GetString() is { Length: > 0 } text ? text : null;

    private static IEnumerable<HostReference> HostReferences(JsonElement items, string directory) =>
    [
        .. Hosted(items, "ProjectReference").Select(e => new HostReference(HostKind.Project, Identity(e), Full(e, directory))),
        .. Hosted(items, "PackageReference").Select(e => new HostReference(HostKind.Package, Identity(e), null)),
        .. Hosted(items, "SourceReference").Select(e => new HostReference(
            HostKind.Source,
            Identity(e),
            null,
            new SourceReference(Identity(e), Set(e, "Url"), Set(e, "Path") is { } path ? Path.GetFullPath(path, directory) : null, Set(e, "Sources"), Set(e, "IncludeDirs"), Set(e, "Defines"), Set(e, "Recipe"), Set(e, "Linkage"), Set(e, "Hash"), Set(e, "PkgConfig")))),
        .. Hosted(items, "NativeLibrary").Select(e => new HostReference(HostKind.Native, Identity(e), null)),
    ];

    private static IEnumerable<JsonElement> Own(JsonElement items, string name) => Entries(items, name).Where(e => !IsHost(e));

    private static IEnumerable<JsonElement> Hosted(JsonElement items, string name) => Entries(items, name).Where(IsHost);

    private static bool IsHost(JsonElement entry) => string.Equals(Metadata(entry, "Host"), "true", StringComparison.OrdinalIgnoreCase);

    private static IEnumerable<JsonElement> Entries(JsonElement items, string name) =>
        items.TryGetProperty(name, out JsonElement list) ? list.EnumerateArray() : [];

    private static string Identity(JsonElement entry) => entry.GetProperty("Identity").GetString()!;

    private static string Full(JsonElement entry, string directory) =>
        entry.TryGetProperty("FullPath", out JsonElement full) && full.GetString() is { Length: > 0 } path
            ? path
            : Path.GetFullPath(Identity(entry), directory);

    private static string? Set(JsonElement entry, string name) => Metadata(entry, name) is { Length: > 0 } text ? text : null;

    private static string? Metadata(JsonElement entry, string name) =>
        entry.TryGetProperty(name, out JsonElement value) ? value.GetString() : null;
}
