using CDelta.Core.Comptime;
using CDelta.Diagnostics;
using CDelta.Ir;

namespace CDelta.Core;

public sealed partial class Instantiator : IComptimeHost
{
    private const string OutsidePackage = "the file was not found inside the package";
    private const string EmbeddedKeyPrefix = "synthetic:embed:";
    private readonly Dictionary<string, GlobalId> _embedded = [];
    private const string InitializerCycle = "the initializers read each other in a cycle";

    private readonly BuildFacts? _facts;
    private readonly Dictionary<int, (FunctionId Function, IReadOnlyList<TypeId> TypeArguments)> _uninitialized = [];
    private readonly HashSet<int> _evaluating = [];
    private readonly HashSet<int> _failed = [];
    private readonly List<FunctionId> _rootInstances = [];
    private bool _usedComptime;

    private readonly Dictionary<int, string> _identities = [];
    private int _reflections;

    IReadOnlyList<TypeId> IComptimeHost.TypeArgumentsOf(StructId structure)
    {
        _reflections++;
        return _remap.Instances.TryGetValue(structure, out (StructId Source, IReadOnlyList<TypeId> Arguments) origin) ? origin.Arguments : [];
    }

    bool IComptimeHost.Constructs(StructId open, StructId made) =>
        _remap.Origin(open) is { } definition
        && _source.Structs[definition.Index].TypeParams.Count > 0
        && !_remap.Instances.ContainsKey(open)
        && _remap.Instances.ContainsKey(made)
        && _remap.Origin(made) == definition;

    Body? IComptimeHost.BodyOf(FunctionId function) => _destination.Bodies[function.Index];

    void IComptimeHost.EnsureGlobal(GlobalId global)
    {
        if (_evaluating.Contains(global.Index))
        {
            throw new ComptimeError(DiagnosticCode.CD4006, InitializerCycle, _destination.Globals[global.Index].Span);
        }

        if (_uninitialized.ContainsKey(global.Index))
        {
            Initialize(global);
        }

        if (_failed.Contains(global.Index))
        {
            throw new ComptimeAbort();
        }
    }

    GlobalId IComptimeHost.EmbeddedFile(string path, SourceSpan span)
    {
        string root = _facts?.PackageRoot ?? string.Empty;
        if (span.IsNone || root.Length == 0)
        {
            throw new ComptimeError(DiagnosticCode.CD4008, OutsidePackage, span);
        }

        string source = _source.Sources[span.File.Index].FullPath;
        string packagePrefix = string.Empty;
        foreach (EmbedRoot dependency in _facts!.DependencyRoots ?? [])
        {
            if (Contains(dependency.Directory, source))
            {
                root = dependency.Directory;
                packagePrefix = dependency.PackageName + "/";
                break;
            }
        }

        string full = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(source)!, path));
        string relative = Path.GetRelativePath(root, full).Replace('\\', '/');
        if (!Contains(root, full) || !File.Exists(full))
        {
            throw new ComptimeError(DiagnosticCode.CD4008, OutsidePackage, span);
        }

        if (_embedded.TryGetValue(full, out GlobalId existing))
        {
            return existing;
        }

        _facts.FilesRead?.Add(full);
        byte[] data = File.ReadAllBytes(full);
        GlobalId created = data.Length == 0 ? GlobalId.None : DeclareEmbedded(packagePrefix + relative, data);
        _embedded.Add(full, created);
        return created;
    }

    private static bool Contains(string directory, string file)
    {
        string relative = Path.GetRelativePath(directory, file).Replace('\\', '/');
        return !Path.IsPathRooted(relative) && relative != ".." && !relative.StartsWith("../", StringComparison.Ordinal);
    }

    private GlobalId DeclareEmbedded(string relative, byte[] data)
    {
        TypeId element = _builder.Primitive(TypeKind.U8);
        TypeId type = _builder.ArrayOf(element, data.Length);
        ConstId initializer = _builder.BytesConstant(type, data);
        string key = EmbeddedKeyPrefix + relative;
        return _builder.DeclareGlobal(key, key, SourceSpan.None, Ir.Origin.Synthetic, type, false, false, initializer, LinkageKind.Internal, null);
    }

    private void EvaluateInitializers()
    {
        while (_uninitialized.Count > 0)
        {
            Initialize(new GlobalId(_uninitialized.Keys.Min()));
            _usedComptime = true;
        }

        if (_usedComptime && !_diagnostics.HasError && _postponed.Count == 0)
        {
            ReachabilityCleanup.Run(_destination, _rootInstances);
        }
    }

    private ComptimeEvaluator Evaluator(Func<FunctionId, ComptimeError, bool>? postpone = null)
    {
        BuildFacts facts = _facts ?? throw new InvalidOperationException("comptime needs the facts of the build");
        return new ComptimeEvaluator(_destination, facts.Target, this, _diagnostics, facts) { Postpone = postpone };
    }

    private void ReportComptimeOnlyValues()
    {
        for (int i = 0; i < _destination.Functions.Count && !_diagnostics.HasError; i++)
        {
            if (_destination.Bodies[i] is { } body && body.Locals.Any(local => IsComptimeOnly(local.Type)))
            {
                Report(DiagnosticCode.CD4005, body.Locals.First(local => IsComptimeOnly(local.Type)).Span, _destination.Functions[i].Span);
            }
        }

        foreach (GlobalDecl global in _destination.Globals.Where(global => IsComptimeOnly(global.Type)))
        {
            Report(DiagnosticCode.CD4005, global.Span, global.Span);
        }
    }

    private void ReportCompileErrors()
    {
        for (int i = 0; i < _destination.Functions.Count && !_diagnostics.HasError; i++)
        {
            if (_destination.Bodies[i] is not { } body)
            {
                continue;
            }

            foreach (Statement statement in body.Blocks.SelectMany(block => block.Statements).Select(id => body.Statements[id.Index]))
            {
                if (statement.Rvalue.IsNone || body.Rvalues[statement.Rvalue.Index] is not { Kind: RvalueKind.Intrinsic } call)
                {
                    continue;
                }

                string intrinsic = _destination.Strings[call.Aux];
                if (intrinsic == IrTyper.MethodInfoAsIntrinsic && _unbound.Remove(statement.Span))
                {
                    Report(DiagnosticCode.CD4011, statement.Span, _destination.Functions[i].Span);
                    continue;
                }

                bool compileError = intrinsic == IrTyper.CompileErrorIntrinsic;
                if (!compileError && intrinsic is not (IrTyper.EmbedIntrinsic or IrTyper.InputAtIntrinsic) && !intrinsic.StartsWith(IrTyper.BuiltinPrefix, StringComparison.Ordinal))
                {
                    continue;
                }

                SourceSpan at = statement.Span.IsNone ? _destination.Functions[i].Span : statement.Span;
                string path = at.IsNone ? _source.Name : _source.Sources[at.File.Index].FullPath;
                var location = new Location(path, at.Line, at.Column);
                if (!compileError)
                {
                    _diagnostics.Add(intrinsic is IrTyper.BuiltinComptimeAllocatorIntrinsic or IrTyper.InputAtIntrinsic ? DiagnosticCode.CD4005 : DiagnosticCode.CD4003, location);
                    continue;
                }

                Operand message = body.Operands[body.Args[call.Args.Start].Index];
                if (message.Kind == OperandKind.Const && _destination.Constants[message.A] is { Kind: ConstKind.Bytes } text)
                {
                    Location? target = null;
                    if (call.Args.Count > 1)
                    {
                        OperandId placed = body.Args[call.Args.Start + 1];
                        if (body.Operands[placed.Index].Kind != OperandKind.Const)
                        {
                            _diagnostics.Add(DiagnosticCode.CD4003, location);
                            continue;
                        }

                        target = ErrorTarget(body, placed, at);
                    }

                    ReportAtCaller(new FunctionId(i), at, System.Text.Encoding.UTF8.GetString(_destination.Bytes[text.Bytes.Index]), at, target, []);
                }
                else
                {
                    _diagnostics.Add(DiagnosticCode.CD4003, location);
                }
            }
        }

        ReportTargeted();
    }

    private Location? ErrorTarget(Body body, OperandId operand, SourceSpan span)
    {
        BuildFacts facts = _facts ?? throw new InvalidOperationException("comptime needs the facts of the build");
        var interpreter = new Interpreter(_destination, facts.Target, new TypeLayouts(_destination, facts.Target), this, Interpreter.DefaultQuota, facts);
        return interpreter.ErrorTarget(body, [], operand, span);
    }

    private bool IsComptimeOnly(TypeId type) => IrTypes.ContainsComptimeOnly(_destination, type);

    private void Report(DiagnosticCode code, SourceSpan span, SourceSpan fallback)
    {
        SourceSpan at = span.IsNone ? fallback : span;
        string path = at.IsNone ? _source.Name : _source.Sources[at.File.Index].FullPath;
        _diagnostics.Add(code, new Location(path, at.Line, at.Column));
    }

    private ConstId EvaluateRegion(Body body, Body source, int origin, int index)
    {
        Rvalue rvalue = source.Rvalues[origin];
        Rvalue copy = body.Rvalues[index];
        var typeArguments = IrTypes.CallTypeArgs(_source, rvalue).Select(argument => _remap.Type(new TypeId(argument))).ToList();
        var constants = Enumerable.Range(copy.Args.Start, copy.Args.Count)
            .Select(argument => new ConstId(body.Operands[body.Args[argument].Index].A))
            .ToList();
        Dictionary<int, TypeId>? bindings = _remap.Bindings;
        int depth = _depth;
        FunctionId region = Reach(new FunctionId(rvalue.CalleeId), typeArguments, constants);
        DrainPending();
        TypeId type = _destination.Functions[region.Index].Return;
        ConstId? result = _diagnostics.HasError
            ? null
            : Cached(region, Evaluator((function, error) => PostponeToCaller(body, index, function, error)), out _);
        _remap.Bindings = bindings;
        _depth = depth;
        _usedComptime = true;
        return result ?? _builder.UndefConstant(type);
    }

    private ConstId? Cached(FunctionId function, ComptimeEvaluator evaluator, out string? identity)
    {
        identity = null;
        if (_facts?.ComptimeCache is not { } directory)
        {
            return evaluator.Evaluate(function);
        }

        identity = new ComptimeIdentity(_destination, _facts, this, PendingInitializer, _identities).Of(function);
        if (identity is null || _diagnostics.HasError)
        {
            return evaluator.Evaluate(function);
        }

        var cache = new ComptimeCache(directory);
        var codec = new ComptimeResultCodec(_destination);
        if (Stored(cache, codec, identity) is { } found)
        {
            return found;
        }

        using IDisposable? exclusive = cache.Lock(identity);
        if (Stored(cache, codec, identity) is { } computed)
        {
            return computed;
        }

        int globals = _destination.Globals.Count;
        int diagnostics = _diagnostics.Items.Count;
        int reflections = _reflections;
        int uninitialized = _uninitialized.Count;
        ConstId? result = evaluator.Evaluate(function);
        bool alone = _uninitialized.Count == uninitialized;
        if (result is { } value && _diagnostics.Items.Count == diagnostics && _reflections == reflections
            && codec.Encode(value, alone ? globals : int.MaxValue, Materializer.HeapKeyPrefix) is { } payload)
        {
            cache.Write(identity, payload);
        }

        return result;
    }

    private static ConstId? Stored(ComptimeCache cache, ComptimeResultCodec codec, string identity) =>
        cache.Read(identity) is { } entry ? codec.Decode(entry, Materializer.HeapKeyPrefix) : null;

    private FunctionId? PendingInitializer(GlobalId global)
    {
        if (!_uninitialized.TryGetValue(global.Index, out (FunctionId Function, IReadOnlyList<TypeId> TypeArguments) pending))
        {
            return null;
        }

        Dictionary<int, TypeId>? bindings = _remap.Bindings;
        int depth = _depth;
        FunctionId initializer = Reach(pending.Function, pending.TypeArguments);
        DrainPending();
        _remap.Bindings = bindings;
        _depth = depth;
        return initializer;
    }

    private void Initialize(GlobalId global)
    {
        _evaluating.Add(global.Index);
        (FunctionId function, IReadOnlyList<TypeId> typeArguments) = _uninitialized[global.Index];
        FunctionId initializer = Reach(function, typeArguments);
        DrainPending();
        string? identity = null;
        ConstId? result = _diagnostics.HasError
            ? null
            : Cached(initializer, Evaluator(), out identity);
        if (result is not null && identity is not null)
        {
            _identities[global.Index] = identity;
        }

        if (result is null)
        {
            _failed.Add(global.Index);
        }

        GlobalDecl declaration = _destination.Globals[global.Index];
        _destination.Globals[global.Index] = declaration with { Initializer = result ?? _builder.UndefConstant(declaration.Type) };
        _uninitialized.Remove(global.Index);
        _evaluating.Remove(global.Index);
    }
}
