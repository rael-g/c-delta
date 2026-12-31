using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CDelta.Frontend.CSharp;

internal sealed class PrimaryConstructors(Func<SyntaxTree, SemanticModel> modelOf)
{
    public const string FieldPrefix = "primary_";

    private readonly Dictionary<INamedTypeSymbol, ImmutableArray<IParameterSymbol>> _captured = new(SymbolEqualityComparer.Default);

    public static bool IsPrimary(IMethodSymbol method) =>
        method is { MethodKind: MethodKind.Constructor, IsStatic: false }
        && method.DeclaringSyntaxReferences is [{ } reference, ..]
        && reference.GetSyntax() is TypeDeclarationSyntax;

    public static IMethodSymbol? Of(INamedTypeSymbol type) =>
        type.InstanceConstructors.FirstOrDefault(IsPrimary);

    public ImmutableArray<IParameterSymbol> Captured(INamedTypeSymbol type)
    {
        type = type.OriginalDefinition;
        if (_captured.TryGetValue(type, out ImmutableArray<IParameterSymbol> known))
        {
            return known;
        }

        ImmutableArray<IParameterSymbol> result = Scan(type);
        _captured.Add(type, result);
        return result;
    }

    public int IndexOf(INamedTypeSymbol type, IParameterSymbol parameter)
    {
        ImmutableArray<IParameterSymbol> captured = Captured(type);
        for (int i = 0; i < captured.Length; i++)
        {
            if (SymbolEqualityComparer.Default.Equals(captured[i], parameter.OriginalDefinition))
            {
                return i;
            }
        }

        return -1;
    }

    private ImmutableArray<IParameterSymbol> Scan(INamedTypeSymbol type)
    {
        if (Of(type) is not { } constructor)
        {
            return [];
        }

        var used = new HashSet<IParameterSymbol>(SymbolEqualityComparer.Default);
        foreach (SyntaxReference reference in type.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax() is not TypeDeclarationSyntax declaration)
            {
                continue;
            }

            SemanticModel model = modelOf(declaration.SyntaxTree);
            foreach (MemberDeclarationSyntax member in declaration.Members)
            {
                foreach (IdentifierNameSyntax name in member.DescendantNodes().OfType<IdentifierNameSyntax>())
                {
                    if (!InInstanceInitializer(name, member)
                        && model.GetSymbolInfo(name).Symbol is IParameterSymbol parameter
                        && SymbolEqualityComparer.Default.Equals(parameter.ContainingSymbol, constructor))
                    {
                        used.Add(parameter);
                    }
                }
            }
        }

        return [.. constructor.Parameters.Where(used.Contains)];
    }

    private static bool InInstanceInitializer(SyntaxNode name, MemberDeclarationSyntax member) => member switch
    {
        FieldDeclarationSyntax => name.AncestorsAndSelf().TakeWhile(node => node != member).OfType<EqualsValueClauseSyntax>().Any(),
        PropertyDeclarationSyntax { Initializer: { } initializer } => initializer.Span.Contains(name.Span),
        _ => false,
    };
}
