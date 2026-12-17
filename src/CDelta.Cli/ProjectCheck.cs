using System.Globalization;
using System.Text.RegularExpressions;
using CDelta.Diagnostics;
using CDelta.Driver;
using CDelta.Frontend.CSharp;
using CDelta.Toolchain;

namespace CDelta.Cli;

internal sealed partial class ProjectCheck(IProcessRunner runner)
{
    private const int ErrorSeverity = 1;
    private const int WarningSeverity = 2;
    private const string ProjectPattern = "*.csproj";
    private const string DefaultTarget = "native";
    private const string DefaultMode = "Debug";
    private const string DefaultToolchain = "auto";
    private const string NoteKind = "note";
    private const string WarningKind = "warning";

    private const string SdkName = "CDelta.Sdk";

    private readonly Dictionary<string, ProjectPlan> _plans = new(StringComparer.Ordinal);
    private readonly Dictionary<string, BindingSession> _sessions = new(StringComparer.Ordinal);

    [GeneratedRegex(@"^(?<path>.+?)(?:\((?<line>[0-9]+),(?<column>[0-9]+)\))?: (?<kind>error|warning|note)(?: (?<code>[A-Z]+[0-9]+))?: (?<text>.*)$")]
    private static partial Regex Reported();

    public static bool IsCDelta(string project) => File.ReadAllText(project).Contains(SdkName, StringComparison.Ordinal);

    public static string? ProjectOf(string file)
    {
        for (string? directory = Path.GetDirectoryName(file); directory is not null; directory = Path.GetDirectoryName(directory))
        {
            if (Directory.Exists(directory) && Directory.GetFiles(directory, ProjectPattern).Order(StringComparer.Ordinal).FirstOrDefault() is { } project)
            {
                return project;
            }
        }

        return null;
    }

    public BindingInputs? Inputs(string project) => _sessions.GetValueOrDefault(project)?.Inputs(BindingSession.CheckedRole);

    public void Forget(string project) => _plans.Remove(project);

    public IReadOnlyList<EditorDiagnostic> Run(string? project, string document, IReadOnlyDictionary<string, string> overlays)
    {
        string key = project ?? document;
        ProjectPlan? plan = null;
        if (project is not null && !_plans.TryGetValue(project, out plan))
        {
            var loading = new DiagnosticBag();
            plan = PackageGraph.Load(runner, project, loading);
            if (plan is null)
            {
                return Parsed(loading.Items.Select(DiagnosticFormatter.Format), document);
            }

            _plans.Add(project, plan);
        }

        if (!_sessions.TryGetValue(key, out BindingSession? session))
        {
            session = new BindingSession();
            _sessions.Add(key, session);
        }

        var options = new CompilerOptions(
            plan?.Sources ?? [document],
            plan?.Target ?? DefaultTarget,
            plan?.OptimizeMode ?? DefaultMode,
            null,
            plan?.Toolchain ?? DefaultToolchain,
            false,
            null,
            false,
            false,
            plan,
            CheckOnly: true,
            Overlays: overlays,
            Session: session);
        return Parsed(new BuildPipeline(runner, Environment.GetEnvironmentVariable).Build(options).Messages, document);
    }

    private static int Number(Group group) => group.Success ? int.Parse(group.Value, CultureInfo.InvariantCulture) : 0;

    private static List<EditorDiagnostic> Parsed(IEnumerable<string> messages, string document)
    {
        var found = new List<EditorDiagnostic>();
        foreach (string line in messages.SelectMany(message => message.Split('\n')))
        {
            Match match = Reported().Match(line);
            if (match.Success && match.Groups["kind"].Value != NoteKind)
            {
                string path = match.Groups["path"].Value;
                found.Add(new EditorDiagnostic(
                    File.Exists(path) ? Path.GetFullPath(path) : document,
                    Number(match.Groups["line"]),
                    Number(match.Groups["column"]),
                    match.Groups["kind"].Value == WarningKind ? WarningSeverity : ErrorSeverity,
                    match.Groups["code"].Value,
                    match.Groups["text"].Value));
            }
            else if (found.Count > 0 && line.Length > 0)
            {
                string text = match.Success ? match.Groups["text"].Value : line;
                found[^1] = found[^1] with { Message = found[^1].Message + "\n" + text };
            }
        }

        return found;
    }
}
