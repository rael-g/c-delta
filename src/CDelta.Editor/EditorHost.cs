using System.Collections.Immutable;
using System.Composition.Hosting;
using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CodeRefactorings;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Host.Mef;

namespace CDelta.Editor;

/// <summary>The Roslyn services, code fixes, refactorings and analyzers every workspace of the program shares.</summary>
internal static class EditorHost
{
    private static readonly string[] _assemblies =
    [
        "Microsoft.CodeAnalysis.Workspaces",
        "Microsoft.CodeAnalysis.CSharp.Workspaces",
        "Microsoft.CodeAnalysis.Features",
        "Microsoft.CodeAnalysis.CSharp.Features",
    ];

    private static readonly Assembly[] _loaded = [.. _assemblies.Select(Assembly.Load)];
    private static readonly CompositionHost _container = new ContainerConfiguration().WithAssemblies(_loaded).CreateContainer();

    public static MefHostServices Services { get; } = MefHostServices.Create(_container);

    public static IReadOnlyList<CodeFixProvider> Fixes { get; } = [.. Create<CodeFixProvider>(), new ArrayFieldCopyFix(), new ParamsSpanFix()];

    public static IReadOnlyList<CodeRefactoringProvider> Refactorings { get; } = Create<CodeRefactoringProvider>();

    /// <summary>Roslyn's analyzers of C# that report a diagnostic some code fix handles.</summary>
    public static IReadOnlyList<DiagnosticAnalyzer> Analyzers { get; } = AnalyzersOf(_loaded);

    private static List<T> Create<T>()
    {
        var created = new List<T>();
        foreach (Lazy<T> export in _container.GetExports<Lazy<T>>())
        {
            try
            {
                created.Add(export.Value);
            }
            catch (Exception exception) when (exception is CompositionFailedException or TypeLoadException or MissingMethodException)
            {
                Console.Error.WriteLine($"{typeof(T).Name} skipped: {exception.Message}");
            }
        }

        return created;
    }

    private static ImmutableArray<DiagnosticAnalyzer> AnalyzersOf(IEnumerable<Assembly> assemblies)
    {
        HashSet<string> fixable = [.. Fixes.SelectMany(fix => fix.FixableDiagnosticIds)];
        ImmutableArray<DiagnosticAnalyzer>.Builder found = ImmutableArray.CreateBuilder<DiagnosticAnalyzer>();
        foreach (Type type in assemblies.SelectMany(assembly => assembly.GetTypes()))
        {
            if (type.IsAbstract || !type.IsSubclassOf(typeof(DiagnosticAnalyzer))
                || type.GetCustomAttribute<DiagnosticAnalyzerAttribute>() is not { Languages: var languages } || !languages.Contains(LanguageNames.CSharp))
            {
                continue;
            }

            try
            {
                var analyzer = (DiagnosticAnalyzer)Activator.CreateInstance(type, nonPublic: true)!;
                if (analyzer.SupportedDiagnostics.Any(descriptor => fixable.Contains(descriptor.Id)))
                {
                    found.Add(analyzer);
                }
            }
            catch (Exception exception) when (exception is MissingMethodException or TargetInvocationException or TypeLoadException)
            {
                Console.Error.WriteLine($"{type.Name} skipped: {exception.Message}");
            }
        }

        return found.ToImmutable();
    }
}
