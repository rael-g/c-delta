using CDelta.Frontend.CSharp.Rules;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace CDelta.Frontend.CSharp;

public static class CompilationFactory
{
    public const string GlobalUsingsPath = "<global-usings>";
    private static readonly string[] _promoted = ["CS0168", "CS0219", "CS0162", "CS8321", "CS8500"];
    private static readonly string[] _suppressed = ["CS0626", "CS8524", "CS8509", "CS0660", "CS0661"];

    public const string GlobalUsings = """
        global using System;
        global using System.Runtime.CompilerServices;
        global using System.Runtime.InteropServices;
        global using CDelta;
        global using static CDelta.Intrinsics;
        global using Void = CDelta.Void;
        """;

    public static CSharpCompilation Create(
        IReadOnlyList<SourceInput> sources,
        MetadataReference corelib,
        string assemblyName,
        IReadOnlyList<string> preprocessorSymbols,
        IEnumerable<CSharpCompilation> dependencies)
    {
        CSharpParseOptions parse = ParseOptions(preprocessorSymbols);
        var trees = new List<SyntaxTree> { CSharpSyntaxTree.ParseText(GlobalUsings, parse, GlobalUsingsPath) };
        foreach (SourceInput source in sources)
        {
            trees.Add(Parse(source, parse));
        }

        return HandledMembers.Declare(
            CSharpCompilation.Create(assemblyName, trees, [corelib, .. dependencies.Select(dependency => dependency.ToMetadataReference())], CompilationOptions(KindOf(trees))),
            parse);
    }

    /// <summary>The parse options every CΔ source is parsed with.</summary>
    public static CSharpParseOptions ParseOptions(IReadOnlyList<string> preprocessorSymbols) =>
        new(LanguageVersion.CSharp14, DocumentationMode.Parse, preprocessorSymbols: preprocessorSymbols);

    /// <summary>The compilation options every CΔ package is bound with.</summary>
    public static CSharpCompilationOptions CompilationOptions(OutputKind kind) =>
        new CSharpCompilationOptions(kind)
            .WithAllowUnsafe(true)
            .WithOverflowChecks(false)
            .WithNullableContextOptions(NullableContextOptions.Disable)
            .WithDeterministic(true)
            .WithSpecificDiagnosticOptions(DiagnosticOptions())
            .WithSyntaxTreeOptionsProvider(new EditorConfigOptions().Severities);

    internal static CSharpCompilation Replace(CSharpCompilation compilation, SourceInput source)
    {
        var parse = (CSharpParseOptions)compilation.SyntaxTrees[0].Options;
        SyntaxTree tree = Parse(source, parse);
        CSharpCompilation changed = compilation.SyntaxTrees.FirstOrDefault(existing => existing.FilePath == source.FullPath) is { } previous
            ? compilation.ReplaceSyntaxTree(previous, tree)
            : compilation.AddSyntaxTrees(tree);
        return HandledMembers.Declare(changed.WithOptions(changed.Options.WithOutputKind(KindOf(changed.SyntaxTrees))), parse);
    }

    private static SyntaxTree Parse(SourceInput source, CSharpParseOptions options) => CSharpSyntaxTree.ParseText(source.Text, options, source.FullPath);

    private static OutputKind KindOf(IEnumerable<SyntaxTree> trees) =>
        HasTopLevelStatements(trees) ? OutputKind.ConsoleApplication : OutputKind.DynamicallyLinkedLibrary;

    private static bool HasTopLevelStatements(IEnumerable<SyntaxTree> trees) =>
        trees.Any(tree => tree.GetRoot().ChildNodes().Any(node => node is Microsoft.CodeAnalysis.CSharp.Syntax.GlobalStatementSyntax));

    private static Dictionary<string, ReportDiagnostic> DiagnosticOptions()
    {
        var options = new Dictionary<string, ReportDiagnostic>();
        foreach (string id in _promoted)
        {
            options[id] = ReportDiagnostic.Error;
        }

        foreach (string id in _suppressed)
        {
            options[id] = ReportDiagnostic.Suppress;
        }

        return options;
    }
}
