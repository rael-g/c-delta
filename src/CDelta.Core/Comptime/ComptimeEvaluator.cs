using CDelta.Diagnostics;
using CDelta.Ir;

namespace CDelta.Core.Comptime;

public sealed class ComptimeEvaluator(Module module, Target target, IComptimeHost host, DiagnosticBag diagnostics)
{
    private readonly TypeLayouts _layouts = new(module, target);

    internal ConstId? TryFold(Body body, RvalueId rvalue, TypeId type)
    {
        var interpreter = new Interpreter(module, target, _layouts, host, Interpreter.DefaultQuota);
        try
        {
            Value result = interpreter.Pure(body, rvalue);
            return new Materializer(module, target, _layouts, interpreter).Materialize(result, type, SourceSpan.None);
        }
        catch (ComptimeError)
        {
            return null;
        }
    }

    public ConstId? Evaluate(FunctionId function, int quota = Interpreter.DefaultQuota)
    {
        var interpreter = new Interpreter(module, target, _layouts, host, quota);
        FunctionDecl declaration = module.Functions[function.Index];
        try
        {
            Value result = interpreter.Call(function, [], declaration.Span);
            return new Materializer(module, target, _layouts, interpreter).Materialize(result, declaration.Return, declaration.Span);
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

    private void Report(ComptimeError error)
    {
        string path = error.Span.IsNone ? module.Name : module.Sources[error.Span.File.Index].FullPath;
        diagnostics.Add(error.Code, new Location(path, error.Span.Line, error.Span.Column), new Note(null, error.Message));
    }
}
