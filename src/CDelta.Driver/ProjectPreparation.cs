using System.Text.Json;
using System.Xml.Linq;
using CDelta.Diagnostics;
using CDelta.Toolchain;

namespace CDelta.Driver;

public sealed class ProjectPreparation(string? mode)
{
    public const string PreparedVariable = "CDELTA_PREPARED";
    public const string EveryProject = "*";

    private const string PrepareTarget = "CDeltaPrepare";
    private const char PathSeparator = ';';
    private const string ModeProperty = "OptimizeMode";
    private const string ConfigurationProperty = "Configuration";
    private const string TargetElement = "Target";
    private const string ImportElement = "Import";
    private const string ImportedProject = "Project";
    private const string PackageTargetsSuffix = ".nuget.g.targets";
    private const string AssetsLibraries = "libraries";
    private const char VersionSeparator = '/';

    private static readonly string[] _sdkImports = ["Sdk.props", "Sdk.targets"];
    private static readonly string[] _directoryFiles = ["Directory.Build.props", "Directory.Build.targets"];

    private readonly Dictionary<string, ToolResult> _runs = new(StringComparer.Ordinal);
    private ProjectPreparation? _hosts;

    public ProjectPreparation ForHosts() => _hosts ??= new ProjectPreparation(HostBuilds.Mode);

    public bool? Run(IProcessRunner runner, ProjectPlan plan, IReadOnlyDictionary<string, string>? properties, string? configuration, DiagnosticBag diagnostics)
    {
        if (IsDone(plan.ProjectPath) || LibraryLocator.IsStdProject(plan.ProjectPath, Environment.GetEnvironmentVariable) || !HasTargets(plan))
        {
            return false;
        }

        Dictionary<string, string> passed = new(properties ?? new Dictionary<string, string>(), StringComparer.OrdinalIgnoreCase);
        if (mode is not null)
        {
            passed[ModeProperty] = mode;
        }

        if (configuration is not null)
        {
            passed[ConfigurationProperty] = configuration;
        }

        List<string> arguments = ["msbuild", plan.ProjectPath, "-restore", "-t:" + PrepareTarget, "-nologo", "-nodeReuse:false", "-p:UseSharedCompilation=false", "-v:quiet",
            .. passed.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => "-property:" + pair.Key + "=" + pair.Value)];
        string key = string.Join('\n', arguments);
        if (!_runs.TryGetValue(key, out ToolResult result))
        {
            string prepared = string.Join(PathSeparator, new[] { Environment.GetEnvironmentVariable(PreparedVariable), plan.ProjectPath }.Where(entry => !string.IsNullOrEmpty(entry)));
            result = runner.Run("dotnet", arguments, new Dictionary<string, string> { [PreparedVariable] = prepared });
            _runs.Add(key, result);
        }

        if (result.ExitCode != 0)
        {
            diagnostics.Add(DiagnosticCode.CD0001, new Location(plan.ProjectPath, 0, 0), new Note(null, "the targets of the project failed: " + result.StandardOutput.Trim() + result.StandardError.Trim()));
            return null;
        }

        return true;
    }

    private static bool IsDone(string project)
    {
        string[] listed = (Environment.GetEnvironmentVariable(PreparedVariable) ?? string.Empty).Split(PathSeparator, StringSplitOptions.RemoveEmptyEntries);
        return listed.Contains(EveryProject, StringComparer.Ordinal) || listed.Contains(project, StringComparer.Ordinal);
    }

    private static bool HasTargets(ProjectPlan plan) =>
        DeclaresTargets(plan.ProjectPath)
        || _directoryFiles.Any(name => Above(plan.Directory, name) is { } file && DeclaresTargets(file))
        || Unrestored(plan)
        || (plan.AssetsFile is { } assets && PackagesBringTargets(Path.Combine(Path.GetDirectoryName(assets)!, Path.GetFileName(plan.ProjectPath) + PackageTargetsSuffix)));

    private static bool DeclaresTargets(string file) =>
        XDocument.Load(file).Descendants().Any(element =>
            element.Name.LocalName == TargetElement
            || (element.Name.LocalName == ImportElement && !_sdkImports.Contains(Path.GetFileName(((string?)element.Attribute(ImportedProject) ?? string.Empty).Replace('\\', '/')), StringComparer.OrdinalIgnoreCase)));

    private static string? Above(string directory, string name)
    {
        for (DirectoryInfo? current = new(directory); current is not null; current = current.Parent)
        {
            string file = Path.Combine(current.FullName, name);
            if (File.Exists(file))
            {
                return file;
            }
        }

        return null;
    }

    private static bool Unrestored(ProjectPlan plan)
    {
        List<string> referenced =
        [
            .. (plan.PackageReferences ?? []).Select(reference => reference.Name),
            .. (plan.HostReferences ?? []).Where(reference => reference.Kind == HostKind.Package).Select(reference => reference.Name),
        ];
        if (referenced.Count == 0)
        {
            return false;
        }

        if (plan.AssetsFile is not { } assets || !File.Exists(assets))
        {
            return true;
        }

        using var document = JsonDocument.Parse(File.ReadAllText(assets));
        HashSet<string> restored = new(document.RootElement.GetProperty(AssetsLibraries).EnumerateObject().Select(library => library.Name.Split(VersionSeparator)[0]), StringComparer.OrdinalIgnoreCase);
        return !referenced.All(restored.Contains);
    }

    private static bool PackagesBringTargets(string generated) =>
        File.Exists(generated) && XDocument.Load(generated).Descendants().Any(element => element.Name.LocalName == ImportElement);
}
