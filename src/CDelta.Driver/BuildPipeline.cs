using CDelta.Backend.C;
using CDelta.Projection.CSharp;
using CDelta.Core;
using CDelta.Diagnostics;
using CDelta.Frontend.C;
using CDelta.Frontend.CSharp;
using CDelta.Frontend.CSharp.Rules;
using CDelta.Ir;
using CDelta.Projection;
using CDelta.Toolchain;

namespace CDelta.Driver;

public sealed partial class BuildPipeline(IProcessRunner runner, Func<string, string?> environment)
{
    private const int Success = 0;
    private const int CompileErrors = 1;
    private const int InternalError = 3;
    private const string DynamicLinkage = "Dynamic";
    private const string NativeTarget = "native";
    private const string MathLibrary = "m";
    private const string TestSymbol = "TEST";
    private const string PackagesDirectory = BuildPaths.PackagesDirectory;
    private const string WindowsMarker = "-windows-";
    private const string MacosMarker = "-macos-";
    private const string DebugSymbolExtractor = "dsymutil";
    private const string WasmPrefix = "wasm";
    private const string LibraryOutputType = "Library";
    public const string NoOutputType = "None";
    private const string SharedKind = "Shared";
    private const string HidingScriptExtension = ".hidden.map";
    private const string StdCHeaderExtension = ".std.h";
    private const string LibcUnitSuffix = ".libc.c";
    private const string HeaderProbeExtension = ".headers.c";
    private const string ForcedIncludeFlag = "-include";
    private const string HiddenVisibilityFlag = "-fvisibility=hidden";
    private const string ReferenceDirectory = "ref";
    private const string EmbeddedListExtension = ".embeds";
    private const string TestSuffix = "-test";
    private const string DebugConfiguration = "Debug";
    private const string PrefixBinDirectory = "bin";
    private const string PrefixLibDirectory = "lib";
    private const string PrefixShareDirectory = "share";
    private const string PrefixOriginToLib = "/../lib";
    private const string ReleaseConfiguration = "Release";
    private const string CheckedRole = BindingSession.CheckedRole;

    private readonly Func<string, string?> _processEnvironment = environment;
    private Func<string, string?> _environment = environment;
    private readonly List<string> _generated = [];
    private readonly List<string> _tests = [];
    private readonly Dictionary<string, string> _testPanics = [];
    private readonly Dictionary<string, TestLocation> _testLocations = [];
    private readonly Dictionary<string, string> _surfaces = new(StringComparer.Ordinal);
    private readonly List<ProjectedTypeUse> _typeUses = [];
    private readonly List<ImportDeclaration> _imports = [];
    private readonly Dictionary<string, string> _projectionFiles = new(StringComparer.Ordinal);
    private readonly StageTimes _times = new();
    private string? _symbols;
    private bool _carriesStdC;
    private readonly SortedSet<string> _read = new(StringComparer.Ordinal);
    private readonly List<string> _outputs = [];
    private string _intermediate = string.Empty;
    private ZigCaches? _zigCaches;
    private CacheUse? _use;

    public BuildResult Build(CompilerOptions options)
    {
        _generated.Clear();
        _tests.Clear();
        _testPanics.Clear();
        _testLocations.Clear();
        _surfaces.Clear();
        _projectionFiles.Clear();
        _typeUses.Clear();
        _imports.Clear();
        _read.Clear();
        _outputs.Clear();
        _symbols = null;
        _carriesStdC = false;
        _instantiated = null;
        _zigCaches = null;
        _use = null;
        _times.Restart(options.LoadTime);
        var messages = new List<string>();
        var diagnostics = new DiagnosticBag();
        try
        {
            string? output = Run(options, diagnostics, messages);
            BuildResult finished = Finish(diagnostics, messages, output);
            if (finished.ExitCode == Success)
            {
                _use?.Prune();
                WriteDependencyFile(options, finished.OutputPath!);
            }

            return Timed(options, finished with { GeneratedC = [.. _generated], Tests = [.. _tests], TestPanics = new Dictionary<string, string>(_testPanics), TestLocations = new Dictionary<string, TestLocation>(_testLocations), Symbols = _symbols, CarriesStdC = _carriesStdC, Surfaces = new Dictionary<string, string>(_surfaces), ProjectionFiles = new Dictionary<string, string>(_projectionFiles) });
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            diagnostics.Add(DiagnosticCode.CD9001, new Location("cdc", 0, 0), new Note(null, exception.ToString()));
            BuildResult result = Finish(diagnostics, messages, null);
            return Timed(options, result with { ExitCode = InternalError });
        }
        finally
        {
            _zigCaches?.EmptyLocal();
        }
    }

    private void WriteDependencyFile(CompilerOptions options, string output)
    {
        if (options.DependencyFilePath is null)
        {
            return;
        }

        IEnumerable<string> read = DependencyFile.Declared(options).Concat(_read)
            .Select(Path.GetFullPath)
            .Where(file => File.Exists(file) && !file.StartsWith(_intermediate + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal);
        DependencyFile.Write(options.DependencyFilePath, _outputs.Count > 0 ? _outputs : [output], read);
    }

    private static IReadOnlyList<string> TestDirectories(ProjectPlan? plan, bool test) =>
        plan is null || test
            ? []
            : [.. (plan.Dependencies ?? []).Where(dependency => plan.TestPackages?.Contains(dependency.PackageName, StringComparer.OrdinalIgnoreCase) == true).Select(dependency => dependency.Directory + System.IO.Path.DirectorySeparatorChar)];

    private static ProjectPlan WithoutTestC(ProjectPlan plan)
    {
        IReadOnlyList<string> testPackages = plan.TestPackages ?? [];
        return plan with
        {
            Libraries = [.. plan.Libraries.Where(library => plan.TestReferences?.Contains(ProjectLoader.NativeKey + library.Name) != true)],
            Dependencies = [.. (plan.Dependencies ?? []).Select(dependency => testPackages.Contains(dependency.PackageName, StringComparer.OrdinalIgnoreCase)
                ? dependency with
                {
                    CSources = [],
                    CppSources = [],
                    AsmSources = [],
                    ConfigHeaders = [],
                    Libraries = [],
                    LibraryDirectories = [],
                }
                : dependency)],
        };
    }

    private BuildResult Timed(CompilerOptions options, BuildResult result) =>
        options.Time ? result with { Messages = [.. result.Messages, .. _times.Lines()] } : result;

    private static BuildResult Finish(DiagnosticBag diagnostics, List<string> messages, string? output)
    {
        foreach (CDelta.Diagnostics.Diagnostic item in diagnostics.Items
            .OrderBy(item => item.Location.Path, StringComparer.Ordinal)
            .ThenBy(item => item.Location.Line)
            .ThenBy(item => item.Location.Column)
            .ThenBy(item => item.Code.ToString(), StringComparer.Ordinal))
        {
            messages.Add(DiagnosticFormatter.Format(item));
        }

        bool failed = diagnostics.HasError || output is null;
        return new BuildResult(failed ? CompileErrors : Success, failed ? null : output, messages);
    }

    private static Dictionary<string, BuildOption> Merged(IReadOnlyDictionary<string, BuildOption>? project, IReadOnlyDictionary<string, string>? commandLine)
    {
        var merged = new Dictionary<string, BuildOption>(project ?? new Dictionary<string, BuildOption>(), StringComparer.Ordinal);
        foreach ((string name, string value) in commandLine ?? new Dictionary<string, string>())
        {
            merged[name] = merged.TryGetValue(name, out BuildOption declared) ? declared with { Value = value } : new BuildOption(value);
        }

        return merged;
    }

    private string? Run(CompilerOptions options, DiagnosticBag diagnostics, List<string> messages)
    {
        _environment = BuildPaths.WithCache(_processEnvironment, options.Plan?.CacheDirectory);
        string? written = ResolveTarget(options.Target);
        string? target = written is null ? null : TargetTriples.WithoutGlibcVersion(written);
        string? zigTarget = options.Target == NativeTarget ? NativeTarget : written is not null && TargetTriples.HasGlibcVersion(written) ? written : null;
        if (target is null || !TargetTable.TryGet(target, out Target targetData))
        {
            diagnostics.Add(DiagnosticCode.CD0006, new Location("cdc", 0, 0), new Note(null, "target " + options.Target));
            return null;
        }

        targetData = options.EmulatedInt128 ? targetData with { NativeInt128 = false } : targetData;
        targetData = options.EmulatedF16 ? targetData with { NativeF16 = false } : targetData;
        if (!TryParseMode(options.Mode, out BuildMode mode))
        {
            diagnostics.Add(DiagnosticCode.CD0001, new Location("cdc", 0, 0), new Note(null, "unknown mode " + options.Mode));
            return null;
        }

        List<SourceInput> sources = _times.Measure(Stage.Load, () => ReadSources(options, diagnostics));
        if (diagnostics.HasError)
        {
            return null;
        }

        var packaged = new PkgConfig();
        ProjectPlan? plan = options.Plan;
        if (plan is not null)
        {
            ProjectPlan declared = plan;
            plan = _times.Measure(Stage.Load, () => Packaged(declared, packaged, target == HostTarget.Resolve(), diagnostics));
            if (plan is null)
            {
                return null;
            }
        }

        bool test = options.IsTest || plan?.IsTestProject == true;
        if (plan is not null && !test)
        {
            plan = WithoutTestC(plan);
        }

        bool? denied = plan?.AllocationPanics switch
        {
            null => BuildSymbols.IsFreestanding(target),
            "Allow" => false,
            "Deny" => true,
            _ => null,
        };
        if (denied is not { } deniesAllocationPanics)
        {
            diagnostics.Add(DiagnosticCode.CD0001, new Location("cdc", 0, 0), new Note(null, "unknown AllocationPanics " + plan!.AllocationPanics));
            return null;
        }

        bool? libc = plan?.LinkLibC?.ToUpperInvariant() switch
        {
            null => !BuildSymbols.IsFreestanding(target),
            "TRUE" => true,
            "FALSE" => false,
            _ => null,
        };
        if (libc is not { } linksLibC)
        {
            diagnostics.Add(DiagnosticCode.CD0001, new Location(Location.Tool, 0, 0), new Note(null, "unknown LinkLibC " + plan!.LinkLibC));
            return null;
        }

        string? packageName = plan?.PackageName ?? PackageNames.Derive(Path.GetFileNameWithoutExtension(sources[0].FullPath));
        if (packageName is null)
        {
            diagnostics.Add(DiagnosticCode.CD0001, new Location(sources[0].FullPath, 0, 0), new Note(null, "no package name can be derived from the file name; use a project that sets PackageName"));
            return null;
        }

        string intermediate = plan is null
            ? BuildPaths.IntermediateForFiles(_environment, sources.ConvertAll(s => s.FullPath))
            : BuildPaths.ProjectIntermediate(plan);
        Directory.CreateDirectory(intermediate);
        _intermediate = Path.GetFullPath(intermediate);
        if (plan is null)
        {
            CacheEviction.Touch(intermediate);
        }

        CacheDirectories.EvictUnread(_environment);
        if (plan is not null)
        {
            plan = Configured(plan, intermediate, diagnostics);
            if (plan is null)
            {
                return null;
            }
        }

        _zigCaches = BuildPaths.ZigFor(_environment, intermediate);
        CacheUse used = _use = new CacheUse($"{options.Mode}-{target}{(test ? TestSuffix : string.Empty)}", DateTime.UtcNow);
        IToolchainProvider? toolchain = _times.Measure(Stage.Toolchain, () => ToolchainSelector.Select(options.Toolchain, target, target == HostTarget.Resolve(), runner, _environment, PathSearch.Find, diagnostics, zigTarget, _zigCaches));
        if (toolchain is null)
        {
            return null;
        }

        List<string> includeDirectories = [.. plan?.IncludeDirectories ?? []];
        List<SourceInput> std = [.. LibraryLocator.StdSources(_environment).Select(file => new SourceInput(file, LibraryLocator.StdPackage + "/" + Path.GetFileName(file), File.ReadAllText(file)))];
        _read.UnionWith(std.Select(source => source.FullPath));

        var importedModules = new Dictionary<string, Module>(StringComparer.Ordinal);
        var exports = new Dictionary<string, List<ExportTemplates>>(StringComparer.Ordinal);
        var exportNotes = new Dictionary<(string Package, string Name), string>();
        ProjectPlan? imported = plan is null ? null : WithInheritedC(plan, plan.Dependencies ?? []);
        if (!_times.Measure(Stage.Imports, () => ImportC(used, sources, toolchain, target, packageName, intermediate, includeDirectories, imported, importedModules, _surfaces, exports, _typeUses, _imports, Language(options, target), _read, diagnostics)))
        {
            return null;
        }

        if (options.ImportsOnly)
        {
            return Path.Combine(intermediate, "imports");
        }

        bool isStd = plan is not null && LibraryLocator.IsStdProject(plan.ProjectPath, _environment);
        List<SourcePackage> packages = isStd ? [] : [new SourcePackage(LibraryLocator.StdPackage, std, [])];
        string[] symbols = [.. BuildSymbols.For(target, options.Mode, linksLibC), .. test ? new[] { TestSymbol } : []];
        string corelib = LibraryLocator.Corelib(_environment);
        if (!LibraryLocator.CorelibMatchesCompiler(corelib, typeof(BuildPipeline).Assembly.GetName().Version))
        {
            diagnostics.Add(DiagnosticCode.CD0008, new Location(corelib, 0, 0), new Note(null, "the corelib is not the CDelta.Corelib assembly of version " + typeof(BuildPipeline).Assembly.GetName().Version));
            return null;
        }

        var hooked = new CoreOptions(mode, targetData, BuildOptions: Merged(plan?.BuildOptions, options.BuildOptions), IsTest: test, DependencyRoots: EmbedRoots(plan), ComptimeCache: BuildPaths.ComptimeResults(_environment), LinkLibC: linksLibC, FilesRead: _read, Compiler: CompilerIdentity.Current);
        foreach (ProjectPlan dependency in plan?.Dependencies ?? [])
        {
            ProjectPlan visible = WithInheritedC(dependency, plan!.Dependencies!);
            List<SourceInput> own = _times.Measure(Stage.Load, () => ReadPackageSources(dependency.Sources, dependency.Directory, dependency.PackageName + "/", options.Overlays, diagnostics));
            string owned = Path.Combine(intermediate, PackagesDirectory, dependency.PackageName);
            if (diagnostics.HasError || !_times.Measure(Stage.Imports, () => ImportC(used, own, toolchain, target, dependency.PackageName, owned, includeDirectories, visible, importedModules, new Dictionary<string, string>(), exports, _typeUses, _imports, null, _read, diagnostics)))
            {
                return null;
            }

            string[] references = [.. packages.Where(package => package.Name == LibraryLocator.StdPackage).Select(package => package.Name), .. dependency.References ?? []];
            var built = new HookedPackage(dependency.PackageName, own, Reachable(packages, references), dependency, owned, dependency.PackageName + "/", dependency.Directory, corelib, symbols, hooked with { PackageRoot = dependency.Directory }, importedModules, used, options.DumpEveryStage);
            if (_times.Measure(Stage.Hooks, () => Generate(built, options.Session, diagnostics, messages, Verdicts())) is not { } added)
            {
                return null;
            }

            if (!options.GenerateOnly)
            {
                _times.Measure(Stage.Bind, () => Bridge(exports, dependency.PackageName, own, owned, corelib, symbols, built.Dependencies, exportNotes));
                if (!CheckDependency(built, added, diagnostics, messages))
                {
                    return null;
                }
            }

            includeDirectories.AddRange(dependency.IncludeDirectories);
            packages.Add(new SourcePackage(dependency.PackageName, own, references));
        }

        string root = plan?.Directory ?? Path.GetDirectoryName(sources[0].FullPath)!;
        var main = new HookedPackage(packageName, sources, packages, plan, intermediate, string.Empty, root, corelib, symbols, hooked with { PackageRoot = root }, importedModules, used, options.DumpEveryStage);
        if (_times.Measure(Stage.Hooks, () => Generate(main, options.Session, diagnostics, messages, Verdicts())) is not { } generatedSources)
        {
            return null;
        }

        if (options.GenerateOnly)
        {
            return Path.Combine(intermediate, GeneratedDirectory);
        }

        _read.Add(corelib);
        _times.Measure(Stage.Bind, () => Bridge(exports, packageName, sources, intermediate, corelib, symbols, packages, exportNotes));
        CSharpFrontend frontend = _times.Measure(Stage.Bind, () => (options.Session ?? new BindingSession()).Bind(CheckedRole, sources, corelib, packageName, symbols, SubsetAnalyzers.Create(), packages, diagnostics, Verdicts()));
        frontend.ImportedDeclarations = importedModules;
        (IReadOnlyList<string> reported, bool rejected) = frontend.Report(plan?.NoWarn ?? [], plan?.WarningsAsErrors ?? []);
        messages.AddRange(reported);
        if (rejected)
        {
            return null;
        }

        if (options.ReferenceOnly)
        {
            string? reference = _times.Measure(Stage.Bind, () => WriteReference(frontend, options.OutputPath ?? Path.Combine(intermediate, ReferenceDirectory, packageName + ".dll"), messages));
            if (reference is null)
            {
                return null;
            }

            IReadOnlyList<string> embedded = frontend.EmbeddedFiles(plan?.Directory ?? Path.GetDirectoryName(sources[0].FullPath)!);
            if (diagnostics.HasError)
            {
                return null;
            }

            File.WriteAllLines(reference + EmbeddedListExtension, embedded);
            return reference;
        }

        IReadOnlyList<FunctionId> roots = _times.Measure(Stage.Bind, () => frontend.DeclareRoots(test));
        bool produces = test || plan?.OutputType != NoOutputType;
        bool executable = plan?.OutputType is not (LibraryOutputType or NoOutputType);
        if (roots.Count == 0 && !test && executable && plan?.CSources.Count is null or 0)
        {
            diagnostics.Add(DiagnosticCode.CD0007, sources.Count > 0 ? new Location(sources[0].FullPath, 1, 1) : new Location(plan!.ProjectPath, 0, 0));
            return null;
        }

        if (!_times.Measure(Stage.Hooks, () => Check(frontend, main, generatedSources, diagnostics, messages)))
        {
            return null;
        }

        foreach (ProjectedTypeUse use in _typeUses)
        {
            frontend.DeclareType(use.Named.Type);
        }

        if (!ProjectedTypeCheck.Run(frontend.Module, importedModules, targetData, _typeUses, diagnostics))
        {
            return null;
        }

        Dictionary<string, ImplementedDeclaration> implemented = ImportImplementations.Check(frontend.Module, importedModules, exportNotes, diagnostics);
        if (diagnostics.HasError)
        {
            return null;
        }

        if (!produces)
        {
            return intermediate;
        }

        IBodyProvider bodies = new CachingBodyProvider(frontend, frontend.Builder);
        string? comptimeCache = BuildPaths.ComptimeResults(_environment);
        RecordingBodyProvider? recording = null;
        int reportedBeforeCore = diagnostics.Items.Count;
        Action<Module>? instantiated = DumpedStages(options).Contains(InstantiatedStage)
            ? module =>
            {
                _instantiated = IrPrinter.Print(module);
                InstantiationDiagnostics = [.. diagnostics.Items.Skip(reportedBeforeCore).Select(DiagnosticFormatter.Format)];
            }
            : null;
        Module? final = _times.Measure(Stage.Core, () =>
        {
            var core = new CoreOptions(mode, targetData, BuildOptions: Merged(plan?.BuildOptions, options.BuildOptions), PackageRoot: plan?.Directory ?? Path.GetDirectoryName(sources[0].FullPath)!, IsTest: test, TestPackageDirectories: TestDirectories(plan, test), OnInstantiated: instantiated, DeniesAllocationPanics: deniesAllocationPanics, DependencyRoots: EmbedRoots(plan), ComptimeCache: comptimeCache, LinkLibC: linksLibC, FilesRead: _read, Compiler: CompilerIdentity.Current);
            if (options.DumpEveryStage)
            {
                core = core with { ComptimeCache = null };
                bodies = recording = new RecordingBodyProvider(bodies, frontend.Module, diagnostics, Recorded(core));
            }

            return CorePipeline.Run(frontend.Module, bodies, core, diagnostics);
        });
        DumpIr(options, intermediate, frontend.Module, final);
        if (recording is not null)
        {
            File.WriteAllBytes(Path.Combine(intermediate, IrDirectory, RecordName), recording.Record());
        }

        if (final is null)
        {
            return null;
        }

        if (test)
        {
            _tests.AddRange(final.Functions
                .Where(function => RootsPass.HasAttribute(final, function, RootsPass.TestAttribute))
                .Select(function => final.Text(function.Name))
                .Order(StringComparer.Ordinal));
            foreach (FunctionDecl function in final.Functions.Where(function => RootsPass.HasAttribute(final, function, RootsPass.TestAttribute)))
            {
                string name = final.Text(function.Name);
                if (IrTypes.TestPanicsOf(final, function) is { } panics)
                {
                    _testPanics[name] = panics;
                }

                if (!function.Span.IsNone)
                {
                    _testLocations[name] = new TestLocation(final.Sources[function.Span.File.Index].FullPath, function.Span.Line);
                }
            }
        }

        if (options.CheckOnly)
        {
            return intermediate;
        }

        return Native(options, linksLibC, diagnostics, toolchain, final, target, mode, intermediate, packageName, includeDirectories, messages, plan, packaged, implemented);
    }

    private static List<SourcePackage> Reachable(List<SourcePackage> built, IReadOnlyList<string> references)
    {
        var wanted = new HashSet<string>(references, StringComparer.Ordinal);
        foreach (SourcePackage package in Enumerable.Reverse(built).Where(package => wanted.Contains(package.Name)))
        {
            wanted.UnionWith(package.References);
        }

        return [.. built.Where(package => wanted.Contains(package.Name))];
    }

    private EmbedRoot[] EmbedRoots(ProjectPlan? plan) =>
        [new EmbedRoot(LibraryLocator.StdPackage, LibraryLocator.StdRoot(_environment)),
            .. (plan?.Dependencies ?? []).Select(dependency => new EmbedRoot(dependency.PackageName, dependency.Directory))];

    private static string? WriteReference(CSharpFrontend frontend, string path, List<string> messages)
    {
        using var image = new MemoryStream();
        IReadOnlyList<string> errors = frontend.EmitReference(image);
        if (errors.Count > 0)
        {
            messages.AddRange(errors);
            return null;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        File.WriteAllBytes(path, image.ToArray());
        return path;
    }

    public const string GdbFormatterExtension = ".gdb.py";
    public const string LldbFormatterExtension = ".lldb.py";
    public const string NatvisExtension = ".natvis";

    private string? Native(
        CompilerOptions options,
        bool linksLibC,
        DiagnosticBag diagnostics,
        IToolchainProvider toolchain,
        Module final,
        string target,
        BuildMode mode,
        string intermediate,
        string packageName,
        List<string> includeDirectories,
        List<string> messages,
        ProjectPlan? plan,
        PkgConfig packaged,
        Dictionary<string, ImplementedDeclaration> implemented)
    {
        bool debugInfo = mode is BuildMode.Debug or BuildMode.ReleaseSafe;
        bool library = plan is { OutputType: LibraryOutputType, IsTestProject: false } && !options.IsTest;
        bool shared = library && plan!.LibraryKind == SharedKind;
        bool stackTraces = plan?.StackTraces is { } wanted ? string.Equals(wanted, "true", StringComparison.OrdinalIgnoreCase) : debugInfo;
        bool debugSymbols = plan?.DebugSymbols is { } symbols ? string.Equals(symbols, "true", StringComparison.OrdinalIgnoreCase) : debugInfo;
        bool frames = stackTraces && !target.StartsWith(WasmPrefix, StringComparison.Ordinal);
        string exportHeader = packageName + ".h";
        Dictionary<string, string> spellings = HeaderSpellings(final, implemented, exportHeader, intermediate, includeDirectories);
        CBackendOutput generated = _times.Measure(Stage.Generate, () => CBackend.Generate(final, new BackendOptions(debugInfo, linksLibC, library, packageName, plan?.Dependencies?.ToDictionary(d => d.PackageName, d => MajorOf(d.Version)), stackTraces, frames, debugSymbols, implemented, spellings)));
        if (generated.Header is not null && (Includes(generated.Header, exportHeader) || options.EmitC && IsSystemHeader(spellings, exportHeader)))
        {
            diagnostics.Add(DiagnosticCode.CD6025, NamingImport(exportHeader), new Note(null, "header " + exportHeader));
            return null;
        }

        string cPath = Path.Combine(intermediate, packageName + ".c");
        string identifier = BuildIdentifier.Of(generated, target, mode.ToString(), toolchain.GetType().Name, plan?.Defines ?? []);
        File.WriteAllText(cPath, BuildIdentifier.Stamp(generated, identifier));
        var sources = new List<string> { cPath };
        if (generated.Libc is not null)
        {
            string libcPath = Path.Combine(intermediate, packageName + LibcUnitSuffix);
            File.WriteAllText(libcPath, generated.Libc);
            sources.Add(libcPath);
        }

        string? headerPath = null;
        if (generated.Header is not null)
        {
            headerPath = Path.Combine(intermediate, packageName + ".h");
            File.WriteAllText(headerPath, generated.Header);
        }

        LibraryLayout? layout = library
            ? new LibraryLayout(Path.GetFullPath(options.OutputPath ?? plan!.Prefix ?? ProjectPrefix(plan!, target, mode)), packageName, plan!.Version, shared, target, plan.Soname)
            : null;
        bool prefixed = plan?.Prefix is not null && options.OutputPath is null;
        bool windows = target.Contains(WindowsMarker, StringComparison.Ordinal);
        string output = layout?.Artifact ?? options.OutputPath ?? (plan is null ? DefaultOutput(options.OutputInCache ? intermediate : Directory.GetCurrentDirectory(), packageName, target) : prefixed ? Path.Combine(plan.Prefix!, PrefixBinDirectory, OutputName(plan, target)) : ProjectOutput(plan, target, mode));
        PrefixFiles? claimed = prefixed ? new PrefixFiles(intermediate) : null;
        if (claimed is not null && !claimed.Reserve(output, null, diagnostics))
        {
            return null;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
        if (layout is not null)
        {
            Directory.CreateDirectory(layout.IncludeDirectory);
            Directory.CreateDirectory(Path.GetDirectoryName(layout.ImportLibrary ?? output)!);
        }

        string objects = Path.Combine(intermediate, "objects");
        Directory.CreateDirectory(objects);
        toolchain.MeetsMinimumVersion(out string toolchainVersion);
        string objectCache = BuildPaths.CompiledObjects(_environment);
        Directory.CreateDirectory(objectCache);
        var compiler = new ObjectCache(objectCache, toolchain, toolchainVersion, CompilerVersion, _read);
        OptimizeMode optimize = Enum.Parse<OptimizeMode>(mode.ToString());
        var objectPaths = new List<string>();
        var shipped = new List<string>();
        bool independent = library && !shared && !windows;
        string placed = prefixed && !library ? Path.Combine(plan!.Prefix!, windows ? PrefixBinDirectory : PrefixLibDirectory) : Path.GetDirectoryName(Path.GetFullPath(output))!;
        Directory.CreateDirectory(placed);
        var apartLibraries = new List<string>();
        List<ProjectPlan> owners = plan is null ? [] : [plan, .. plan.Dependencies ?? []];
        foreach (ProjectPlan owner in owners)
        {
            ProjectPlan visible = WithInheritedC(owner, plan!.Dependencies ?? []);
            string directory = owner == plan ? objects : Path.Combine(objects, owner.PackageName);
            Directory.CreateDirectory(directory);
            bool apart = owner != plan && string.Equals(owner.Linkage, DynamicLinkage, StringComparison.OrdinalIgnoreCase);
            var own = new List<string>();
            string[] exportHeaderDirectories = owner == plan && headerPath is not null ? [intermediate] : [];
            IEnumerable<(string Path, string Flags, string Suffix, bool Cpp, bool Assembly)> units =
            [
                .. owner.CSources.Select(c => (c.Path, c.Flags, ".c.o", false, false)),
                .. owner.CppSources.Select(c => (c.Path, c.Flags, ".cpp.o", true, false)),
                .. owner.AsmSources.Select(c => (c.Path, c.Flags, ".asm.o", false, true)),
            ];
            foreach ((string unit, string flags, string suffix, bool cpp, bool assembly) in units)
            {
                string stem = Path.Combine(directory, Path.GetFileNameWithoutExtension(unit));
                string objectPath = stem + suffix;
                for (int copy = 1; objectPaths.Contains(objectPath) || own.Contains(objectPath); copy++)
                {
                    objectPath = stem + "." + copy + suffix;
                }

                string[] extra = flags.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                List<string> searched = [.. exportHeaderDirectories, .. visible.IncludeDirectories, .. includeDirectories.Except(owners.SelectMany(o => o.IncludeDirectories), StringComparer.Ordinal)];
                ToolResult built = _times.Measure(Stage.Compile, () => compiler.Compile(new CompileRequest(unit, objectPath, target, optimize, searched, visible.Defines, extra, cpp, assembly, shared || apart, frames && !assembly, apart, options.Stripped, PositionIndependent: independent)));
                Trace(options, built, messages);
                if (built.ExitCode != 0)
                {
                    diagnostics.Add(DiagnosticCode.CD0004, new Location(unit, 0, 0), ToolMessages.Notes(built.StandardError));
                    return null;
                }

                (apart ? own : objectPaths).Add(objectPath);
            }

            if (apart && own.Count > 0)
            {
                var built = new PackageLibrary(owner.PackageName, target, directory, directory);
                List<NativeLibrary> needed = [.. owners.SelectMany(o => o.Libraries).DistinctBy(l => l.Name).SelectMany(l => packaged.Links(l.Name, l.Static))];
                ToolResult sharing = _times.Measure(Stage.Link, () => toolchain.Link(new LinkRequest([.. own, .. shipped], built.Path, target, optimize, [], needed, [.. owners.SelectMany(o => o.LibraryDirectories).Distinct(StringComparer.Ordinal)], owner.CppSources.Count > 0, null, null, [.. built.LinkerArguments, .. packaged.LinkerArguments], true, options.Stripped)));
                Trace(options, sharing, messages);
                if (sharing.ExitCode != 0)
                {
                    diagnostics.Add(DiagnosticCode.CD0005, new Location(built.Path, 0, 0), ToolMessages.Notes(sharing.StandardError));
                    return null;
                }

                shipped.Add(built.Linked);
                apartLibraries.Add(built.Path);
            }
        }

        bool isStd = plan is not null && LibraryLocator.IsStdProject(plan.ProjectPath, _environment);
        _carriesStdC = !isStd && UsesStdC(final);
        string? stdHeaderPath = null;
        string[] forced = [];
        StdC? stdC = null;
        if (_carriesStdC)
        {
            stdC = StdC.Load(runner, BuildPaths.WithCache(_environment, plan?.CacheDirectory), diagnostics);
            if (stdC is null)
            {
                return null;
            }

            stdHeaderPath = Path.Combine(intermediate, packageName + StdCHeaderExtension);
            File.WriteAllText(stdHeaderPath, StdCRename.Header(StdCRename.Prefix(packageName), File.ReadAllLines(LibraryLocator.StdCSymbols(stdC.Root)), CalledStdC(final)));
            forced = [ForcedIncludeFlag, stdHeaderPath];
            string[] flags = [.. forced, HiddenVisibilityFlag];
            foreach (string unit in stdC.Sources)
            {
                string objectPath = Path.Combine(objects, stdC.Carried(unit) + ".o");
                Directory.CreateDirectory(Path.GetDirectoryName(objectPath)!);
                ToolResult built = _times.Measure(Stage.Compile, () => compiler.Compile(new CompileRequest(unit, objectPath, target, optimize, stdC.IncludeDirectories, [StdCRename.UnitDefine], flags, false, false, shared, frames, Stripped: options.Stripped, PositionIndependent: independent)));
                Trace(options, built, messages);
                if (built.ExitCode != 0)
                {
                    diagnostics.Add(DiagnosticCode.CD0004, new Location(unit, 0, 0), ToolMessages.Notes(built.StandardError));
                    return null;
                }

                objectPaths.Add(objectPath);
            }
        }

        objectPaths.AddRange(shipped);
        foreach (string source in sources)
        {
            string objectPath = Path.Combine(objects, Path.GetFileNameWithoutExtension(source) + ".o");
            ToolResult compiled = _times.Measure(Stage.Compile, () => compiler.Compile(new CompileRequest(source, objectPath, target, optimize, includeDirectories, plan?.Defines ?? [], forced, false, false, shared, frames, Stripped: options.Stripped, PositionIndependent: independent)));
            Trace(options, compiled, messages);
            if (compiled.ExitCode != 0)
            {
                if (source.EndsWith(LibcUnitSuffix, StringComparison.Ordinal) && !CompilesHeadersOf(compiler, source, objectPath, target, optimize))
                {
                    diagnostics.Add(DiagnosticCode.CD0002, new Location("cdc", 0, 0), [new Note(null, "target " + target + ", toolchain " + toolchain.Name), .. ToolMessages.Notes(compiled.StandardError)]);
                }
                else
                {
                    diagnostics.Add(DiagnosticCode.CD0003, new Location(source, 0, 0), ToolMessages.Notes(compiled.StandardError));
                }

                return null;
            }

            objectPaths.Add(objectPath);
        }

        List<string> generatedUnits = [.. sources.Select(source => Path.GetFileName(source))];
        if (stdHeaderPath is not null)
        {
            sources.Add(stdHeaderPath);
        }

        List<(string Name, bool Static, string? PkgConfig)> libraries = [.. owners.SelectMany(o => o.Libraries).DistinctBy(l => l.Name)];
        bool usesCpp = owners.Any(o => o.CppSources.Count > 0);
        List<NativeLibrary> natives = [.. libraries.SelectMany(l => packaged.Links(l.Name, l.Static)).DistinctBy(l => l.Name)];
        List<string> linkerArguments = [.. plan?.LinkerArgs ?? [], .. layout?.LinkerArguments ?? [], .. packaged.LinkerArguments];
        List<string> copied = library && !shared ? [] : SharedLibraries.Locate(
            target,
            [
                .. from owner in Declared(options.Plan) from directory in owner.LibraryDirectories from native in natives where !native.Static select (directory, native.Name),
                .. packaged.Found,
            ]);
        if (shared && !windows && !target.Contains(MacosMarker, StringComparison.Ordinal) && !target.StartsWith(WasmPrefix, StringComparison.Ordinal))
        {
            linkerArguments.AddRange(HidingArguments(intermediate, packageName, final, target, natives, owners));
        }

        if (!library || shared)
        {
            _read.UnionWith(LinkedArchives(final, target, natives, owners));
        }

        linkerArguments.AddRange(SharedLibraries.LinkerArguments(target, [.. copied, .. shipped], prefixed && !library ? PrefixOriginToLib : string.Empty, prefixed && !(library && !shared)));
        ToolResult linked = _times.Measure(Stage.Link, () => library && !shared
            ? toolchain.Archive(new ArchiveRequest(objectPaths, output, target))
            : toolchain.Link(new LinkRequest(objectPaths, output, target, optimize, LibrariesOf(final, target), natives, [.. owners.SelectMany(o => o.LibraryDirectories).Distinct(StringComparer.Ordinal)], usesCpp, plan?.EntrySymbol, plan?.LinkerScript, linkerArguments, shared, options.Stripped, !linksLibC && !BuildSymbols.IsFreestanding(target))));
        Trace(options, linked, messages);
        if (linked.ExitCode != 0)
        {
            diagnostics.Add(DiagnosticCode.CD0005, new Location(output, 0, 0), ToolMessages.Notes(linked.StandardError));
            return null;
        }

        if (generated.Functions is not null)
        {
            _symbols = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(output))!, packageName + StackSymbols.Extension);
            StackSymbols.Write(_symbols, identifier, generated.Functions);
            if (target.Contains(MacosMarker, StringComparison.Ordinal) && debugInfo && !options.Stripped && PathSearch.Find(DebugSymbolExtractor) is { } extractor)
            {
                Trace(options, runner.Run(extractor, [output]), messages);
            }
        }

        if (!SharedLibraries.Copy([.. copied, .. apartLibraries], placed, claimed, diagnostics))
        {
            return null;
        }

        string outputDirectory = Path.GetDirectoryName(Path.GetFullPath(output))!;
        if (!ContentFiles.Copy(Declared(plan).SelectMany(owner => owner.Content ?? []), file => layout is not null ? Path.Combine(layout.ShareDirectory, file.Owner, file.Path) : prefixed ? Path.Combine(plan!.Prefix!, PrefixShareDirectory, file.Owner, file.Path) : Path.Combine(outputDirectory, file.Path), diagnostics, claimed))
        {
            return null;
        }

        WriteFormatters(generated.Formatters, Path.GetDirectoryName(Path.GetFullPath(output))!, packageName);

        if (headerPath is not null)
        {
            string headerTarget = layout?.Header ?? Path.Combine(Path.GetDirectoryName(Path.GetFullPath(output))!, packageName + ".h");
            File.Copy(headerPath, headerTarget, true);
            sources.Add(headerPath);
        }

        if (layout is not null)
        {
            if (!InstallHeaders(plan!, layout, headerPath is not null, diagnostics, claimed))
            {
                return null;
            }

            WritePackage(layout, libraries, usesCpp, toolchain);
        }

        claimed?.Save();
        _outputs.Add(output);
        if (headerPath is not null)
        {
            _outputs.Add(layout?.Header ?? Path.Combine(Path.GetDirectoryName(Path.GetFullPath(output))!, packageName + ".h"));
        }

        if (layout?.ImportLibrary is { } importLibrary)
        {
            _outputs.Add(importLibrary);
        }

        CarriedStdC? carried = options.EmitC && stdC is not null && stdHeaderPath is not null
            ? CarriedStdC.Copy(stdC, intermediate, Path.GetFileName(stdHeaderPath), generatedUnits)
            : null;
        if (options.EmitC && library)
        {
            string lists = Path.Combine(intermediate, "CMakeLists.txt");
            List<string> listed = [.. sources.Where(s => s.EndsWith(".c", StringComparison.Ordinal)).Select(s => Path.GetFileName(s))];
            var scopes = new List<CScope>();
            var flagged = new List<(string Path, string Flags)>();
            foreach (ProjectPlan owner in owners)
            {
                List<(string Path, string Flags)> units = [.. owner.CSources.Concat(owner.CppSources).Concat(owner.AsmSources).Select(c => (Relative(intermediate, c.Path), c.Flags))];
                List<string> own = [.. units.Select(unit => unit.Path)];
                listed.AddRange(own);
                flagged.AddRange(units);
                scopes.Add(Scoped(own, WithInheritedC(owner, plan!.Dependencies ?? []), intermediate));
            }

            CScope everything = Scoped(
                generatedUnits,
                plan! with
                {
                    IncludeDirectories = [.. owners.SelectMany(o => o.IncludeDirectories).Distinct(StringComparer.Ordinal)],
                    Defines = [.. owners.SelectMany(o => o.Defines).Distinct(StringComparer.Ordinal)],
                },
                intermediate);
            File.WriteAllText(lists, LibraryPackage.CMakeLists(packageName, plan!.Version, listed, usesCpp, owners.Any(o => o.AsmSources.Count > 0), libraries, carried, everything, scopes, flagged));
            sources.Add(lists);
        }

        if (options.EmitC)
        {
            _generated.AddRange(sources);
        }

        if (!options.EmitC)
        {
            foreach (string source in sources)
            {
                File.Delete(source);
            }
        }

        return output;
    }

    private static CScope Scoped(IReadOnlyList<string> sources, ProjectPlan visible, string intermediate) =>
        new(sources, [.. visible.IncludeDirectories.Select(directory => Relative(intermediate, directory))], visible.Defines);

    private static string Relative(string directory, string path) => Path.GetRelativePath(directory, path).Replace('\\', '/');

    private static List<string> LinkedArchives(Module final, string target, List<NativeLibrary> natives, List<ProjectPlan> owners)
    {
        List<NativeLibrary> linked = [.. natives, .. LibrariesOf(final, target).Select(name => new NativeLibrary(name, false))];
        return [.. StaticArchives.Linked(linked, [.. owners.SelectMany(owner => owner.LibraryDirectories)])];
    }

    private static List<string> HidingArguments(string intermediate, string packageName, Module final, string target, List<NativeLibrary> natives, List<ProjectPlan> owners)
    {
        List<string> archives = LinkedArchives(final, target, natives, owners);
        HashSet<string> exported = [.. final.Functions.Where(function => function.Linkage == LinkageKind.Export && !function.ExportName.IsNone).Select(function => final.Text(function.ExportName)),
            .. final.Globals.Where(global => global.Linkage == LinkageKind.Export && !global.ExportName.IsNone).Select(global => final.Text(global.ExportName))];
        if (StaticArchives.HidingScript(archives, exported) is not { } script)
        {
            return [];
        }

        string path = Path.Combine(intermediate, packageName + HidingScriptExtension);
        File.WriteAllText(path, script);
        return ["--version-script," + path];
    }

    private static void WriteFormatters(DebugFormatters? formatters, string directory, string packageName)
    {
        if (formatters is { } written)
        {
            File.WriteAllText(Path.Combine(directory, packageName + GdbFormatterExtension), written.Gdb);
            File.WriteAllText(Path.Combine(directory, packageName + LldbFormatterExtension), written.Lldb);
            File.WriteAllText(Path.Combine(directory, packageName + NatvisExtension), written.Natvis);
        }
    }

    private static int MajorOf(string version) =>
        int.Parse(version.Split('.')[0], System.Globalization.CultureInfo.InvariantCulture);

    private static ProjectPlan WithInheritedC(ProjectPlan package, IReadOnlyList<ProjectPlan> graph)
    {
        List<ProjectPlan> inherited = [.. graph.Where(other => package.References?.Contains(other.PackageName, StringComparer.Ordinal) == true)];
        return package with
        {
            IncludeDirectories = [.. package.IncludeDirectories.Concat(inherited.SelectMany(other => other.IncludeDirectories)).Distinct(StringComparer.Ordinal)],
            Defines = [.. package.Defines.Concat(inherited.SelectMany(other => other.Defines)).Distinct(StringComparer.Ordinal)],
            InheritedAnnotations = [.. inherited.SelectMany(other => other.Annotations ?? []).Except(package.Annotations ?? []).Distinct(StringComparer.Ordinal)],
        };
    }

    private static bool InstallHeaders(ProjectPlan plan, LibraryLayout layout, bool exported, DiagnosticBag diagnostics, PrefixFiles? claimed)
    {
        var installed = new HashSet<string>(StringComparer.Ordinal);
        if (exported)
        {
            installed.Add(layout.Header);
        }

        foreach (string header in plan.Headers ?? [])
        {
            if (!File.Exists(header))
            {
                diagnostics.Add(DiagnosticCode.CD0001, new Location(header, 0, 0), new Note(null, "file not found"));
                return false;
            }

            string target = Path.Combine(layout.IncludeDirectory, InstalledName(header, plan.IncludeDirectories));
            if (!installed.Add(target))
            {
                diagnostics.Add(DiagnosticCode.CD0001, new Location(header, 0, 0), new Note(null, "another header is installed as " + Path.GetRelativePath(layout.IncludeDirectory, target)));
                return false;
            }

            if (claimed is not null && !claimed.Reserve(target, header, diagnostics))
            {
                return false;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(header, target, true);
        }

        return true;
    }

    private static string InstalledName(string header, IReadOnlyList<string> includeDirectories) =>
        includeDirectories
            .Select(directory => Path.GetRelativePath(directory, header))
            .FirstOrDefault(relative => !Path.IsPathRooted(relative) && relative.Split(Path.DirectorySeparatorChar)[0] != "..")
        ?? Path.GetFileName(header);

    private static void WritePackage(LibraryLayout layout, List<(string Name, bool Static, string? PkgConfig)> libraries, bool usesCpp, IToolchainProvider toolchain)
    {
        string? cppLibrary = usesCpp ? toolchain.CppLibrary : null;
        Directory.CreateDirectory(layout.CMakeDirectory);
        Directory.CreateDirectory(Path.GetDirectoryName(layout.PkgConfigFile)!);
        File.WriteAllText(Path.Combine(layout.CMakeDirectory, layout.PackageName + "Config.cmake"), LibraryPackage.CMakeConfig(layout, libraries, cppLibrary));
        File.WriteAllText(Path.Combine(layout.CMakeDirectory, layout.PackageName + "ConfigVersion.cmake"), LibraryPackage.CMakeVersion(layout));
        File.WriteAllText(layout.PkgConfigFile, LibraryPackage.PkgConfig(layout, libraries, cppLibrary));
        layout.CreateLinks();
    }

    private static string ProjectPrefix(ProjectPlan plan, string target, BuildMode mode) =>
        BuildPaths.ProjectOutputDirectory(plan, mode == BuildMode.Debug ? DebugConfiguration : ReleaseConfiguration, target);

    private static void Trace(CompilerOptions options, ToolResult result, List<string> messages)
    {
        if (options.Verbose)
        {
            if (result.CommandLine.Length > 0)
            {
                messages.Add(result.CommandLine);
            }

            if (result.StandardError.Trim() is { Length: > 0 } raw)
            {
                messages.Add(raw);
            }
        }
    }

    private static string ProjectOutput(ProjectPlan plan, string target, BuildMode mode) =>
        Path.Combine(ProjectPrefix(plan, target, mode), OutputName(plan, target));

    public static string OutputName(ProjectPlan plan, string target)
    {
        bool windows = target.Contains(WindowsMarker, StringComparison.Ordinal);
        if (plan.OutputType != LibraryOutputType)
        {
            return plan.PackageName + (windows ? ".exe" : string.Empty);
        }

        bool shared = plan.LibraryKind == SharedKind;
        if (windows)
        {
            return plan.PackageName + (shared ? ".dll" : ".lib");
        }

        bool macos = target.Contains(MacosMarker, StringComparison.Ordinal);
        if (shared && !macos && plan.Soname is { } soname)
        {
            return soname;
        }

        string extension = !shared ? ".a" : macos ? ".dylib" : ".so";
        return "lib" + plan.PackageName + extension;
    }

    private static string DefaultOutput(string directory, string packageName, string target) =>
        Path.Combine(directory, packageName + (target.Contains(WindowsMarker, StringComparison.Ordinal) ? ".exe" : string.Empty));

    private static bool UsesStdC(Module module) =>
        module.Functions.Any(function => function.Origin.Kind == OriginKind.CLibrary && IsStdC(module, function));

    private static HashSet<string> CalledStdC(Module module) =>
        module.Functions
            .Where(function => function.Origin.Kind == OriginKind.CLibrary && IsStdC(module, function))
            .Select(function => module.Text(function.Origin.CName))
            .ToHashSet(StringComparer.Ordinal);

    private static bool IsStdC(Module module, FunctionDecl function) =>
        module.Text(function.Origin.Library) == LibraryLocator.StdPackage;

    private Location NamingImport(string header)
    {
        ImportDeclaration? naming = _imports
            .Where(import => import.Headers.Contains(header, StringComparer.Ordinal))
            .OrderBy(import => import.SourcePath, StringComparer.Ordinal)
            .ThenBy(import => import.Line)
            .ThenBy(import => import.Column)
            .FirstOrDefault();
        return naming is null ? new Location(Location.Tool, 0, 0) : new Location(naming.SourcePath, naming.Line, naming.Column);
    }

    private static bool Includes(string source, string header) =>
        source.Split('\n').Contains("#include \"" + header + "\"", StringComparer.Ordinal);

    private static bool IsSystemHeader(Dictionary<string, string> spellings, string header) =>
        spellings.TryGetValue(header, out string? spelling) && spelling.StartsWith('<');

    private static Dictionary<string, string> HeaderSpellings(Module module, Dictionary<string, ImplementedDeclaration> implemented, string exportHeader, string intermediate, List<string> includeDirectories)
    {
        var spellings = new Dictionary<string, string>(StringComparer.Ordinal);
        if (module.CImports.Concat(implemented.Values.Select(declaration => declaration.Import)).Any(import => import.Headers.Contains(exportHeader, StringComparer.Ordinal)))
        {
            string? found = includeDirectories.Select(directory => Path.Combine(directory, exportHeader)).FirstOrDefault(File.Exists);
            spellings[exportHeader] = found is null
                ? "<" + exportHeader + ">"
                : "\"" + Path.GetRelativePath(intermediate, found).Replace('\\', '/') + "\"";
        }

        return spellings;
    }

    private static bool CompilesHeadersOf(ObjectCache compiler, string unit, string objectPath, string target, OptimizeMode optimize)
    {
        string probe = Path.ChangeExtension(objectPath, HeaderProbeExtension);
        File.WriteAllLines(probe, File.ReadLines(unit).Where(line => line.StartsWith('#')));
        return compiler.Compile(new CompileRequest(probe, Path.ChangeExtension(probe, ".o"), target, optimize, [], [], [], false, false, false, false)).ExitCode == 0;
    }

    private static List<string> LibrariesOf(Module module, string target)
    {
        var libraries = new SortedSet<string>(StringComparer.Ordinal);
        foreach (FunctionDecl function in module.Functions)
        {
            if (function.Origin.Kind == OriginKind.CLibrary && !IsStdC(module, function))
            {
                libraries.Add(module.Text(function.Origin.Library));
            }
        }

        if (!BuildSymbols.IsFreestanding(target) && UsesFloatRemainder(module))
        {
            libraries.Add(MathLibrary);
        }

        return [.. libraries];
    }

    private static bool UsesFloatRemainder(Module module) =>
        module.Bodies.Any(body => body?.Rvalues.Any(rvalue => rvalue.Kind == RvalueKind.Binop && (BinOp)rvalue.Op == BinOp.FRem) == true);

    private const string LoweredStage = "lowered";
    private const string InstantiatedStage = "instantiated";
    private const string FinalStage = "final";
    private static readonly string[] _everyStage = [LoweredStage, InstantiatedStage, FinalStage];

    private string? _instantiated;

    public const string RecordName = "provider.cdrec";

    private const string IrDirectory = "ir";

    public string? DumpedIr { get; private set; }

    public IReadOnlyList<string> InstantiationDiagnostics { get; private set; } = [];

    private static RecordedFacts Recorded(CoreOptions core) => new(
        (int)core.Mode,
        core.Target,
        core.LinkLibC,
        core.IsTest,
        [.. (core.BuildOptions ?? new Dictionary<string, BuildOption>()).OrderBy(option => option.Key, StringComparer.Ordinal).Select(option => new RecordedOption(option.Key, option.Value.Value, option.Value.Type))],
        core.PackageRoot,
        core.DependencyRoots is { } roots ? [.. roots.Select(root => new RecordedRoot(root.PackageName, root.Directory))] : null);

    private static string[] DumpedStages(CompilerOptions options) =>
        options.DumpEveryStage ? _everyStage : options.DumpIrStage is { } stage ? [stage] : [];

    private void DumpIr(CompilerOptions options, string intermediate, Module lowered, Module? final)
    {
        foreach (string stage in DumpedStages(options))
        {
            string? printed = stage switch
            {
                LoweredStage => IrPrinter.Print(lowered),
                InstantiatedStage => _instantiated,
                FinalStage when final is not null => IrPrinter.Print(final),
                _ => null,
            };
            if (printed is null)
            {
                continue;
            }

            string directory = Path.Combine(intermediate, IrDirectory);
            Directory.CreateDirectory(directory);
            File.WriteAllText(Path.Combine(directory, stage + ".ir"), printed);
            if (stage == options.DumpIrStage)
            {
                DumpedIr = printed;
            }
        }
    }

    private string? ResolveTarget(string requested) => requested == NativeTarget ? HostTarget.Resolve() : requested;

    private ProjectPlan? Packaged(ProjectPlan root, PkgConfig packaged, bool host, DiagnosticBag diagnostics)
    {
        var dependencies = new List<ProjectPlan>();
        foreach (ProjectPlan dependency in root.Dependencies ?? [])
        {
            if (packaged.Resolve(dependency, runner, host, SearchedByPkgConfig(root), diagnostics) is not { } found)
            {
                return null;
            }

            dependencies.Add(found);
        }

        return packaged.Resolve(root, runner, host, SearchedByPkgConfig(root), diagnostics) is { } resolved ? resolved with { Dependencies = dependencies } : null;
    }

    private static IEnumerable<ProjectPlan> Declared(ProjectPlan? root) => root is null ? [] : [root, .. root.Dependencies ?? []];

    private static List<string> SearchedByPkgConfig(ProjectPlan root) =>
        [.. new[] { root }.Concat(root.Dependencies ?? []).SelectMany(plan => plan.PkgConfigPaths ?? []).Distinct(StringComparer.Ordinal)];

    private static ProjectPlan? Configured(ProjectPlan root, string intermediate, DiagnosticBag diagnostics)
    {
        var dependencies = new List<ProjectPlan>();
        foreach (ProjectPlan dependency in root.Dependencies ?? [])
        {
            if (ConfigHeaders.Generate(dependency, Path.Combine(intermediate, PackagesDirectory, dependency.PackageName), diagnostics) is not { } generated)
            {
                return null;
            }

            dependencies.Add(generated);
        }

        return ConfigHeaders.Generate(root, intermediate, diagnostics) is { } configured ? configured with { Dependencies = dependencies } : null;
    }

    private static bool TryParseMode(string text, out BuildMode mode) =>
        Enum.TryParse(text, false, out mode) && Enum.IsDefined(mode);

    private static bool ImportC(
        CacheUse use,
        List<SourceInput> sources,
        IToolchainProvider toolchain,
        string target,
        string packageName,
        string intermediate,
        List<string> includeDirectories,
        ProjectPlan? plan,
        Dictionary<string, Module> modules,
        Dictionary<string, string> surfaces,
        Dictionary<string, List<ExportTemplates>> exports,
        List<ProjectedTypeUse> typeUses,
        List<ImportDeclaration> imports,
        LanguageRequest? language,
        ISet<string> opened,
        DiagnosticBag diagnostics)
    {
        List<ImportDeclaration> declarations = ImportScanner.Scan(sources);
        imports.AddRange(declarations);
        if (!ImportProjection.CarryOneImportEach(declarations, diagnostics))
        {
            return false;
        }

        if (!ImportProjection.ReadOptionFiles(plan, declarations, diagnostics, out Dictionary<string, (string Path, string Text)> optionFiles))
        {
            return false;
        }

        if (declarations.Count == 0)
        {
            return true;
        }

        var requests = new List<ImportRequest>();
        foreach (ImportDeclaration declaration in declarations)
        {
            string baseDirectory = Path.GetDirectoryName(declaration.SourcePath)!;
            List<string> directories = [.. declaration.IncludeDirs.Select(d => Path.GetFullPath(d, baseDirectory))];
            includeDirectories.AddRange(directories);
            requests.Add(new ImportRequest(declaration.Headers, declaration.Defines, directories, declaration.Only));
        }

        string clangTarget = TargetTriples.ClangTriple(target) ?? target;
        if (!ReadManifests(plan, diagnostics, out List<AnnotationManifest> manifests))
        {
            return false;
        }

        var directoriesOfToolchain = ImportDirectories.Of(toolchain, target);
        var options = new ReadOptions(clangTarget, directoriesOfToolchain.System, plan?.IncludeDirectories ?? [], plan?.Defines ?? [], manifests, directoriesOfToolchain.Builtin);
        string stubs = Path.Combine(intermediate, "imports");
        Directory.CreateDirectory(stubs);
        string importsCache = Path.Combine(intermediate, BuildPaths.ImportsCacheDirectory);
        var cache = new ImportCache(importsCache, use.Track(importsCache));
        List<string> stubNames = [.. declarations.Select(d => d.ClassName + SourceFiles.StubSuffix)];
        List<string> projectionNames = [.. ImportProjection.FileNames(declarations)];
        string key = ImportCache.Key(CacheKeyParts(declarations, requests, options, CompilerVersion).Concat(ImportProjection.KeyParts(declarations, optionFiles)));
        if (language is null && cache.TryLoad(key, [.. stubNames, .. projectionNames], out Dictionary<string, string> cached))
        {
            opened.UnionWith(cache.Files(key));
            modules[packageName] = ParseDeclarations(cache.Declarations(key));
            for (int i = 0; i < declarations.Count; i++)
            {
                string path = Path.Combine(stubs, stubNames[i]);
                File.WriteAllText(path, cached[stubNames[i]]);
                sources.Add(new SourceInput(path, stubNames[i], cached[stubNames[i]]));
            }

            AddProjections(declarations, cached, stubs, sources, surfaces);
            exports[packageName] = Templates(declarations, cached);
            ImportProjection.CollectTypes(declarations, optionFiles, modules[packageName], typeUses);
            return true;
        }

        CImportResult read = CHeaderReader.Read(packageName, requests, options, diagnostics);
        if (diagnostics.HasError)
        {
            return false;
        }

        List<StubMacro> macros = [.. read.Macros.Select(m => new StubMacro(m.Name, (StubMacroKind)(int)m.Kind, m.CType, m.Integer, m.Float, m.Text, m.Type))];
        var written = new Dictionary<string, string>();
        for (int i = 0; i < declarations.Count; i++)
        {
            ImportDeclaration declaration = declarations[i];
            string text = StubWriter.Write(read.Module, macros, read.Unsupported, new StubOptions(declaration.Namespace, declaration.ClassName, declaration.Only));
            string path = Path.Combine(stubs, stubNames[i]);
            File.WriteAllText(path, text);
            written[stubNames[i]] = text;
            sources.Add(new SourceInput(path, stubNames[i], text));
        }

        if (!ImportProjection.Write(read, declarations, optionFiles, written, diagnostics))
        {
            return false;
        }

        AddProjections(declarations, written, stubs, sources, surfaces);
        exports[packageName] = Templates(declarations, written);
        if (language is not null)
        {
            List<CImportResult> others = ReadOtherTargets(language, read, requests, options, diagnostics);
            if (diagnostics.HasError || !LanguageProjection.Write(language.Name, read, others, declarations, optionFiles, plan?.Defines ?? [], language.Files, diagnostics))
            {
                return false;
            }
        }

        string declarationsText = IrPrinter.Print(read.Module);
        opened.UnionWith(read.OpenedFiles ?? []);
        cache.Store(key, read.OpenedFiles ?? [], written, declarationsText);
        modules[packageName] = ParseDeclarations(declarationsText);
        ImportProjection.CollectTypes(declarations, optionFiles, modules[packageName], typeUses);
        return true;
    }

    private const string FallbackToolchain = "zig";
    private const string CLibraryHeader = "stdio.h";

    private sealed record LanguageRequest(string Name, IReadOnlyList<(string Triple, ImportDirectories Directories)> Targets, Dictionary<string, string> Files);

    private LanguageRequest? Language(CompilerOptions options, string target)
    {
        if (options.ProjectionLanguage is null)
        {
            return null;
        }

        var others = new List<(string, ImportDirectories)>();
        _ = TargetTable.TryGet(target, out Target current);
        foreach (string other in TargetTable.Triples.Where(triple => triple != target && TargetTable.TierOf(triple) == 1))
        {
            _ = TargetTable.TryGet(other, out Target data);
            var ignored = new DiagnosticBag();
            if (data.PointerSize != current.PointerSize)
            {
                continue;
            }

            string[] toolchains = [options.Toolchain, FallbackToolchain];
            ImportDirectories? includes = toolchains
                .Select(name => ToolchainSelector.Select(name, other, false, runner, _environment, PathSearch.Find, ignored, null, _zigCaches))
                .Select(provider => provider is null ? null : ImportDirectories.Of(provider, other))
                .FirstOrDefault(directories => directories is not null && directories.System.Any(directory => File.Exists(Path.Combine(directory, CLibraryHeader))));
            if (includes is not null)
            {
                others.Add((TargetTriples.ClangTriple(other) ?? other, includes));
            }
        }

        return new LanguageRequest(options.ProjectionLanguage, others, _projectionFiles);
    }

    private static List<CImportResult> ReadOtherTargets(LanguageRequest language, CImportResult read, List<ImportRequest> requests, ReadOptions options, DiagnosticBag diagnostics)
    {
        var results = new List<CImportResult>();
        foreach ((string triple, ImportDirectories includes) in language.Targets)
        {
            string view = Path.Combine(Path.GetTempPath(), "cdelta-headers-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(view);
            try
            {
                Dictionary<string, string> copies = HeaderView.Write(view, read.Inclusions ?? [], [CHeaderReader.BuiltinHeaders, .. includes.System, .. includes.Builtin]);
                var found = new DiagnosticBag();
                results.Add(CHeaderReader.Read("target", requests, options with { Target = triple, SystemIncludeDirs = [.. includes.System, view], BuiltinIncludeDirs = includes.Builtin }, found));
                foreach (Diagnostic diagnostic in found.Items.Where(item => item.Code == DiagnosticCode.CD6001))
                {
                    Location at = diagnostic.Location;
                    diagnostics.Add(new Diagnostic(diagnostic.Code, new Location(copies.GetValueOrDefault(Path.GetFullPath(at.Path), at.Path), at.Line, at.Column), diagnostic.Notes));
                }
            }
            finally
            {
                Directory.Delete(view, true);
            }
        }

        return results;
    }

    private static List<ExportTemplates> Templates(List<ImportDeclaration> declarations, IReadOnlyDictionary<string, string> texts) =>
        [.. ImportProjection.Projected(declarations).Select(declaration => ExportTemplates.Read(texts[declaration.Project + ImportProjection.ExportsExtension]))];

    private static bool Bridge(
        Dictionary<string, List<ExportTemplates>> exports,
        string packageName,
        List<SourceInput> sources,
        string intermediate,
        string corelib,
        IReadOnlyList<string> symbols,
        IReadOnlyList<SourcePackage> dependencies,
        Dictionary<(string Package, string Name), string> notes)
    {
        ExportBridges.Add(sources, exports.GetValueOrDefault(packageName) ?? [], Path.Combine(intermediate, "imports"), corelib, packageName, symbols, dependencies, notes);
        return true;
    }

    private static void AddProjections(List<ImportDeclaration> declarations, IReadOnlyDictionary<string, string> texts, string directory, List<SourceInput> sources, Dictionary<string, string> surfaces)
    {
        foreach (ImportDeclaration declaration in ImportProjection.Projected(declarations))
        {
            string name = declaration.Project + ImportProjection.SourceExtension;
            string path = Path.Combine(directory, name);
            File.WriteAllText(path, texts[name]);
            sources.Add(new SourceInput(path, name, texts[name]));
            surfaces[declaration.Project!] = texts[declaration.Project + ImportProjection.SurfaceExtension];
        }
    }

    private static Module ParseDeclarations(string text)
    {
        IrParseResult parsed = IrParser.Parse(text);
        return parsed.Module ?? throw new InvalidOperationException("the declarations read from the C headers do not parse: " + parsed.Error);
    }

    private static bool ReadManifests(ProjectPlan? plan, DiagnosticBag diagnostics, out List<AnnotationManifest> manifests)
    {
        manifests = [];
        foreach ((string path, bool own) in (plan?.Annotations ?? []).Select(p => (p, true)).Concat((plan?.InheritedAnnotations ?? []).Select(p => (p, false))))
        {
            if (!File.Exists(path))
            {
                diagnostics.Add(DiagnosticCode.CD0001, new Location(path, 0, 0), new Note(null, "file not found"));
                return false;
            }

            manifests.Add(new AnnotationManifest(path, File.ReadAllText(path), own));
        }

        return true;
    }

    private VerdictCache Verdicts() => new(BuildPaths.DependencyVerdicts(_environment), CompilerVersion);

    private static string CompilerVersion { get; } = System.Reflection.CustomAttributeExtensions.GetCustomAttribute<System.Reflection.AssemblyInformationalVersionAttribute>(typeof(BuildPipeline).Assembly)!.InformationalVersion;

    internal static IEnumerable<string> CacheKeyParts(List<ImportDeclaration> declarations, List<ImportRequest> requests, ReadOptions options, string compilerVersion)
    {
        yield return CHeaderReader.LibclangVersion();
        yield return "cdc:" + compilerVersion;
        yield return options.Target;
        foreach (string directory in options.SystemIncludeDirs.Concat(options.IncludeDirs))
        {
            yield return "include:" + directory;
        }

        foreach (string directory in options.BuiltinIncludeDirs ?? [])
        {
            yield return "idirafter:" + directory;
        }

        foreach (string define in options.Defines)
        {
            yield return "define:" + define;
        }

        foreach (AnnotationManifest manifest in options.Manifests ?? [])
        {
            yield return "annotations:" + manifest.Path + "|" + ImportCache.Hash(System.Text.Encoding.UTF8.GetBytes(manifest.Text));
        }

        for (int i = 0; i < declarations.Count; i++)
        {
            yield return "import:" + declarations[i].Namespace + "|" + declarations[i].Project + "|" + declarations[i].ClassName + "|" + string.Join(",", declarations[i].Only);
            yield return "headers:" + string.Join(",", requests[i].Headers);
            yield return "defines:" + string.Join(",", requests[i].Defines);
            yield return "directories:" + string.Join(",", requests[i].IncludeDirs);
        }
    }

    private static List<SourceInput> ReadSources(CompilerOptions options, DiagnosticBag diagnostics)
    {
        foreach (IGrouping<string, string> file in options.Files.GroupBy(Path.GetFullPath, StringComparer.Ordinal).Where(group => group.Count() > 1))
        {
            diagnostics.Add(DiagnosticCode.CD0001, new Location(file.First(), 0, 0), new Note(null, "the file is given more than once"));
        }

        return diagnostics.HasError ? [] : ReadPackageSources(options.Files, options.Plan?.Directory ?? Path.GetDirectoryName(Path.GetFullPath(options.Files[0]))!, string.Empty, options.Overlays, diagnostics);
    }

    private static List<SourceInput> ReadPackageSources(IReadOnlyList<string> files, string root, string prefix, IReadOnlyDictionary<string, string>? overlays, DiagnosticBag diagnostics)
    {
        var sources = new List<SourceInput>();
        foreach (string file in files)
        {
            string full = Path.GetFullPath(file);
            string? unsaved = overlays?.GetValueOrDefault(full);
            if (unsaved is null && !File.Exists(full))
            {
                diagnostics.Add(DiagnosticCode.CD0001, new Location(file, 0, 0), new Note(null, "file not found"));
                continue;
            }

            string display = prefix + Path.GetRelativePath(root, full).Replace('\\', '/');
            sources.Add(new SourceInput(full, display, unsaved ?? File.ReadAllText(full)));
        }

        return sources;
    }
}
