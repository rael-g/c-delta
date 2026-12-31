using CDelta.Frontend.CSharp.Rules;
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
            .Where(type => SymbolEqualityComparer.Default.Equals(type.ContainingAssembly, _compilation.Assembly) && type.Locations.Any(location => location.IsInSource && location.SourceTree!.FilePath != HandledMembers.Path))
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
            var inTree = new List<(int Position, Reference Reference)>();
            foreach (SyntaxNode node in tree.GetRoot().DescendantNodes())
            {
                switch (node)
                {
                    case IdentifierNameSyntax { IsVar: true }:
                        break;
                    case SimpleNameSyntax name when Matches(model.GetSymbolInfo(name).Symbol, target):
                        Add(inTree, model, name, name.GetLocation(), target is INamedTypeSymbol ? RoleOf(name) : ReferenceRole.Other);
                        break;
                    case BaseTypeDeclarationSyntax declaration when target is INamedTypeSymbol && SymbolEqualityComparer.Default.Equals(model.GetDeclaredSymbol(declaration), target):
                        Add(inTree, model, declaration, declaration.Identifier.GetLocation(), ReferenceRole.Declaration);
                        break;
                    case InvocationExpressionSyntax invocation when target is INamedTypeSymbol && InfersTypeArgument(model, invocation, target):
                        Add(inTree, model, invocation, NameOf(invocation.Expression).GetLocation(), ReferenceRole.TypeArgument);
                        break;
                }
            }

            found.AddRange(inTree.OrderBy(entry => entry.Position).Select(entry => entry.Reference));
        }

        return found.ToImmutable();
    }

    private void Add(List<(int Position, Reference Reference)> found, SemanticModel model, SyntaxNode at, Location location, ReferenceRole role)
    {
        BaseTypeDeclarationSyntax? holder = at as BaseTypeDeclarationSyntax ?? at.Ancestors().OfType<BaseTypeDeclarationSyntax>().FirstOrDefault();
        if (holder is not null && model.GetDeclaredSymbol(holder) is { } within && _declarations.TryGetValue(within, out TypeId type))
        {
            found.Add((location.SourceSpan.Start, new Reference(type, SpanOf(location), role)));
        }
    }

    private static bool Matches(ISymbol? used, ISymbol target)
    {
        if (used is IMethodSymbol { ReducedFrom: { } extended })
        {
            used = extended;
        }

        return SymbolEqualityComparer.Default.Equals(used?.OriginalDefinition, target);
    }

    private static SimpleNameSyntax NameOf(ExpressionSyntax callee) => callee switch
    {
        MemberAccessExpressionSyntax access => access.Name,
        MemberBindingExpressionSyntax binding => binding.Name,
        SimpleNameSyntax simple => simple,
        _ => throw new UnsupportedConstructException("a call through this expression has no name", callee.GetLocation()),
    };

    private static bool InfersTypeArgument(SemanticModel model, InvocationExpressionSyntax invocation, ISymbol target)
    {
        if (model.GetSymbolInfo(invocation).Symbol is not IMethodSymbol { IsGenericMethod: true } method
            || invocation.Expression is not (MemberAccessExpressionSyntax or MemberBindingExpressionSyntax or SimpleNameSyntax)
            || NameOf(invocation.Expression) is GenericNameSyntax)
        {
            return false;
        }

        return method.TypeArguments.Any(argument => Mentions(argument, target));
    }

    private static bool Mentions(ITypeSymbol type, ISymbol target) =>
        SymbolEqualityComparer.Default.Equals(type.OriginalDefinition, target)
        || type switch
        {
            INamedTypeSymbol named => named.TypeArguments.Any(argument => Mentions(argument, target)),
            IArrayTypeSymbol array => Mentions(array.ElementType, target),
            IPointerTypeSymbol pointer => Mentions(pointer.PointedAtType, target),
            _ => false,
        };

    private static ReferenceRole RoleOf(SimpleNameSyntax name)
    {
        SyntaxNode node = name;
        while (node.Parent is { } parent && IsPartOfTypeSyntax(parent, node))
        {
            node = parent;
        }

        return node.Parent switch
        {
            TypeArgumentListSyntax => ReferenceRole.TypeArgument,
            ObjectCreationExpressionSyntax creation when creation.Type == node => ReferenceRole.Creation,
            ParameterSyntax parameter when parameter.Type == node => ReferenceRole.ParameterType,
            VariableDeclarationSyntax { Parent: FieldDeclarationSyntax or EventFieldDeclarationSyntax } declaration when declaration.Type == node => ReferenceRole.FieldType,
            VariableDeclarationSyntax declaration when declaration.Type == node => ReferenceRole.LocalType,
            DeclarationExpressionSyntax declaration when declaration.Type == node => ReferenceRole.LocalType,
            ForEachStatementSyntax loop when loop.Type == node => ReferenceRole.LocalType,
            PropertyDeclarationSyntax property when property.Type == node => ReferenceRole.FieldType,
            IndexerDeclarationSyntax indexer when indexer.Type == node => ReferenceRole.ReturnType,
            MethodDeclarationSyntax method when method.ReturnType == node => ReferenceRole.ReturnType,
            LocalFunctionStatementSyntax local when local.ReturnType == node => ReferenceRole.ReturnType,
            DelegateDeclarationSyntax declaration when declaration.ReturnType == node => ReferenceRole.ReturnType,
            OperatorDeclarationSyntax declaration when declaration.ReturnType == node => ReferenceRole.ReturnType,
            ConversionOperatorDeclarationSyntax declaration when declaration.Type == node => ReferenceRole.ReturnType,
            _ => ReferenceRole.Other,
        };
    }

    private static bool IsPartOfTypeSyntax(SyntaxNode parent, SyntaxNode node) => parent switch
    {
        QualifiedNameSyntax qualified => qualified.Right == node,
        AliasQualifiedNameSyntax alias => alias.Name == node,
        NullableTypeSyntax or PointerTypeSyntax or RefTypeSyntax or ScopedTypeSyntax => true,
        ArrayTypeSyntax array => array.ElementType == node,
        _ => false,
    };
}
