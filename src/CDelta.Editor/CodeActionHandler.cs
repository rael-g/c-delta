using System.Collections.Immutable;
using System.Text.Json.Nodes;
using CDelta.Frontend.CSharp.Rules;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CodeRefactorings;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace CDelta.Editor;

/// <summary>Roslyn's code fixes and refactorings, each offered only when the rules of CΔ find no new error in its result.</summary>
internal sealed class CodeActionHandler
{
    private const string QuickFix = "quickfix";
    private const string Refactor = "refactor";
    private const string Stale = "The document changed since the actions were listed; ask for them again.";
    private const string NothingToAct = "The document is not part of the package.";
    private const string UnknownAction = "There is no such code action.";
    private const string AnalyzerFailure = "AD0001";
    private const int RememberedOffers = 512;
    private const int ErrorSeverity = 1;
    private const int WarningSeverity = 2;
    private const int InformationSeverity = 3;
    private const int HintSeverity = 4;

    private readonly OrderedDictionary<string, Offer> _offers = new(StringComparer.Ordinal);
    private readonly List<string> _refused = [];

    private sealed record Offer(string Path, string Text, JsonObject Changes);

    private sealed record Candidate(string Title, CodeAction Action, string Kind, Diagnostic? Diagnostic);

    /// <summary>The titles of the actions the last listing found and left out because their result adds an error.</summary>
    public IReadOnlyList<string> Refused => _refused;

    public JsonNode? List(Document? document, JsonNode parameters)
    {
        if (document is null)
        {
            throw new RequestRefusedException(NothingToAct);
        }

        SourceText text = document.GetTextAsync().GetAwaiter().GetResult();
        int start = Positions.Offset(text, parameters["range"]!["start"]!);
        int end = Positions.Offset(text, parameters["range"]!["end"]!);
        var span = TextSpan.FromBounds(Math.Min(start, end), Math.Max(start, end));
        string[] only = [.. (parameters["context"]?["only"]?.AsArray() ?? []).Select(kind => kind!.GetValue<string>())];

        _refused.Clear();
        ImmutableArray<string> before = CdRules.Errors(document.Project);
        var listed = new JsonArray();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (Candidate candidate in Candidates(document, span).Where(candidate => Wanted(candidate.Kind, only)))
        {
            if (Changed(document, candidate.Action, before, out bool refused) is not { } changes)
            {
                if (refused)
                {
                    _refused.Add(candidate.Title);
                }

                continue;
            }

            if (!seen.Add(candidate.Title + '\0' + changes.ToJsonString()))
            {
                continue;
            }

            string id = Guid.NewGuid().ToString("N");
            _offers[id] = new Offer(document.FilePath!, text.ToString(), changes);
            while (_offers.Count > RememberedOffers)
            {
                _offers.RemoveAt(0);
            }

            var item = new JsonObject
            {
                ["title"] = candidate.Title,
                ["kind"] = candidate.Kind,
                ["data"] = new JsonObject { ["id"] = id, ["uri"] = new Uri(document.FilePath!).AbsoluteUri },
            };
            if (candidate.Diagnostic is { } diagnostic)
            {
                item["diagnostics"] = new JsonArray(Describe(text, diagnostic));
            }

            listed.Add(item);
        }

        return listed;
    }

    public JsonNode? Resolve(Document? document, JsonNode parameters)
    {
        string? id = parameters["data"]?["id"]?.GetValue<string>();
        if (id is null || !_offers.TryGetValue(id, out Offer? offer))
        {
            throw new RequestRefusedException(UnknownAction);
        }

        if (document?.GetTextAsync().GetAwaiter().GetResult().ToString() != offer.Text)
        {
            throw new RequestRefusedException(Stale);
        }

        JsonObject resolved = parameters.DeepClone().AsObject();
        resolved.Remove("textDocument");
        resolved.Remove("workspace");
        resolved["edit"] = new JsonObject { ["changes"] = offer.Changes.DeepClone() };
        return resolved;
    }

    private static bool Wanted(string kind, string[] only) =>
        only.Length == 0 || only.Any(wanted => kind == wanted || kind.StartsWith(wanted + '.', StringComparison.Ordinal));

    private static IEnumerable<Candidate> Candidates(Document document, TextSpan span)
    {
        foreach ((Diagnostic diagnostic, CodeFixProvider provider) in Diagnostics(document, span).SelectMany(
            diagnostic => EditorHost.Fixes.Where(fix => fix.FixableDiagnosticIds.Contains(diagnostic.Id)).Select(fix => (diagnostic, fix))))
        {
            var registered = new List<CodeAction>();
            Run(() => provider.RegisterCodeFixesAsync(new CodeFixContext(document, diagnostic, (action, _) => registered.Add(action), CancellationToken.None)));
            foreach ((string title, CodeAction action) in registered.SelectMany(Flatten))
            {
                yield return new Candidate(title, action, QuickFix, diagnostic);
            }
        }

        foreach (CodeRefactoringProvider provider in EditorHost.Refactorings)
        {
            var registered = new List<CodeAction>();
            Run(() => provider.ComputeRefactoringsAsync(new CodeRefactoringContext(document, span, registered.Add, CancellationToken.None)));
            foreach ((string title, CodeAction action) in registered.SelectMany(Flatten))
            {
                yield return new Candidate(title, action, Refactor, null);
            }
        }
    }

    private static void Run(Func<Task> work)
    {
        try
        {
            work().GetAwaiter().GetResult();
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            Console.Error.WriteLine(exception.Message);
        }
    }

    private static IEnumerable<(string Title, CodeAction Action)> Flatten(CodeAction action) =>
        action.NestedActions.IsEmpty
            ? [(action.Title, action)]
            : action.NestedActions.SelectMany(Flatten).Select(nested => (Continues(nested.Title) ? action.Title + ' ' + nested.Title : nested.Title, nested.Action));

    private static bool Continues(string title) => title.Length > 0 && char.IsLower(title[0]);

    private static List<Diagnostic> Diagnostics(Document document, TextSpan span)
    {
        SemanticModel model = document.GetSemanticModelAsync().GetAwaiter().GetResult()!;
        SyntaxTree tree = model.SyntaxTree;
        Compilation compilation = model.Compilation;
        ImmutableArray<DiagnosticAnalyzer> analyzers = [.. EditorHost.Analyzers, .. SubsetAnalyzers.Create()];
        CompilationWithAnalyzers analyzed = compilation.WithAnalyzers(analyzers, new CompilationWithAnalyzersOptions(document.Project.AnalyzerOptions, null, false, false));
        var found = new List<Diagnostic>(model.GetDiagnostics(span));
        found.AddRange(analyzed.GetAnalyzerSyntaxDiagnosticsAsync(tree, CancellationToken.None).GetAwaiter().GetResult());
        found.AddRange(analyzed.GetAnalyzerSemanticDiagnosticsAsync(model, span, CancellationToken.None).GetAwaiter().GetResult());
        return [.. found.Where(item => item.Id != AnalyzerFailure && item.Location.IsInSource && item.Location.SourceSpan.IntersectsWith(span)).DistinctBy(item => (item.Id, item.Location.SourceSpan))];
    }

    private static JsonObject? Changed(Document document, CodeAction action, ImmutableArray<string> before, out bool refused)
    {
        refused = false;
        if (action is CodeActionWithOptions)
        {
            return null;
        }

        ImmutableArray<CodeActionOperation> operations;
        try
        {
            operations = action.GetOperationsAsync(CancellationToken.None).GetAwaiter().GetResult();
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            Console.Error.WriteLine(exception.Message);
            return null;
        }

        if (operations is not [ApplyChangesOperation { ChangedSolution: { } after }])
        {
            return null;
        }

        Solution original = document.Project.Solution;
        SolutionChanges changes = after.GetChanges(original);
        if (changes.GetAddedProjects().Any() || changes.GetRemovedProjects().Any())
        {
            return null;
        }

        var edits = new JsonObject();
        foreach (ProjectChanges project in changes.GetProjectChanges())
        {
            if (project.ProjectId != document.Project.Id || project.GetAddedDocuments().Any() || project.GetRemovedDocuments().Any()
                || project.GetAddedMetadataReferences().Any() || project.GetRemovedMetadataReferences().Any()
                || project.GetAddedProjectReferences().Any() || project.GetRemovedProjectReferences().Any()
                || project.GetAddedAnalyzerConfigDocuments().Any() || project.GetChangedAnalyzerConfigDocuments().Any() || project.GetRemovedAnalyzerConfigDocuments().Any()
                || project.GetAddedAdditionalDocuments().Any() || project.GetChangedAdditionalDocuments().Any() || project.GetRemovedAdditionalDocuments().Any())
            {
                return null;
            }

            foreach (DocumentId id in project.GetChangedDocuments())
            {
                Document previous = original.GetDocument(id)!;
                if (previous.FilePath is not { } path || !Path.IsPathRooted(path))
                {
                    return null;
                }

                SourceText text = previous.GetTextAsync().GetAwaiter().GetResult();
                var list = new JsonArray();
                foreach (TextChange change in after.GetDocument(id)!.GetTextChangesAsync(previous).GetAwaiter().GetResult())
                {
                    list.Add(new JsonObject { ["range"] = Positions.Range(text, change.Span), ["newText"] = change.NewText });
                }

                edits[new Uri(path).AbsoluteUri] = list;
            }
        }

        if (edits.Count == 0)
        {
            return null;
        }

        refused = !CdRules.AddsNone(before, CdRules.Errors(after.GetProject(document.Project.Id)!));
        return refused ? null : edits;
    }

    private static JsonObject Describe(SourceText text, Diagnostic diagnostic) => new()
    {
        ["range"] = Positions.Range(text, diagnostic.Location.SourceSpan),
        ["severity"] = diagnostic.Severity switch
        {
            DiagnosticSeverity.Error => ErrorSeverity,
            DiagnosticSeverity.Warning => WarningSeverity,
            DiagnosticSeverity.Info => InformationSeverity,
            _ => HintSeverity,
        },
        ["code"] = diagnostic.Id,
        ["source"] = "cdc",
        ["message"] = diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture),
    };
}
