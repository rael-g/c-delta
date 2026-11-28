using CDelta.Diagnostics;
using CDelta.Ir;

namespace CDelta.Core;

public static class InterruptPass
{
    private const int IrqKind = 0;
    private const int MachineKind = 1;
    private const int SupervisorKind = 2;

    public static void Run(Module module, string triple, DiagnosticBag diagnostics)
    {
        foreach (FunctionDecl function in module.Functions)
        {
            if (IrTypes.InterruptKindOf(module, function) is not { } kind || Supports(triple, kind))
            {
                continue;
            }

            string path = function.Span.IsNone ? module.Name : module.Sources[function.Span.File.Index].FullPath;
            diagnostics.Add(
                DiagnosticCode.CD6013,
                new Location(path, function.Span.Line, function.Span.Column),
                new Note(null, "the interrupt kind of " + module.Text(function.Name) + " does not exist on " + triple));
        }
    }

    private static bool Supports(string triple, int kind) => kind switch
    {
        IrqKind => triple.StartsWith("thumb", StringComparison.Ordinal),
        MachineKind or SupervisorKind => triple.StartsWith("riscv32", StringComparison.Ordinal),
        _ => false,
    };
}
