using CDelta.Core.Comptime;
using CDelta.Diagnostics;
using CDelta.Ir;

namespace CDelta.Core;

public static class CorePipeline
{
    public static Module? Run(Module lowered, IBodyProvider provider, CoreOptions options, DiagnosticBag diagnostics)
    {
        if (options.ComptimeCache is { } results)
        {
            new ComptimeCache(results).Evict();
        }

        List<FunctionId> roots = RootsPass.Find(lowered);
        Module instantiated = new Instantiator(lowered, provider, diagnostics, new BuildFacts(options.Mode, options.Target, options.LinkLibC, options.IsTest, options.BuildOptions ?? new Dictionary<string, BuildOption>(), options.PackageRoot, options.DependencyRoots, options.ComptimeCache, options.FilesRead, options.Compiler, options.Identified)).Run(roots);
        options.OnInstantiated?.Invoke(instantiated);
        TestReferencePass.Run(instantiated, options.TestPackageDirectories ?? [], diagnostics);
        DllImportPass.Run(instantiated, diagnostics);
        InterruptPass.Run(instantiated, options.Target.Triple, diagnostics);
        SectionPass.Run(instantiated, options.Target.Triple, diagnostics);
        if (options.DeniesAllocationPanics)
        {
            AllocationPanicPass.Run(instantiated, diagnostics);
        }

        if (diagnostics.HasError)
        {
            return null;
        }

        ErrorCodesPass.Run(instantiated, diagnostics);
        if (options.IsTest)
        {
            TestEntryPointPass.Run(instantiated);
        }
        else
        {
            EntryPointPass.Run(instantiated);
        }

        SafetyPass.Run(instantiated, options, diagnostics);
        DiagnosticBag verification = IrVerifier.Verify(instantiated, ModuleStage.Final);
        foreach (CDelta.Diagnostics.Diagnostic item in verification.Items)
        {
            diagnostics.Add(item);
        }

        return diagnostics.HasError ? null : instantiated;
    }
}
