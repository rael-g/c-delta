using CDelta.Diagnostics;
using CDelta.Ir;

namespace CDelta.Core.Comptime;

public sealed class ComptimeEvaluator(Module module, Target target, IComptimeHost host, DiagnosticBag diagnostics, BuildFacts? facts = null)
{
    private readonly TypeLayouts _layouts = new(module, target);

    internal ConstId? TryFold(Body body, RvalueId rvalue, TypeId type, SafetyOverride safety, SourceSpan span)
    {
        var interpreter = new Interpreter(module, target, _layouts, host, Interpreter.DefaultQuota, facts);
        try
        {
            Value result = interpreter.Pure(body, rvalue, safety, span);
            return new Materializer(module, target, _layouts, interpreter, false).Materialize(result, type, span);
        }
        catch (ComptimeError error) when (error.Code is DiagnosticCode.CD4008 or DiagnosticCode.CD4011 or DiagnosticCode.CD4014)
        {
            Report(error);
            return module.Constant(new ConstNode(ConstKind.Undef, type, 0, BytesId.None, TypeListId.None));
        }
        catch (ComptimeError)
        {
            return null;
        }
    }

    internal PartialFrame Partial(Body body, SafetyOverride safety)
    {
        var interpreter = new Interpreter(module, target, _layouts, host, Interpreter.DefaultQuota, facts);
        return new PartialFrame(module, body, safety, interpreter, new Materializer(module, target, _layouts, interpreter, false), host);
    }

    public ConstId? Evaluate(FunctionId function, int quota = Interpreter.DefaultQuota)
    {
        var interpreter = new Interpreter(module, target, _layouts, host, quota, facts);
        FunctionDecl declaration = module.Functions[function.Index];
        try
        {
            Value result = interpreter.Call(function, [], declaration.Span);
            return new Materializer(module, target, _layouts, interpreter, true).Materialize(result, declaration.Return, declaration.Span);
        }
        catch (ComptimeAbort)
        {
            return null;
        }
        catch (ComptimeError error)
        {
            Report(error);
            return null;
        }
    }

    internal void Report(ComptimeError error)
    {
        string path = error.Span.IsNone ? module.Name : module.Sources[error.Span.File.Index].FullPath;
        diagnostics.Add(error.Code, new Location(path, error.Span.Line, error.Span.Column), new Note(null, error.Message));
    }
}
