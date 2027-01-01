using System.Text;
using CDelta.Diagnostics;
using CDelta.Frontend.CSharp;
using CDelta.Projection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace CDelta.Driver;

/// <summary>Writes the C functions of the exports a package declares with the projected signature (D375).</summary>
internal static class ExportBridges
{
    private const string ExportType = "CDelta.ExportAttribute";
    private const string WeakType = "CDelta.WeakAttribute";
    private const string SectionType = "CDelta.SectionAttribute";
    private const string ProbeName = "cdelta-signatures";
    private const string Indent = "    ";

    private sealed record Bridge(ExportTemplates Set, ExportTemplate Template, IMethodSymbol Method);

    /// <summary>Adds the bridge sources to <paramref name="sources"/> and records, per C name, what the projection
    /// says about an export that is neither raw nor projected.</summary>
    public static void Add(
        List<SourceInput> sources,
        IReadOnlyList<ExportTemplates> templates,
        string directory,
        string corelib,
        string package,
        IReadOnlyList<string> symbols,
        IReadOnlyList<SourcePackage> dependencies,
        IDictionary<(string Package, string Name), string> notes)
    {
        foreach (ExportTemplates set in templates)
        {
            File.Delete(Path.Combine(directory, set.Namespace + GeneratedFiles.ExportsSuffix));
        }

        if (templates.Count == 0 || !sources.Any(source => source.Text.Contains("Export", StringComparison.Ordinal)))
        {
            return;
        }

        List<SourceInput> probed = [.. sources, .. templates.Select((set, index) => Probe(set, Path.Combine(directory, ProbeName + index + SourceFiles.Extension)))];
        CSharpCompilation compilation = new CSharpProject(probed, corelib, package, symbols, [], dependencies).Compilation;
        var bridges = new List<Bridge>();
        foreach (IGrouping<string, IMethodSymbol> exported in Exports(compilation.Assembly.GlobalNamespace).GroupBy(ExportName, StringComparer.Ordinal))
        {
            (ExportTemplates Set, ExportTemplate Template)? found = templates
                .SelectMany(set => set.Functions.Where(item => item.Name == exported.Key).Select(item => (set, item)))
                .OrderBy(pair => pair.item.Refusal.Length > 0)
                .Select(pair => ((ExportTemplates, ExportTemplate)?)pair)
                .FirstOrDefault();
            List<IMethodSymbol> strong = [.. exported.Where(method => !Has(method, WeakType))];
            List<IMethodSymbol> chosen = strong.Count > 0 ? strong : [.. exported];
            if (found is not ({ } set, { } template) || chosen.Count != 1)
            {
                continue;
            }

            IMethodSymbol method = chosen[0];
            (string Package, string Name) key = (package, exported.Key);
            if (template.Refusal.Length > 0)
            {
                notes[key] = "it has no projection: " + template.Refusal;
            }
            else if (!Matches(method, Signature(compilation, set, ExportTemplates.Raw + template.Name)))
            {
                if (!Matches(method, Signature(compilation, set, ExportTemplates.Projected + template.Name)))
                {
                    notes[key] = "its projection is " + template.Signature;
                }
                else if (!Reachable(method))
                {
                    notes[key] = "it has no projection: " + method.ToDisplayString() + " is private to its class";
                }
                else
                {
                    bridges.Add(new Bridge(set, template, method));
                }
            }
        }

        foreach (IGrouping<ExportTemplates, Bridge> file in bridges.GroupBy(bridge => bridge.Set))
        {
            string name = file.Key.Namespace + GeneratedFiles.ExportsSuffix;
            string path = Path.Combine(directory, name);
            string text = Written(file.Key, file.OrderBy(bridge => bridge.Template.Name, StringComparer.Ordinal));
            Directory.CreateDirectory(directory);
            File.WriteAllText(path, text);
            sources.Add(new SourceInput(path, name, text));
        }
    }

    private static SourceInput Probe(ExportTemplates set, string path)
    {
        var text = new StringBuilder(set.Header);
        text.Append("\nnamespace ").Append(set.Namespace).Append("\n{\n");
        text.Append(Indent).Append("internal static unsafe class ").Append(set.SignaturesClass).Append('\n').Append(Indent).Append("{\n");
        foreach (ExportTemplate item in set.Functions.Where(item => item.Refusal.Length == 0))
        {
            text.Append(Indent).Append(Indent).Append("internal delegate ").Append(item.Projected).Append(";\n");
            text.Append(Indent).Append(Indent).Append("internal delegate ").Append(item.Raw).Append(";\n");
        }

        text.Append(Indent).Append("}\n}\n");
        return new SourceInput(path, Path.GetFileName(path), text.ToString());
    }

    private static string Written(ExportTemplates set, IEnumerable<Bridge> bridges)
    {
        var text = new StringBuilder(set.Header);
        text.Append("\nnamespace ").Append(set.Namespace).Append("\n{\n");
        text.Append(Indent).Append("internal static unsafe class ").Append(set.ExportsClass).Append('\n').Append(Indent).Append("{\n");
        bool first = true;
        foreach (Bridge bridge in bridges)
        {
            if (!first)
            {
                text.Append('\n');
            }

            first = false;
            text.Append(Indent).Append(Indent).Append("[Export(").Append(Literal(bridge.Template.Name)).Append(")]\n");
            if (Has(bridge.Method, WeakType))
            {
                text.Append(Indent).Append(Indent).Append("[Weak]\n");
            }

            if (Attribute(bridge.Method, SectionType) is { ConstructorArguments: [{ Value: string section }] })
            {
                text.Append(Indent).Append(Indent).Append("[Section(").Append(Literal(section)).Append(")]\n");
            }

            string target = bridge.Method.ContainingType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) + "." + Escaped(bridge.Method.Name);
            foreach (string line in bridge.Template.Method)
            {
                text.Append(line.Replace(ExportTemplates.Target, target, StringComparison.Ordinal)).Append('\n');
            }
        }

        text.Append(Indent).Append("}\n}\n");
        return text.ToString();
    }

    private static string Literal(string value) => SymbolDisplay.FormatLiteral(value, true);

    private static string Escaped(string name) => SyntaxFacts.GetKeywordKind(name) == SyntaxKind.None ? name : "@" + name;

    private static IEnumerable<IMethodSymbol> Exports(INamespaceOrTypeSymbol scope) =>
        scope.GetMembers().SelectMany(member => member switch
        {
            INamespaceOrTypeSymbol nested => Exports(nested),
            IMethodSymbol { IsStatic: true, IsGenericMethod: false, MethodKind: MethodKind.Ordinary } method when Has(method, ExportType) => [method],
            _ => [],
        });

    private static AttributeData? Attribute(ISymbol symbol, string type) =>
        symbol.GetAttributes().FirstOrDefault(attribute => attribute.AttributeClass?.ToDisplayString() == type);

    private static bool Has(ISymbol symbol, string type) => Attribute(symbol, type) is not null;

    private static string ExportName(IMethodSymbol method) =>
        Attribute(method, ExportType) is { ConstructorArguments: [{ Value: string name }] } ? name : method.Name;

    private static IMethodSymbol? Signature(CSharpCompilation compilation, ExportTemplates set, string name) =>
        compilation.Assembly.GetTypeByMetadataName(set.Namespace + "." + set.SignaturesClass + "+" + name)?.DelegateInvokeMethod;

    private static bool Matches(IMethodSymbol method, IMethodSymbol? signature) =>
        signature is not null
        && method.RefKind == signature.RefKind
        && Same(method.ReturnType, signature.ReturnType)
        && method.Parameters.Length == signature.Parameters.Length
        && method.Parameters.Zip(signature.Parameters).All(pair => pair.First.RefKind == pair.Second.RefKind && Same(pair.First.Type, pair.Second.Type));

    private static bool Same(ITypeSymbol left, ITypeSymbol right) =>
        left.TypeKind != TypeKind.Error && SymbolEqualityComparer.Default.Equals(left, right);

    private static bool Reachable(ISymbol symbol)
    {
        for (ISymbol? current = symbol; current is IMethodSymbol or INamedTypeSymbol; current = current.ContainingType)
        {
            if (current.DeclaredAccessibility is Accessibility.Private or Accessibility.Protected or Accessibility.ProtectedAndInternal)
            {
                return false;
            }
        }

        return true;
    }
}
