using System.Collections.Immutable;
using CDelta.Diagnostics;
using CDelta.Frontend.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace CDelta.Driver;

/// <summary>Keeps the compilations of one project between checks, so a change reparses only what it touches.</summary>
public sealed class BindingSession
{
    private readonly Dictionary<string, Bound> _projects = new(StringComparer.Ordinal);
    private readonly Dictionary<string, BindingInputs> _inputs = new(StringComparer.Ordinal);

    private sealed record Bound(CSharpProject Project, string Shape, Dictionary<string, string> Texts);

    public const string CheckedRole = "checked";

    public int Created { get; private set; }

    /// <summary>The inputs of the last binding of a role, or null when the role was never bound.</summary>
    public BindingInputs? Inputs(string role) => _inputs.GetValueOrDefault(role);

    internal CSharpFrontend Bind(
        string role,
        IReadOnlyList<SourceInput> sources,
        string corelib,
        string package,
        IReadOnlyList<string> symbols,
        ImmutableArray<DiagnosticAnalyzer> analyzers,
        IReadOnlyList<SourcePackage> dependencies,
        DiagnosticBag diagnostics,
        IVerdictStore? verdicts = null)
    {
        string key = role + '\0' + package;
        string shape = string.Join('\0', [corelib, .. symbols, .. dependencies.SelectMany(item => (string[])[item.Name, .. item.References, .. item.Sources.Select(source => source.FullPath + '\0' + source.Text)])]);
        var texts = sources.ToDictionary(source => source.FullPath, source => source.Text, StringComparer.Ordinal);
        if (_projects.TryGetValue(key, out Bound? known) && known.Shape == shape && known.Texts.Keys.All(texts.ContainsKey))
        {
            foreach (SourceInput source in sources.Where(source => !known.Texts.TryGetValue(source.FullPath, out string? text) || text != source.Text))
            {
                known.Project.Change(source);
            }
        }
        else
        {
            known = new Bound(new CSharpProject(sources, corelib, package, symbols, analyzers, dependencies, verdicts), shape, texts);
            Created++;
        }

        _projects[key] = known with { Texts = texts };
        _inputs[role] = new BindingInputs(corelib, package, symbols, sources, dependencies);
        return known.Project.Bind(diagnostics);
    }
}
