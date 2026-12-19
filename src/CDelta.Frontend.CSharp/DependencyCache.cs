using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace CDelta.Frontend.CSharp;

/// <summary>Shares the compilation of a source package, and its verdict, between every project that has the same content.</summary>
public sealed class DependencyCache
{
    public const int Capacity = 16;

    private const string NoAnalyzers = "none";
    private const char FieldSeparator = '\0';

    private static readonly ConcurrentDictionary<string, CorelibFile> _corelibs = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, MetadataReference> _references = new(StringComparer.Ordinal);

    private readonly object _gate = new();
    private readonly Dictionary<string, Lazy<SharedPackage>> _packages = new(StringComparer.Ordinal);
    private readonly LinkedList<string> _recent = new();
    private int _created;
    private int _analyzed;

    public static DependencyCache Shared { get; } = new();

    /// <summary>How many compilations of a package were made, not found.</summary>
    public int Created => Volatile.Read(ref _created);

    /// <summary>How many times the analyzers ran over a package, not found in a verdict.</summary>
    public int Analyzed => Volatile.Read(ref _analyzed);

    internal SharedPackage Get(
        SourcePackage package,
        string corelibPath,
        IReadOnlyList<string> symbols,
        IReadOnlyList<SharedPackage> references)
    {
        string key = KeyOf(package, corelibPath, symbols, references);
        Lazy<SharedPackage> entry;
        lock (_gate)
        {
            if (_packages.TryGetValue(key, out Lazy<SharedPackage>? known))
            {
                _recent.Remove(key);
                entry = known;
            }
            else
            {
                entry = new Lazy<SharedPackage>(
                    () => Make(package, corelibPath, symbols, references, key),
                    LazyThreadSafetyMode.ExecutionAndPublication);
                _packages.Add(key, entry);
            }

            _recent.AddFirst(key);
            while (_recent.Count > Capacity)
            {
                _packages.Remove(_recent.Last!.Value);
                _recent.RemoveLast();
            }
        }

        return entry.Value;
    }

    private SharedPackage Make(SourcePackage package, string corelibPath, IReadOnlyList<string> symbols, IReadOnlyList<SharedPackage> references, string key)
    {
        MetadataReference corelib = Corelib(corelibPath, symbols);
        CSharpCompilation compilation = CompilationFactory.Create(package.Sources, corelib, package.Name, symbols, references.Select(reference => reference.Compilation));
        Interlocked.Increment(ref _created);
        return new SharedPackage(this, key, compilation);
    }

    private void CountAnalysis() => Interlocked.Increment(ref _analyzed);

    private static string KeyOf(SourcePackage package, string corelibPath, IReadOnlyList<string> symbols, IReadOnlyList<SharedPackage> references)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        void Add(string text)
        {
            hash.AppendData(Encoding.UTF8.GetBytes(text));
            hash.AppendData([(byte)FieldSeparator]);
        }

        Add(package.Name);
        Add(CorelibOf(corelibPath).Hash);
        Add(symbols.Count.ToString());
        foreach (string symbol in symbols)
        {
            Add(symbol);
        }

        Add(references.Count.ToString());
        foreach (SharedPackage reference in references)
        {
            Add(reference.Key);
        }

        Add(EditorConfigs.Fingerprint(package.Sources.Select(source => source.FullPath)));
        Add(package.Sources.Count.ToString());
        foreach (SourceInput source in package.Sources)
        {
            Add(source.FullPath);
            Add(source.Text.Length.ToString());
            Add(source.Text);
        }

        return Convert.ToHexString(hash.GetHashAndReset());
    }

    internal static MetadataReference Corelib(string path, IReadOnlyList<string> symbols)
    {
        CorelibFile file = CorelibOf(path);
        string variant = file.Hash + FieldSeparator + string.Join(FieldSeparator, symbols);
        lock (_references)
        {
            if (!_references.TryGetValue(variant, out MetadataReference? reference))
            {
                reference = MetadataReference.CreateFromFile(path);
                _references.Add(variant, reference);
            }

            return reference;
        }
    }

    private static CorelibFile CorelibOf(string path)
    {
        var info = new FileInfo(path);
        string stamp = info.Length + FieldSeparator.ToString() + info.LastWriteTimeUtc.Ticks;
        lock (_corelibs)
        {
            if (_corelibs.TryGetValue(path, out CorelibFile? known) && known.Stamp == stamp)
            {
                return known;
            }

            var made = new CorelibFile(stamp, Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))));
            _corelibs[path] = made;
            return made;
        }
    }

    internal static string IdentityOf(ImmutableArray<DiagnosticAnalyzer> analyzers)
    {
        if (analyzers.IsDefaultOrEmpty)
        {
            return NoAnalyzers;
        }

        IEnumerable<string> parts = analyzers
            .Select(analyzer => analyzer.GetType())
            .Select(type => type.FullName + "@" + type.Assembly.ManifestModule.ModuleVersionId)
            .Order(StringComparer.Ordinal);
        return string.Join(FieldSeparator, [.. parts, typeof(DependencyCache).Assembly.ManifestModule.ModuleVersionId.ToString()]);
    }

    private sealed record CorelibFile(string Stamp, string Hash);

    internal sealed class SharedPackage(DependencyCache owner, string key, CSharpCompilation compilation)
    {
        private readonly ConcurrentDictionary<string, Lazy<IReadOnlyList<string>>> _errors = new(StringComparer.Ordinal);

        public string Key { get; } = key;

        public CSharpCompilation Compilation { get; } = compilation;

        public IReadOnlyList<string> Errors(ImmutableArray<DiagnosticAnalyzer> analyzers, IVerdictStore? verdicts)
        {
            string identity = IdentityOf(analyzers);
            return _errors.GetOrAdd(identity, _ => new Lazy<IReadOnlyList<string>>(() => Decide(analyzers, verdicts, identity), LazyThreadSafetyMode.ExecutionAndPublication)).Value;
        }

        private IReadOnlyList<string> Decide(ImmutableArray<DiagnosticAnalyzer> analyzers, IVerdictStore? verdicts, string identity)
        {
            string verdictKey = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Key + FieldSeparator + identity)));
            if (verdicts?.TryRead(verdictKey) is { } known)
            {
                return known;
            }

            owner.CountAnalysis();
            IReadOnlyList<string> errors = CSharpProject.ErrorsOf(Compilation, analyzers);
            verdicts?.Write(verdictKey, errors);
            return errors;
        }
    }
}
