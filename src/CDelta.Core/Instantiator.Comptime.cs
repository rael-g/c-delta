using CDelta.Core.Comptime;
using CDelta.Diagnostics;
using CDelta.Ir;

namespace CDelta.Core;

public sealed partial class Instantiator : IComptimeHost
{
    private const string InitializerCycle = "the initializers read each other in a cycle";

    private readonly Target? _target;
    private readonly Dictionary<int, FunctionId> _uninitialized = [];
    private readonly HashSet<int> _evaluating = [];
    private readonly HashSet<int> _failed = [];
    private readonly List<FunctionId> _rootInstances = [];
    private bool _usedComptime;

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

    string? IComptimeHost.EmbeddedFile(string path, SourceSpan span) => null;

    private void EvaluateInitializers()
    {
        while (_uninitialized.Count > 0)
        {
            Initialize(new GlobalId(_uninitialized.Keys.Min()));
            _usedComptime = true;
        }

        if (_usedComptime && !_diagnostics.HasError)
        {
            ReachabilityCleanup.Run(_destination, _rootInstances);
        }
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

    private bool IsComptimeOnly(TypeId type) => IrTypes.IsComptimeOnly(_destination.Types[type.Index].Kind);

    private void Report(DiagnosticCode code, SourceSpan span, SourceSpan fallback)
    {
        SourceSpan at = span.IsNone ? fallback : span;
        string path = at.IsNone ? _source.Name : _source.Sources[at.File.Index].FullPath;
        _diagnostics.Add(code, new Location(path, at.Line, at.Column));
    }

    private ConstId EvaluateRegion(Body body, Body source, int index)
    {
        Rvalue rvalue = source.Rvalues[index];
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
            : new ComptimeEvaluator(_destination, _target ?? throw new InvalidOperationException("comptime needs a target"), this, _diagnostics).Evaluate(region);
        _remap.Bindings = bindings;
        _depth = depth;
        _usedComptime = true;
        return result ?? _builder.UndefConstant(type);
    }

    private void Initialize(GlobalId global)
    {
        _evaluating.Add(global.Index);
        FunctionId initializer = Reach(_uninitialized[global.Index], []);
        DrainPending();
        ConstId? result = _diagnostics.HasError
            ? null
            : new ComptimeEvaluator(_destination, _target ?? throw new InvalidOperationException("comptime needs a target"), this, _diagnostics).Evaluate(initializer);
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
