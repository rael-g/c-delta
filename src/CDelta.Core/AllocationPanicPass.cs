using CDelta.Diagnostics;
using CDelta.Ir;

namespace CDelta.Core;

public static class AllocationPanicPass
{
    public static void Run(Module module, DiagnosticBag diagnostics)
    {
        var reported = new HashSet<Location>();
        for (int i = 0; i < module.Functions.Count; i++)
        {
            Body? body = module.Bodies[i];
            if (body is null)
            {
                continue;
            }

            foreach (Block block in body.Blocks)
            {
                foreach (StatementId id in block.Statements)
                {
                    Statement statement = body.Statements[id.Index];
                    if (statement.Rvalue.IsNone
                        || body.Rvalues[statement.Rvalue.Index] is not { Kind: RvalueKind.Call, Callee: CalleeKind.Direct } call
                        || !IrTypes.PanicsOnAllocation(module, module.Functions[call.CalleeId]))
                    {
                        continue;
                    }

                    string path = statement.Span.IsNone ? module.Name : module.Sources[statement.Span.File.Index].FullPath;
                    var location = new Location(path, statement.Span.Line, statement.Span.Column);
                    if (reported.Add(location))
                    {
                        diagnostics.Add(DiagnosticCode.CD2011, location);
                    }
                }
            }
        }
    }
}
