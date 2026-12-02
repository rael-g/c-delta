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
        if (_uninitialized.Count == 0)
        {
            return;
        }

        int functions = _destination.Functions.Count;
        int globals = _destination.Globals.Count;
        int impls = _destination.Impls.Count;
        foreach (int index in _uninitialized.Keys.Order().ToList())
        {
            if (_uninitialized.ContainsKey(index))
            {
                Initialize(new GlobalId(index));
            }
        }

        DiscardComptimeOnly(functions, globals, impls);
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

    private void DiscardComptimeOnly(int functions, int globals, int impls)
    {
        for (int i = _destination.Functions.Count - 1; i >= functions; i--)
        {
            _destination.FunctionsByKey.Remove(_destination.Text(_destination.Functions[i].Key));
            _destination.Functions.RemoveAt(i);
            _destination.Bodies.RemoveAt(i);
        }

        for (int i = _destination.Globals.Count - 1; i >= globals; i--)
        {
            _destination.GlobalsByKey.Remove(_destination.Text(_destination.Globals[i].Key));
            _destination.Globals.RemoveAt(i);
        }

        _destination.Impls.RemoveRange(impls, _destination.Impls.Count - impls);
    }
}
