using CDelta.Driver;
using CDelta.Frontend.CSharp;
using CDelta.Tests;
using CDelta.Toolchain;

namespace CDelta.Conformance.Tests;

internal static class StageDumps
{
    private const string Variable = "CDELTA_STAGE_DUMPS";
    private const string CompilerCache = "cdelta";
    private const string Intermediates = "files";
    private const string DumpDirectory = "ir";
    private const string DumpPattern = "*.ir";
    private const string InstantiatedDump = "instantiated.ir";
    private const string InstantiationReport = "instantiated.diagnostics";
    private const string HandBuiltDirectory = "hand-built";
    private static readonly string[] _intermediateExtensions = [".c", ".libc.c", ".h"];
    private static readonly string[] _outputExtensions =
        [StackSymbols.Extension, BuildPipeline.GdbFormatterExtension, BuildPipeline.LldbFormatterExtension, BuildPipeline.NatvisExtension];

    public static bool Wanted => Root is not null;

    public static string? Root => Environment.GetEnvironmentVariable(Variable) is { Length: > 0 } root ? root : null;

    public static (BuildResult Result, IReadOnlyList<string> Instantiation) Build(string source, string mode, string target, string directory, bool emitC)
    {
        string output = Output(directory, target);
        var options = new CompilerOptions([source], target, mode, output, CaseDiscovery.Toolchain(), emitC || Wanted, null, false, false, DumpEveryStage: Wanted);
        var pipeline = new BuildPipeline(new ProcessRunner(), IsolatedBuild.Environment(directory));
        BuildResult result = pipeline.Build(options);
        return (result, pipeline.InstantiationDiagnostics);
    }

    public static string Output(string directory, string target) =>
        Path.Combine(directory, "program" + (target.Contains("-windows-", StringComparison.Ordinal) ? ".exe" : string.Empty));

    public static void Copy(string relativePath, string mode, string target, string directory, IReadOnlyList<string> instantiation)
    {
        string files = Path.Combine(directory, CompilerCache, Intermediates);
        string stem = relativePath[..^SourceFiles.Extension.Length];
        if (Root is not { } root || !Directory.Exists(files)
            || PackageNames.Derive(Path.GetFileName(stem)) is not { } package)
        {
            return;
        }

        string destination = Path.Combine(root, stem, $"{mode}-{target}");
        foreach (string intermediate in CopyDumps(files, destination, instantiation))
        {
            CopyExisting(intermediate, destination, package, _intermediateExtensions);
            CopyExisting(directory, destination, package, _outputExtensions);
        }
    }

    /// <summary>Copies the dumps found under a directory, replaying their records, and returns the intermediate directories of the packages being built.</summary>
    public static IReadOnlyList<string> CopyDumps(string files, string destination, IReadOnlyList<string> instantiation)
    {
        var built = new List<string>();
        foreach (string dumps in Directory.GetDirectories(files, DumpDirectory, SearchOption.AllDirectories))
        {
            string intermediate = Path.GetDirectoryName(dumps)!;
            if (!Path.GetFileName(Path.GetDirectoryName(intermediate)!).Equals(BuildPaths.PackagesDirectory, StringComparison.Ordinal))
            {
                Collect(dumps, destination, instantiation);
                built.Add(intermediate);
            }
            else
            {
                Collect(dumps, Path.Combine(destination, BuildPaths.PackagesDirectory, Path.GetFileName(intermediate)), instantiation);
            }
        }

        return built;
    }

    private static void Collect(string dumps, string destination, IReadOnlyList<string> instantiation)
    {
        Directory.CreateDirectory(destination);
        foreach (string dump in Directory.GetFiles(dumps, DumpPattern))
        {
            string copy = Path.Combine(destination, Path.GetFileName(dump));
            File.Copy(dump, copy);
            BinaryDumps.Write(copy, copy);
        }

        string record = Path.Combine(dumps, BuildPipeline.RecordName);
        if (File.Exists(record))
        {
            string copy = Path.Combine(destination, BuildPipeline.RecordName);
            File.Copy(record, copy);
            RecordReplay.Check(copy, Path.Combine(destination, InstantiatedDump), instantiation);
            File.WriteAllText(Path.Combine(destination, InstantiationReport), string.Concat(instantiation.Select(line => line + "\n")));
        }

        foreach (string hooks in Directory.GetFiles(dumps, BuildPipeline.HookDumpPrefix + "*"))
        {
            File.Copy(hooks, Path.Combine(destination, Path.GetFileName(hooks)));
        }

        foreach (string hooks in Directory.GetFiles(destination, BuildPipeline.HookDumpPrefix + "*" + BuildPipeline.RecordExtension))
        {
            RecordReplay.CheckHooks(hooks);
        }
    }

    public static void WriteGoldenBinaries()
    {
        if (Root is not { } root)
        {
            return;
        }

        string repository = GoldenFile.RepositoryRoot();
        foreach (string golden in Directory.GetDirectories(Path.Combine(repository, "tests"), "Golden", SearchOption.AllDirectories)
            .SelectMany(directory => Directory.GetFiles(directory, DumpPattern, SearchOption.AllDirectories)))
        {
            string beside = Path.Combine(root, Path.GetRelativePath(repository, golden));
            Directory.CreateDirectory(Path.GetDirectoryName(beside)!);
            BinaryDumps.Write(golden, beside);
        }
    }

    public static void WriteHandBuiltRecord(byte[] record)
    {
        if (Root is not { } root)
        {
            return;
        }

        string directory = Path.Combine(root, HandBuiltDirectory);
        Directory.CreateDirectory(directory);
        File.WriteAllBytes(Path.Combine(directory, BuildPipeline.RecordName), record);
    }

    private static void CopyExisting(string from, string to, string package, string[] extensions)
    {
        foreach (string name in extensions.Select(extension => package + extension))
        {
            string path = Path.Combine(from, name);
            if (File.Exists(path))
            {
                File.Copy(path, Path.Combine(to, name));
            }
        }
    }
}
