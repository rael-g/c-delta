using CDelta.Diagnostics;
using CDelta.Ir;

namespace CDelta.Core;

public static class TestReferencePass
{
    public static void Run(Module module, IReadOnlyList<string> directories, DiagnosticBag diagnostics)
    {
        if (directories.Count > 0)
        {
            new Walk(module, directories, diagnostics).Run();
        }
    }

    private sealed class Walk(Module module, IReadOnlyList<string> directories, DiagnosticBag diagnostics)
    {
        private readonly HashSet<Location> _reported = [];

        public void Run()
        {
            for (int i = 0; i < module.Functions.Count; i++)
            {
                if (module.Bodies[i] is { } body && !Declared(module.Functions[i].Span))
                {
                    Body(body, module.Functions[i].Span);
                }
            }
        }

        private bool Declared(SourceSpan span)
        {
            if (span.IsNone)
            {
                return false;
            }

            string path = module.Sources[span.File.Index].FullPath;
            return directories.Any(directory => path.StartsWith(directory, StringComparison.Ordinal));
        }

        private void Body(Body body, SourceSpan fallback)
        {
            foreach (Block block in body.Blocks)
            {
                foreach (StatementId id in block.Statements)
                {
                    Statement statement = body.Statements[id.Index];
                    SourceSpan span = statement.Span.IsNone ? fallback : statement.Span;
                    if (statement.Rvalue.IsNone)
                    {
                        Operand(body, statement.Operand, span);
                        continue;
                    }

                    Rvalue rvalue = body.Rvalues[statement.Rvalue.Index];
                    if (rvalue.Kind == RvalueKind.ClosureMake || rvalue is { Kind: RvalueKind.Call, Callee: CalleeKind.Direct })
                    {
                        Reference(rvalue.CalleeId, span);
                    }

                    Operand(body, rvalue.A, span);
                    Operand(body, rvalue.B, span);
                    for (int i = 0; i < rvalue.Args.Count && rvalue.Kind is RvalueKind.Call or RvalueKind.Aggregate or RvalueKind.Intrinsic; i++)
                    {
                        Operand(body, body.Args[rvalue.Args.Start + i], span);
                    }
                }
            }
        }

        private void Operand(Body body, OperandId id, SourceSpan span)
        {
            if (!id.IsNone && body.Operands[id.Index] is { Kind: OperandKind.FnRef } operand)
            {
                Reference(operand.A, span);
            }
        }

        private void Reference(int function, SourceSpan span)
        {
            if (!Declared(module.Functions[function].Span))
            {
                return;
            }

            string path = span.IsNone ? module.Name : module.Sources[span.File.Index].FullPath;
            var location = new Location(path, span.Line, span.Column);
            if (_reported.Add(location))
            {
                diagnostics.Add(DiagnosticCode.CD0014, location);
            }
        }
    }
}
