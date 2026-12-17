using System.Reflection;
using CDelta.Frontend.CSharp;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Host.Mef;
using Microsoft.CodeAnalysis.Text;

namespace CDelta.Editor;

/// <summary>A Roslyn workspace holding a package and the packages it sees, as the build binds them.</summary>
internal sealed class EditorWorkspace
{
    private static readonly string[] _hostAssemblies =
    [
        "Microsoft.CodeAnalysis.Workspaces",
        "Microsoft.CodeAnalysis.CSharp.Workspaces",
        "Microsoft.CodeAnalysis.Features",
        "Microsoft.CodeAnalysis.CSharp.Features",
    ];

    private static readonly MefHostServices _host = MefHostServices.Create(_hostAssemblies.Select(Assembly.Load));

    private const string DocumentationExtension = ".xml";

    private readonly AdhocWorkspace _workspace = new(_host);
    private readonly Dictionary<string, DocumentId> _documents = new(StringComparer.Ordinal);
    private string _shape = string.Empty;
    private ProjectId? _main;

    /// <summary>Makes the workspace hold exactly these inputs, keeping what did not change.</summary>
    public void Update(BindingInputs inputs)
    {
        string shape = ShapeOf(inputs);
        if (shape != _shape)
        {
            Rebuild(inputs);
            _shape = shape;
            return;
        }

        Solution solution = _workspace.CurrentSolution;
        foreach (SourceInput source in inputs.Dependencies.SelectMany(package => package.Sources).Concat(inputs.Sources))
        {
            if (_documents.TryGetValue(source.FullPath, out DocumentId? id) && solution.GetDocument(id) is { } document
                && document.GetTextAsync().GetAwaiter().GetResult().ToString() != source.Text)
            {
                solution = solution.WithDocumentText(id, SourceText.From(source.Text));
            }
        }

        _workspace.TryApplyChanges(solution);
    }

    /// <summary>The document of a file of the package being edited, or null.</summary>
    public Document? Find(string path) =>
        _main is not null && _documents.TryGetValue(path, out DocumentId? id) && id.ProjectId == _main
            ? _workspace.CurrentSolution.GetDocument(id)
            : null;

    private static MetadataReference Corelib(string assembly)
    {
        string documentation = Path.ChangeExtension(assembly, DocumentationExtension);
        return MetadataReference.CreateFromFile(
            assembly,
            documentation: File.Exists(documentation) ? XmlDocumentationProvider.CreateFromFile(documentation) : null);
    }

    private static string ShapeOf(BindingInputs inputs) =>
        string.Join(
            '\0',
            [
                inputs.Corelib,
                inputs.Package,
                .. inputs.Symbols,
                .. inputs.Dependencies.SelectMany(package => (string[])[package.Name, .. package.References, .. package.Sources.Select(source => source.FullPath)]),
                .. inputs.Sources.Select(source => source.FullPath),
            ]);

    private void Rebuild(BindingInputs inputs)
    {
        _workspace.ClearSolution();
        _documents.Clear();
        MetadataReference corelib = Corelib(inputs.Corelib);
        CSharpParseOptions parse = CompilationFactory.ParseOptions(inputs.Symbols);
        CSharpCompilationOptions options = CompilationFactory.CompilationOptions(OutputKind.DynamicallyLinkedLibrary);
        var projects = new Dictionary<string, ProjectId>(StringComparer.Ordinal);
        Solution solution = _workspace.CurrentSolution;
        foreach (SourcePackage package in inputs.Dependencies)
        {
            var id = ProjectId.CreateNewId(package.Name);
            projects.Add(package.Name, id);
            solution = Add(solution, id, package.Name, package.Sources, package.References.Select(name => projects[name]), corelib, parse, options);
        }

        _main = ProjectId.CreateNewId(inputs.Package);
        solution = Add(solution, _main, inputs.Package, inputs.Sources, inputs.Dependencies.Select(package => projects[package.Name]), corelib, parse, options);
        _workspace.TryApplyChanges(solution);
    }

    private Solution Add(
        Solution solution,
        ProjectId id,
        string name,
        IEnumerable<SourceInput> sources,
        IEnumerable<ProjectId> references,
        MetadataReference corelib,
        CSharpParseOptions parse,
        CSharpCompilationOptions options)
    {
        solution = solution.AddProject(ProjectInfo.Create(id, VersionStamp.Create(), name, name, LanguageNames.CSharp, compilationOptions: options, parseOptions: parse)
            .WithMetadataReferences([corelib])
            .WithProjectReferences(references.Select(reference => new ProjectReference(reference))));
        solution = solution.AddDocument(DocumentId.CreateNewId(id), CompilationFactory.GlobalUsingsPath, SourceText.From(CompilationFactory.GlobalUsings), filePath: CompilationFactory.GlobalUsingsPath);
        foreach (SourceInput source in sources)
        {
            var document = DocumentId.CreateNewId(id);
            _documents[source.FullPath] = document;
            solution = solution.AddDocument(document, Path.GetFileName(source.FullPath), SourceText.From(source.Text), filePath: source.FullPath);
        }

        return solution;
    }
}
