using System.Collections.Immutable;
using CDelta.Ir;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CDelta.Frontend.CSharp;

public sealed partial class CSharpFrontend
{
    private const string HookType = "CDelta.CompilationHookAttribute";
    private const string HookAttribute = "cdelta.CompilationHook";

    private readonly Dictionary<ISymbol, TypeId> _declarations = new(SymbolEqualityComparer.Default);

    /// <summary>Whether the package declares or references a compilation hook that writes sources.</summary>
    public bool HasGeneratingHooks => HookCandidates().Any(Generates);

    /// <summary>
    /// Declares the compilation hooks and every type of the package, and returns false when there is no
    /// hook. With <paramref name="view"/>, a binding with errors is accepted: a type it could not resolve
    /// is unknown and a function with errors has no body.
    /// </summary>
    public bool DeclareHooks(bool view)
    {
        List<IMethodSymbol> hooks = [.. HookCandidates().Where(hook => !view || Generates(hook))];
        if (hooks.Count == 0)
        {
            return false;
        }

        _types.HookView = view;
        foreach (INamedTypeSymbol type in TypesOfAssembly()
            .Where(type => SymbolEqualityComparer.Default.Equals(type.ContainingAssembly, _compilation.Assembly) && type.Locations.Any(location => location.IsInSource))
            .OrderBy(type => type.Locations[0].SourceTree!.FilePath, StringComparer.Ordinal)
            .ThenBy(type => type.Locations[0].SourceSpan.Start))
        {
            Tolerating(view, type.Locations[0], () => _declarations[type] = _types.DeclarationOf(type));
        }

        foreach (IMethodSymbol hook in hooks)
        {
            Tolerating(view, hook.Locations[0], () => Declare(hook, [HookAttribute]));
        }

        return true;
    }

    public bool HasErrors(FunctionId function) =>
        _types.HookView && function.Index < _symbols.Count && _symbols[function.Index] is { } symbol
        && symbol.DeclaringSyntaxReferences.Any(reference => reference.GetSyntax() is { } syntax
            && HasReportedError(ModelOf(syntax.SyntaxTree), syntax.Span));

    private static bool HasReportedError(SemanticModel model, Microsoft.CodeAnalysis.Text.TextSpan span) =>
        model.GetDiagnostics(span).Any(item => item.Severity == DiagnosticSeverity.Error && StoredArrayDiagnostics.Reports((CSharpCompilation)model.Compilation, item));

    public ImmutableArray<Reference> References(StructId structure) => ReferencesTo(Declared(type => type == Builder.StructType(structure)));

    public ImmutableArray<Reference> References(EnumId enumeration) => ReferencesTo(Declared(type => type == Builder.EnumType(enumeration)));

    public ImmutableArray<Reference> References(UnionId union) => ReferencesTo(Declared(type => type == Builder.UnionType(union)));

    public ImmutableArray<Reference> References(InterfaceId contract) => ReferencesTo(Declared(type => type == Builder.InterfaceType(contract, [])));

    public ImmutableArray<Reference> References(FunctionId function) =>
        ReferencesTo(function.Index < _symbols.Count ? _symbols[function.Index] : null);

    /// <summary>
    /// The calls that lead from a hook to a declaration of one of the generated sources, or null when no
    /// hook that writes sources reaches one.
    /// </summary>
    public IReadOnlyList<(SourceSpan Hook, IReadOnlyList<SourceSpan> Calls)> HooksReaching(IReadOnlySet<string> generated)
    {
        var found = new List<(SourceSpan Hook, IReadOnlyList<SourceSpan> Calls)>();
        foreach (IMethodSymbol hook in HookCandidates().Where(hook => Generates(hook) && SymbolEqualityComparer.Default.Equals(hook.ContainingAssembly, _compilation.Assembly)))
        {
            var visited = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
            if (Reaching(hook, generated, visited) is { } calls)
            {
                found.Add((SpanOf(hook.Locations[0]), calls));
            }
        }

        return found;
    }

    private List<SourceSpan>? Reaching(ISymbol method, IReadOnlySet<string> generated, HashSet<ISymbol> visited)
    {
        if (!visited.Add(method))
        {
            return null;
        }

        foreach (SyntaxNode syntax in method.DeclaringSyntaxReferences.Select(reference => reference.GetSyntax()))
        {
            SemanticModel model = ModelOf(syntax.SyntaxTree);
            foreach (SimpleNameSyntax name in syntax.DescendantNodes().OfType<SimpleNameSyntax>())
            {
                if (model.GetSymbolInfo(name).Symbol?.OriginalDefinition is not { } used)
                {
                    continue;
                }

                if (used.Locations.Any(location => location.IsInSource && generated.Contains(location.SourceTree!.FilePath)))
                {
                    return [SpanOf(name.GetLocation())];
                }

                if (used is IMethodSymbol called && Reaching(called, generated, visited) is { } deeper)
                {
                    return [SpanOf(name.GetLocation()), .. deeper];
                }
            }
        }

        return null;
    }

    private static void Tolerating(bool view, Location location, Action declare)
    {
        try
        {
            declare();
        }
        catch (Exception exception) when (view && exception is UnsupportedConstructException or InvalidCastException or ArgumentException)
        {
        }
        catch (UnsupportedConstructException exception)
        {
            throw new UnsupportedConstructException(exception.Message, exception.SourceLocation ?? location);
        }
    }

    private IEnumerable<IMethodSymbol> HookCandidates() =>
        MethodsOfAssembly()
            .Where(method => method.GetAttributes().Any(attribute => attribute.AttributeClass?.ToDisplayString() == HookType))
            .OrderBy(KeyFor, StringComparer.Ordinal);

    private static bool Generates(IMethodSymbol hook) => hook.Parameters.Any(parameter => parameter.Type.ToDisplayString() == "CDelta.SourceOutput");

    private ISymbol? Declared(Func<TypeId, bool> matches) => _declarations.FirstOrDefault(entry => matches(entry.Value)).Key;

    private ImmutableArray<Reference> ReferencesTo(ISymbol? target)
    {
        if (target is null)
        {
            return [];
        }

        ImmutableArray<Reference>.Builder found = ImmutableArray.CreateBuilder<Reference>();
        foreach (SyntaxTree tree in _compilation.SyntaxTrees.Where(tree => _sourceIds.ContainsKey(tree.FilePath)).OrderBy(tree => _sourceIds[tree.FilePath].Index))
        {
            SemanticModel model = ModelOf(tree);
            foreach (SimpleNameSyntax name in tree.GetRoot().DescendantNodes().OfType<SimpleNameSyntax>().Where(name => name is not IdentifierNameSyntax { IsVar: true }))
            {
                ISymbol? used = model.GetSymbolInfo(name).Symbol;
                if (used is IMethodSymbol { ReducedFrom: { } extended })
                {
                    used = extended;
                }

                if (!SymbolEqualityComparer.Default.Equals(used?.OriginalDefinition, target))
                {
                    continue;
                }

                if (name.Ancestors().OfType<BaseTypeDeclarationSyntax>().FirstOrDefault() is { } holder
                    && model.GetDeclaredSymbol(holder) is { } within && _declarations.TryGetValue(within, out TypeId type))
                {
                    found.Add(new Reference(type, SpanOf(name.GetLocation())));
                }
            }
        }

        return found.ToImmutable();
    }
}
