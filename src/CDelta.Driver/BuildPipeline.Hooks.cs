using System.Security.Cryptography;
using System.Text;
using CDelta.Core;
using CDelta.Core.Hooks;
using CDelta.Diagnostics;
using CDelta.Frontend.CSharp;
using CDelta.Ir;

namespace CDelta.Driver;

public sealed partial class BuildPipeline
{
    private const string HookMarker = "CompilationHook";
    private const string GeneratedDirectory = "generated";
    private const string HookResultsDirectory = BuildPaths.HooksDirectory;
    private const string GeneratedDisplay = "obj/cdelta/generated/";
    private const string GeneratedExtension = SourceFiles.Extension;
    private const string ChainNote = "called from here";
    private const string ViewRole = "view";
    public const string HookDumpPrefix = "hooks-";
    public const string HookOutputExtension = ".output";
    public const string HookReportExtension = ".diagnostics";
    public const string RecordExtension = ".cdrec";

    private sealed record HookedPackage(
        string Name,
        List<SourceInput> Sources,
        IReadOnlyList<SourcePackage> Dependencies,
        ProjectPlan? Plan,
        string Intermediate,
        string Prefix,
        string Root,
        string Corelib,
        IReadOnlyList<string> Symbols,
        CoreOptions Options,
        IReadOnlyDictionary<string, Module> Imports,
        CacheUse Use,
        bool Dump);

    private static bool UsesHooks(HookedPackage package) =>
        package.Sources.Concat(package.Dependencies.Where(item => item.Name != LibraryLocator.StdPackage).SelectMany(item => item.Sources))
            .Any(source => source.Text.Contains(HookMarker, StringComparison.Ordinal));

    private static HashSet<string>? Generate(HookedPackage package, BindingSession? session, DiagnosticBag diagnostics, List<string> messages, IVerdictStore verdicts)
    {
        string generated = Path.Combine(package.Intermediate, GeneratedDirectory);
        var written = new SortedDictionary<string, byte[]>(StringComparer.Ordinal);
        bool failed = false;
        if (UsesHooks(package))
        {
            CSharpFrontend view = (session ?? new BindingSession()).Bind(ViewRole, [.. package.Sources], package.Corelib, package.Name, package.Symbols, [], package.Dependencies, diagnostics, verdicts);
            view.ImportedDeclarations = package.Imports;
            if (view.HasGeneratingHooks && view.DeclareHooks(true))
            {
                IReadOnlyList<HookResult> results = Hooks(view, package, HookKind.Generate, diagnostics);
                foreach (HookResult result in results)
                {
                    foreach (HookSource source in result.Sources)
                    {
                        written[result.Method + "/" + source.Name + GeneratedExtension] = source.Contents;
                    }

                    failed |= Report(result, package, messages);
                }
            }
        }

        if (diagnostics.HasError || failed)
        {
            return null;
        }

        var paths = new HashSet<string>(StringComparer.Ordinal);
        foreach ((string relative, byte[] contents) in written)
        {
            string path = Path.GetFullPath(Path.Combine(generated, relative));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            if (!File.Exists(path) || !File.ReadAllBytes(path).AsSpan().SequenceEqual(contents))
            {
                File.WriteAllBytes(path, contents);
            }

            paths.Add(path);
            package.Sources.Add(new SourceInput(path, package.Prefix + GeneratedDisplay + relative, Encoding.UTF8.GetString(contents)));
        }

        if (Directory.Exists(generated))
        {
            foreach (string stale in SourceFiles.Enumerate(generated).Where(path => !paths.Contains(Path.GetFullPath(path))).ToList())
            {
                File.Delete(stale);
            }
        }

        return paths;
    }

    private static bool Check(CSharpFrontend frontend, HookedPackage package, IReadOnlySet<string> generated, DiagnosticBag diagnostics, List<string> messages)
    {
        if (!UsesHooks(package))
        {
            return true;
        }

        foreach ((SourceSpan hook, IReadOnlyList<SourceSpan> calls) in frontend.HooksReaching(generated))
        {
            diagnostics.Add(DiagnosticCode.CD4017, At(frontend.Module, hook), [.. calls.Select(call => new Note(At(frontend.Module, call), ChainNote))]);
        }

        if (diagnostics.HasError || !frontend.DeclareHooks(false))
        {
            return !diagnostics.HasError;
        }

        bool failed = false;
        foreach (HookResult result in Hooks(frontend, package, HookKind.Check, diagnostics))
        {
            failed |= Report(result, package, messages);
        }

        return !failed && !diagnostics.HasError;
    }

    private bool CheckDependency(HookedPackage package, IReadOnlySet<string> generated, DiagnosticBag diagnostics, List<string> messages)
    {
        if (!UsesHooks(package))
        {
            return true;
        }

        CSharpFrontend frontend = _times.Measure(Stage.Bind, () => new CSharpProject(package.Sources, package.Corelib, package.Name, package.Symbols, [], package.Dependencies, Verdicts()).Bind(diagnostics));
        frontend.ImportedDeclarations = package.Imports;
        if (frontend.BindingErrors.Count > 0)
        {
            messages.AddRange(frontend.BindingErrors);
            return false;
        }

        return _times.Measure(Stage.Hooks, () => Check(frontend, package, generated, diagnostics, messages));
    }

    private static IReadOnlyList<HookResult> Hooks(CSharpFrontend frontend, HookedPackage package, HookKind kind, DiagnosticBag diagnostics)
    {
        var inputs = new List<HookInput>();
        foreach ((string item, string path) in package.Plan?.Inputs ?? [])
        {
            if (!File.Exists(path))
            {
                diagnostics.Add(DiagnosticCode.CD0001, new Location(path, 0, 0), new Note(null, "file not found"));
                return [];
            }

            inputs.Add(new HookInput(item, path, File.ReadAllBytes(path)));
        }

        var bodies = new CachingBodyProvider(frontend, frontend.Builder);
        if (package.Dump && HookRunner.Declares(frontend.Module, kind))
        {
            return Recorded(frontend, bodies, package, kind, inputs, diagnostics);
        }

        string results = Path.Combine(package.Intermediate, HookResultsDirectory);
        var cache = new HookCaching(results, SourcesHash(package.Sources), package.Use.Track(results));
        return HookRunner.Run(frontend.Module, bodies, package.Options, kind, inputs, cache, diagnostics);
    }

    private static IReadOnlyList<HookResult> Recorded(CSharpFrontend frontend, IBodyProvider bodies, HookedPackage package, HookKind kind, List<HookInput> inputs, DiagnosticBag diagnostics)
    {
        var hook = new RecordedHook((int)kind, [.. inputs.Select(input => new RecordedInput(input.Path, input.FullPath, input.Contents))], SourcesHash(package.Sources));
        var recording = new RecordingBodyProvider(bodies, frontend.Module, diagnostics, Recorded(package.Options) with { Hook = hook });
        int reported = diagnostics.Items.Count;
        IReadOnlyList<HookResult> results = HookRunner.Run(frontend.Module, recording, package.Options, kind, inputs, null, diagnostics);

        string directory = Path.Combine(package.Intermediate, IrDirectory);
        string name = HookDumpPrefix + kind.ToString().ToLowerInvariant();
        Directory.CreateDirectory(directory);
        File.WriteAllBytes(Path.Combine(directory, name + RecordExtension), recording.Record());
        File.WriteAllBytes(Path.Combine(directory, name + HookOutputExtension), HookOutputText.Print(results));
        File.WriteAllText(Path.Combine(directory, name + HookReportExtension), string.Concat(diagnostics.Items.Skip(reported).Select(item => DiagnosticFormatter.Format(item) + "\n")));
        return results;
    }

    private static string SourcesHash(IEnumerable<SourceInput> sources)
    {
        var text = new StringBuilder();
        foreach (SourceInput source in sources)
        {
            text.Append(source.DisplayPath).Append('\0').Append(source.Text.Length).Append('\0').Append(source.Text);
        }

        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())));
    }

    private static bool Report(HookResult result, HookedPackage package, List<string> messages)
    {
        bool failed = false;
        foreach (HookDiagnostic item in result.Diagnostics)
        {
            bool error = item.IsError || Listed(package.Plan?.WarningsAsErrors, item.Id);
            if (!item.IsError && Listed(package.Plan?.NoWarn, item.Id))
            {
                continue;
            }

            string where = item.Path.Length == 0 ? Location.Tool : item.Line == 0 ? item.Path : item.Path + "(" + item.Line + "," + item.Column + ")";
            messages.Add(where + ": " + (error ? "error " : "warning ") + item.Id + ": " + item.Message);
            failed |= error;
        }

        return failed;
    }

    private static bool Listed(IReadOnlyList<string>? ids, string id) => ids?.Contains(id, StringComparer.Ordinal) == true;

    private static Location At(Module module, SourceSpan span) =>
        new(span.IsNone ? module.Name : module.Sources[span.File.Index].FullPath, span.Line, span.Column);
}
