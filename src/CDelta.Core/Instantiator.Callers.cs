using CDelta.Core.Comptime;
using CDelta.Diagnostics;
using CDelta.Ir;

namespace CDelta.Core;

public sealed partial class Instantiator
{
    private readonly Dictionary<int, List<(FunctionId Caller, SourceSpan Span)>> _callers = [];
    private readonly List<(FunctionId Function, SourceSpan Span, string Message, SourceSpan Origin)> _postponed = [];
    private readonly HashSet<(SourceSpan Span, string Message)> _reportedAtCaller = [];
    private FunctionId _current = FunctionId.None;

    private void RecordCall(FunctionId callee, SourceSpan span)
    {
        if (_current.IsNone)
        {
            return;
        }

        if (!_callers.TryGetValue(callee.Index, out List<(FunctionId Caller, SourceSpan Span)>? known))
        {
            known = [];
            _callers.Add(callee.Index, known);
        }

        known.Add((_current, span));
    }

    private bool PostponeToCaller(Body body, int rvalue, FunctionId region, ComptimeError error)
    {
        if (error.Code != DiagnosticCode.CD4004 || _current.IsNone || !IrTypes.ReportsCompileErrorsAtCaller(_destination, _destination.Functions[region.Index]))
        {
            return false;
        }

        SourceSpan site = body.Statements.FirstOrDefault(statement => statement.Rvalue.Index == rvalue && !statement.Rvalue.IsNone).Span;
        _postponed.Add((_current, site, error.Message, error.Origin ?? error.Span));
        return true;
    }

    private void ReportPostponed()
    {
        foreach ((FunctionId function, SourceSpan span, string message, SourceSpan origin) in _postponed)
        {
            ReportAtCaller(function, span, message, origin, []);
        }
    }

    private void ReportAtCaller(FunctionId function, SourceSpan span, string message, SourceSpan origin, HashSet<int> visited)
    {
        FunctionDecl declaration = _destination.Functions[function.Index];
        if (IrTypes.ReportsCompileErrorsAtCaller(_destination, declaration) && _callers.TryGetValue(function.Index, out List<(FunctionId Caller, SourceSpan Span)>? callers))
        {
            if (visited.Add(function.Index))
            {
                foreach ((FunctionId caller, SourceSpan site) in callers)
                {
                    ReportAtCaller(caller, site, message, origin, visited);
                }
            }

            return;
        }

        SourceSpan at = span.IsNone ? declaration.Span : span;
        if (_reportedAtCaller.Add((at, message)))
        {
            Note note = new(at == origin ? null : LocationOf(origin), message);
            _diagnostics.Add(DiagnosticCode.CD4004, LocationOf(at), note);
        }
    }

    private Location LocationOf(SourceSpan span) =>
        new(span.IsNone ? _source.Name : _source.Sources[span.File.Index].FullPath, span.Line, span.Column);
}
