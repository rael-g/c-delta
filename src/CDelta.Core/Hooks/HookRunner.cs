using CDelta.Diagnostics;
using CDelta.Ir;

namespace CDelta.Core.Hooks;

public static class HookRunner
{
    public const string HookAttribute = "cdelta.CompilationHook";

    private const int GeneratingParameters = 3;
    private const int CheckingParameters = 2;

    public static bool Declares(Module module, HookKind kind) => Find(module, kind).Count > 0;

    public static IReadOnlyList<HookResult> Run(Module module, IBodyProvider provider, CoreOptions options, HookKind kind, IReadOnlyList<HookInput> inputs, HookCaching? caching, DiagnosticBag diagnostics)
    {
        var results = new List<HookResult>();
        IReadOnlyList<TypeId> types = TypesOf(module);
        foreach (FunctionId hook in Find(module, kind))
        {
            FunctionDecl declaration = module.Functions[hook.Index];
            if (!HasHookSignature(module, declaration))
            {
                SourceSpan at = declaration.Span;
                diagnostics.Add(DiagnosticCode.CD4019, new Location(at.IsNone ? module.Name : module.Sources[at.File.Index].FullPath, at.Line, at.Column));
                continue;
            }

            var found = new DiagnosticBag();
            var facts = new BuildFacts(options.Mode, options.Target, options.LinkLibC, options.IsTest, options.BuildOptions ?? new Dictionary<string, BuildOption>(), options.PackageRoot, options.DependencyRoots, null, options.FilesRead, options.Compiler, options.Identified);
            HookOutput? output = new Instantiator(module, provider, found, facts).RunHook(hook, types, inputs, caching);
            foreach (Diagnostic item in found.Items)
            {
                diagnostics.Add(item);
            }

            if (output is not null)
            {
                results.Add(new HookResult(module.Text(declaration.Key), DirectoryOf(module.Text(declaration.Name)), output.Sources, [.. output.Diagnostics.Select(item => Located(module, item))]));
            }
        }

        return results;
    }

    private static HookDiagnostic Located(Module module, HookDiagnostic diagnostic) =>
        module.Sources.FirstOrDefault(source => source.DisplayPath == diagnostic.Path) is { FullPath: { } full }
            ? diagnostic with { Path = full }
            : diagnostic;

    private static string DirectoryOf(string name)
    {
        int parameters = name.IndexOf('(', StringComparison.Ordinal);
        return parameters < 0 ? name : name[..parameters];
    }

    private static List<FunctionId> Find(Module module, HookKind kind)
    {
        var hooks = new List<FunctionId>();
        foreach (FunctionId id in IrPrinter.OrderedFunctions(module))
        {
            FunctionDecl declaration = module.Functions[id.Index];
            if (RootsPass.HasAttribute(module, declaration, HookAttribute) && Generates(module, declaration) == (kind == HookKind.Generate))
            {
                hooks.Add(id);
            }
        }

        return hooks;
    }

    private static bool Generates(Module module, FunctionDecl declaration) =>
        Enumerable.Range(declaration.Params.Start, declaration.Params.Count).Any(index => Is(module, module.Params[index].Type, IrTyper.SourceOutputKey));

    private static bool HasHookSignature(Module module, FunctionDecl declaration)
    {
        string[] expected = Generates(module, declaration)
            ? [IrTyper.CompilationKey, IrTyper.SourceOutputKey, IrTyper.DiagnosticOutputKey]
            : [IrTyper.CompilationKey, IrTyper.DiagnosticOutputKey];
        if (declaration.TypeParams.Count > 0 || module.Types[declaration.Return.Index].Kind != TypeKind.Void
            || declaration.Params.Count is not (GeneratingParameters or CheckingParameters) || declaration.Params.Count != expected.Length)
        {
            return false;
        }

        return Enumerable.Range(0, expected.Length).All(i => module.Params[declaration.Params.Start + i] is { Mode: ParamMode.Value } parameter && Is(module, parameter.Type, expected[i]));
    }

    private static bool Is(Module module, TypeId type, string key) =>
        module.Types[type.Index] is { Kind: TypeKind.Struct } node && module.Text(module.Structs[node.A].Key) == key;

    private static List<TypeId> TypesOf(Module module)
    {
        var builder = new ModuleBuilder(module);
        var declared = new List<(SourceSpan Span, TypeId Type)>();
        for (int i = 0; i < module.Structs.Count; i++)
        {
            StructDecl item = module.Structs[i];
            if (IsListed(module, item.Key, item.Span) && item.Origin.Kind == OriginKind.Source)
            {
                declared.Add((item.Span, builder.StructType(new StructId(i))));
            }
        }

        for (int i = 0; i < module.Enums.Count; i++)
        {
            EnumDecl item = module.Enums[i];
            if (IsListed(module, item.Key, item.Span) && item.Origin.Kind == OriginKind.Source)
            {
                declared.Add((item.Span, builder.EnumType(new EnumId(i))));
            }
        }

        for (int i = 0; i < module.Unions.Count; i++)
        {
            UnionDecl item = module.Unions[i];
            if (IsListed(module, item.Key, item.Span))
            {
                declared.Add((item.Span, builder.UnionType(new UnionId(i))));
            }
        }

        for (int i = 0; i < module.Interfaces.Count; i++)
        {
            InterfaceDecl item = module.Interfaces[i];
            if (IsListed(module, item.Key, item.Span))
            {
                declared.Add((item.Span, builder.InterfaceType(new InterfaceId(i), [])));
            }
        }

        return
        [
            .. declared
                .OrderBy(item => item.Span.File.Index)
                .ThenBy(item => item.Span.Line)
                .ThenBy(item => item.Span.Column)
                .Select(item => item.Type),
        ];
    }

    private static bool IsListed(Module module, StringId key, SourceSpan span) =>
        !span.IsNone && !module.Text(key).Contains(Module.PackageSeparator, StringComparison.Ordinal);
}
