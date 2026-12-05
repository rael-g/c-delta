using CDelta.Core.Comptime;
using CDelta.Diagnostics;
using CDelta.Ir;

namespace CDelta.Core;

public sealed partial class Instantiator
{
    private readonly Dictionary<int, List<(FunctionId Caller, SourceSpan Span)>> _callers = [];
    private readonly List<(FunctionId Function, SourceSpan Span, string Message, SourceSpan Origin, Location? Target)> _postponed = [];
    private readonly HashSet<(SourceSpan Span, string Message)> _reportedAtCaller = [];
    private readonly Dictionary<(string Path, int Line, int Column, string Message), List<SourceSpan>> _targeted = [];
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
        _postponed.Add((_current, site, error.Message, error.Origin ?? error.Span, error.Target));
        return true;
    }

    private void ReportPostponed()
    {
        foreach ((FunctionId function, SourceSpan span, string message, SourceSpan origin, Location? target) in _postponed)
        {
            ReportAtCaller(function, span, message, origin, target, []);
        }
    }

    private void ReportAtCaller(FunctionId function, SourceSpan span, string message, SourceSpan origin, Location? target, HashSet<int> visited)
    {
        FunctionDecl declaration = _destination.Functions[function.Index];
        if (IrTypes.ReportsCompileErrorsAtCaller(_destination, declaration) && _callers.TryGetValue(function.Index, out List<(FunctionId Caller, SourceSpan Span)>? callers))
        {
            if (visited.Add(function.Index))
            {
                foreach ((FunctionId caller, SourceSpan site) in callers)
                {
                    ReportAtCaller(caller, site, message, origin, target, visited);
                }
            }

            return;
        }

        SourceSpan at = span.IsNone ? declaration.Span : span;
        if (target is { } place)
        {
            (string, int, int, string) key = (place.Path, place.Line, place.Column, message);
            if (!_targeted.TryGetValue(key, out List<SourceSpan>? sites))
            {
                sites = [];
                _targeted.Add(key, sites);
            }

            if (!sites.Contains(at))
            {
                sites.Add(at);
            }

            return;
        }

        if (_reportedAtCaller.Add((at, message)))
        {
            Note note = new(at == origin ? null : LocationOf(origin), message);
            _diagnostics.Add(DiagnosticCode.CD4004, LocationOf(at), note);
        }
    }

    private void ReportTargeted()
    {
        foreach (((string path, int line, int column, string message), List<SourceSpan> sites) in _targeted)
        {
            _diagnostics.Add(
                DiagnosticCode.CD4004,
                new Location(path, line, column),
                [new Note(null, message), .. sites.Select(site => new Note(LocationOf(site), ComptimeEvaluator.CalledFromHere))]);
        }
    }

    private Location LocationOf(SourceSpan span) =>
        new(span.IsNone ? _source.Name : _source.Sources[span.File.Index].FullPath, span.Line, span.Column);
}
