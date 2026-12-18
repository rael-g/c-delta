using CDelta.Frontend.CSharp;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Formatting;
using Microsoft.CodeAnalysis.Text;

namespace CDelta.Editor;

/// <summary>Roslyn's formatter with the options of the <c>.editorconfig</c> files of the file's directories.</summary>
internal static class SourceFormatter
{
    private const string ProjectName = "Format";

    /// <summary>The changes that format the spans of the text, or the whole text when there are none.</summary>
    public static IReadOnlyList<TextChange> Changes(string path, string text, IReadOnlyList<TextSpan>? spans = null)
    {
        using var workspace = new AdhocWorkspace(EditorHost.Services);
        var projectId = ProjectId.CreateNewId(ProjectName);
        var documentId = DocumentId.CreateNewId(projectId);
        ProjectInfo project = ProjectInfo.Create(
                projectId,
                VersionStamp.Create(),
                ProjectName,
                ProjectName,
                LanguageNames.CSharp,
                parseOptions: CompilationFactory.ParseOptions([]))
            .WithAnalyzerConfigDocuments([ConfigDocument(projectId, EditorConfigs.Synthesize([path]))]);
        Solution solution = workspace.AddProject(project).Solution.AddDocument(documentId, Path.GetFileName(path), SourceText.From(text), filePath: path);
        Document document = solution.GetDocument(documentId)!;
        SourceText original = document.GetTextAsync().GetAwaiter().GetResult();
        Document formatted = Formatter.FormatAsync(document, spans ?? [new TextSpan(0, original.Length)]).GetAwaiter().GetResult();
        return [.. formatted.GetTextChangesAsync(document).GetAwaiter().GetResult()];
    }

    /// <summary>The text after the changes that format the whole of it.</summary>
    public static string Format(string path, string text) =>
        SourceText.From(text).WithChanges(Changes(path, text)).ToString();

    internal static DocumentInfo ConfigDocument(ProjectId project, (string Path, string Text) config) =>
        DocumentInfo.Create(
            DocumentId.CreateNewId(project),
            Path.GetFileName(config.Path),
            filePath: config.Path,
            loader: TextLoader.From(TextAndVersion.Create(SourceText.From(config.Text), VersionStamp.Create(), config.Path)));
}
