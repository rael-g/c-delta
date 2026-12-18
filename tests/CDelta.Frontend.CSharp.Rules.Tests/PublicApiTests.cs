using CDelta.Frontend.CSharp;
using CDelta.Tests;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace CDelta.Frontend.CSharp.Rules.Tests;

public sealed class PublicApiTests
{
    private const string BaselineFile = "PublicApi.txt";

    private static readonly SymbolDisplayFormat _declaration = new(
        globalNamespaceStyle: SymbolDisplayGlobalNamespaceStyle.Omitted,
        typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypesAndNamespaces,
        genericsOptions: SymbolDisplayGenericsOptions.IncludeTypeParameters | SymbolDisplayGenericsOptions.IncludeTypeConstraints | SymbolDisplayGenericsOptions.IncludeVariance,
        memberOptions: SymbolDisplayMemberOptions.IncludeAccessibility | SymbolDisplayMemberOptions.IncludeModifiers | SymbolDisplayMemberOptions.IncludeType
            | SymbolDisplayMemberOptions.IncludeRef | SymbolDisplayMemberOptions.IncludeContainingType | SymbolDisplayMemberOptions.IncludeParameters | SymbolDisplayMemberOptions.IncludeConstantValue,
        parameterOptions: SymbolDisplayParameterOptions.IncludeType | SymbolDisplayParameterOptions.IncludeName | SymbolDisplayParameterOptions.IncludeParamsRefOut
            | SymbolDisplayParameterOptions.IncludeDefaultValue | SymbolDisplayParameterOptions.IncludeExtensionThis,
        propertyStyle: SymbolDisplayPropertyStyle.ShowReadWriteDescriptor,
        kindOptions: SymbolDisplayKindOptions.IncludeTypeKeyword | SymbolDisplayKindOptions.IncludeMemberKeyword,
        delegateStyle: SymbolDisplayDelegateStyle.NameAndSignature,
        miscellaneousOptions: SymbolDisplayMiscellaneousOptions.UseSpecialTypes);

    [Fact]
    public void CorelibMatchesItsBaseline()
    {
        MetadataReference corelib = Corelib();
        CSharpCompilation compilation = CompilationFactory.Create([], corelib, "Baseline", [], []);
        Compare("corelib", (IAssemblySymbol)compilation.GetAssemblyOrModuleSymbol(corelib)!);
    }

    [Fact]
    public void StdMatchesItsBaseline()
    {
        string directory = Path.Combine(GoldenFile.RepositoryRoot(), "lib", "std");
        List<SourceInput> sources = [.. Directory.GetFiles(directory, "*" + SourceFiles.Extension, SearchOption.AllDirectories).Order(StringComparer.Ordinal)
            .Select(file => new SourceInput(file, Path.GetRelativePath(directory, file), File.ReadAllText(file)))];
        Compare("std", CompilationFactory.Create(sources, Corelib(), "CDelta.Std", [], []).Assembly);
    }

    private static MetadataReference Corelib() => MetadataReference.CreateFromFile(Path.Combine(AppContext.BaseDirectory, "CDelta.Corelib.dll"));

    private static void Compare(string library, IAssemblySymbol assembly)
    {
        var lines = new List<string>();
        Collect(assembly.GlobalNamespace, lines);
        lines.Sort(StringComparer.Ordinal);
        GoldenFile.AssertMatches(Path.Combine(GoldenFile.RepositoryRoot(), "lib", library, BaselineFile), string.Concat(lines.Select(line => line + "\n")));
    }

    private static string Modifiers(INamedTypeSymbol type) =>
        (type.IsStatic ? "static " : string.Empty)
        + (type.IsReadOnly && type.TypeKind == TypeKind.Struct ? "readonly " : string.Empty)
        + (type.IsRefLikeType ? "ref " : string.Empty)
        + (type.IsSealed && type.TypeKind == TypeKind.Class && !type.IsStatic ? "sealed " : string.Empty)
        + (type.IsAbstract && type.TypeKind == TypeKind.Class && !type.IsStatic ? "abstract " : string.Empty);

    private static void Collect(INamespaceOrTypeSymbol container, List<string> lines)
    {
        foreach (ISymbol member in container.GetMembers())
        {
            if (member is INamespaceSymbol space)
            {
                Collect(space, lines);
                continue;
            }

            if (member.DeclaredAccessibility is not (Accessibility.Public or Accessibility.Protected or Accessibility.ProtectedOrInternal)
                || member.IsImplicitlyDeclared
                || member is IMethodSymbol { AssociatedSymbol: not null })
            {
                continue;
            }

            if (member is INamedTypeSymbol type)
            {
                string bases = string.Join(", ", type.Interfaces.Select(contract => contract.ToDisplayString(_declaration)));
                lines.Add("public " + Modifiers(type) + type.ToDisplayString(_declaration) + (bases.Length > 0 ? " : " + bases : string.Empty));
                Collect(type, lines);
                continue;
            }

            lines.Add(member.ToDisplayString(_declaration));
        }
    }
}
