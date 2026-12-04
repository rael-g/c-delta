using CDelta.Diagnostics;
using CDelta.Ir;

namespace CDelta.Core;

public static class AllocationPanicPass
{
    public static void Run(Module module, DiagnosticBag diagnostics) => new Walk(module, diagnostics).Run();

    private sealed class Walk(Module module, DiagnosticBag diagnostics)
    {
        private readonly HashSet<Location> _reported = [];

        public void Run()
        {
            for (int i = 0; i < module.Functions.Count; i++)
            {
                FunctionDecl function = module.Functions[i];
                if (function.Linkage == LinkageKind.Export)
                {
                    Function(i, function.Span);
                }

                if (module.Bodies[i] is { } body && !IrTypes.PanicsOnAllocation(module, function))
                {
                    Body(body, function.Span);
                }
            }

            foreach (GlobalDecl global in module.Globals)
            {
                if (!global.Initializer.IsNone)
                {
                    Constant(global.Initializer.Index, global.Span);
                }
            }
        }

        private void Body(Body body, SourceSpan fallback)
        {
            foreach (Block block in body.Blocks)
            {
                foreach (StatementId id in block.Statements)
                {
                    Statement statement = body.Statements[id.Index];
                    if (statement.Rvalue.IsNone)
                    {
                        if (!statement.Operand.IsNone)
                        {
                            Operand(body, statement.Operand, Or(statement.Span, fallback));
                        }

                        continue;
                    }

                    SourceSpan span = Or(statement.Span, fallback);
                    Rvalue rvalue = body.Rvalues[statement.Rvalue.Index];
                    if (rvalue.Kind == RvalueKind.ClosureMake || rvalue is { Kind: RvalueKind.Call, Callee: CalleeKind.Direct })
                    {
                        Function(rvalue.CalleeId, span);
                    }

                    if (rvalue.Kind == RvalueKind.DynMake)
                    {
                        Impl(rvalue.Aux, span);
                    }

                    foreach (OperandId operand in Operands(body, rvalue))
                    {
                        Operand(body, operand, span);
                    }
                }

                if (block.Terminator is { Operand.IsNone: false } terminator)
                {
                    Operand(body, terminator.Operand, Or(terminator.Span, fallback));
                }
            }
        }

        private static IEnumerable<OperandId> Operands(Body body, Rvalue rvalue)
        {
            if (!rvalue.A.IsNone)
            {
                yield return rvalue.A;
            }

            if (!rvalue.B.IsNone)
            {
                yield return rvalue.B;
            }

            for (int i = 0; i < rvalue.Args.Count && rvalue.Kind is RvalueKind.Call or RvalueKind.Aggregate or RvalueKind.Intrinsic; i++)
            {
                yield return body.Args[rvalue.Args.Start + i];
            }
        }

        private static SourceSpan Or(SourceSpan span, SourceSpan fallback) => span.IsNone ? fallback : span;

        private void Operand(Body body, OperandId id, SourceSpan span)
        {
            Operand operand = body.Operands[id.Index];
            if (operand.Kind == OperandKind.FnRef)
            {
                Function(operand.A, span);
            }
            else if (operand.Kind == OperandKind.Const)
            {
                Constant(operand.A, span);
            }
        }

        private void Constant(int index, SourceSpan span)
        {
            ConstNode node = module.Constants[index];
            if (node.Kind == ConstKind.Function)
            {
                Function((int)node.Value, span);
            }
            else if (node.Kind == ConstKind.Dyn)
            {
                Impl((int)node.Value, span);
            }

            if (node.Kind is ConstKind.Aggregate or ConstKind.Dyn)
            {
                foreach (int item in module.TypeLists[node.Items.Index])
                {
                    Constant(item, span);
                }
            }
        }

        private void Impl(int index, SourceSpan span)
        {
            ImplDecl impl = module.Impls[index];
            for (int i = 0; i < impl.Methods.Count; i++)
            {
                Function(module.ImplMethods[impl.Methods.Start + i].Function.Index, span);
            }
        }

        private void Function(int index, SourceSpan span)
        {
            if (!IrTypes.PanicsOnAllocation(module, module.Functions[index]))
            {
                return;
            }

            string path = span.IsNone ? module.Name : module.Sources[span.File.Index].FullPath;
            var location = new Location(path, span.Line, span.Column);
            if (_reported.Add(location))
            {
                diagnostics.Add(DiagnosticCode.CD2011, location);
            }
        }
    }
}
