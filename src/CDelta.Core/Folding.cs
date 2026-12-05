using CDelta.Core.Comptime;
using CDelta.Ir;

namespace CDelta.Core;

internal static class Folding
{
    public static void Fold(Module module, Body body, ComptimeEvaluator? evaluator, SafetyOverride safety, IReadOnlySet<int> comptimeLocals, Dictionary<int, int> origins, UnrollQuota quota, Func<int, ConstId> region)
    {
        var builder = new ModuleBuilder(module);
        var known = new Dictionary<int, ConstId>();
        bool changed = true;
        bool unrolled = false;
        while (changed)
        {
            changed = FoldTypeTests(module, builder, body);
            Dictionary<int, StatementId> single = SingleAssignments(body);
            foreach ((int local, StatementId id) in single)
            {
                if (known.ContainsKey(local)
                    || (body.Locals[local].Kind != LocalKind.Temp && !comptimeLocals.Contains(local) && !IsComptimeLocal(module, body, local)))
                {
                    continue;
                }

                if (ValueOf(module, body, evaluator, safety, body.Statements[id.Index], body.Locals[local].Type) is { } value)
                {
                    known.Add(local, value);
                    Settle(body, body.Statements[id.Index].Rvalue, value);
                    changed = true;
                }
            }

            changed |= Substitute(body, known);
            if (FoldBranches(module, body))
            {
                RemoveUnreachable(body);
                changed = true;
            }

            if (!changed)
            {
                changed = EvaluateRegion(module, body, region);
            }

            if (!changed && evaluator is not null && Unroller.UnrollOne(module, body, evaluator, safety, origins, quota))
            {
                RemoveUnreachable(body);
                unrolled = changed = true;
            }
        }

        EraseComptimeLocals(module, builder, body, known);
        EraseUnusedComptimeLocals(module, builder, body, unrolled);
    }

    private static void Settle(Body body, RvalueId id, ConstId value)
    {
        Rvalue rvalue = body.Rvalues[id.Index];
        if (rvalue.Kind == RvalueKind.Use)
        {
            return;
        }

        body.Operands.Add(new Operand(OperandKind.Const, value.Index));
        body.Rvalues[id.Index] = rvalue with { Kind = RvalueKind.Use, Op = 0, A = new OperandId(body.Operands.Count - 1), B = OperandId.None, Args = IdRange.Empty, Place = PlaceId.None, Aux = 0 };
    }

    private static bool EvaluateRegion(Module module, Body body, Func<int, ConstId> region)
    {
        foreach (Block block in body.Blocks)
        {
            for (int i = 0; i < block.Statements.Count; i++)
            {
                Statement statement = body.Statements[block.Statements[i].Index];
                if (statement.Rvalue.IsNone || body.Rvalues[statement.Rvalue.Index] is not { Kind: RvalueKind.Comptime } rvalue
                    || !Enumerable.Range(rvalue.Args.Start, rvalue.Args.Count).All(index => IsConstant(body, body.Args[index])))
                {
                    continue;
                }

                ConstId result = region(statement.Rvalue.Index);
                body.Operands.Add(new Operand(OperandKind.Const, result.Index));
                body.Rvalues[statement.Rvalue.Index] = rvalue with { Kind = RvalueKind.Use, A = new OperandId(body.Operands.Count - 1), Args = IdRange.Empty, Aux = 0 };
                if (module.Types[module.Constants[result.Index].Type.Index].Kind == TypeKind.Void)
                {
                    block.Statements.RemoveAt(i);
                }

                return true;
            }
        }

        return false;
    }

    private static bool IsComptimeLocal(Module module, Body body, int local) =>
        IrTypes.IsComptimeOnly(module.Types[body.Locals[local].Type.Index].Kind);

    private static void EraseComptimeLocals(Module module, ModuleBuilder builder, Body body, Dictionary<int, ConstId> known)
    {
        foreach (int local in known.Keys.Where(local => IsComptimeLocal(module, body, local)))
        {
            foreach (Block block in body.Blocks)
            {
                block.Statements.RemoveAll(id => body.Statements[id.Index] is { Kind: StatementKind.Assign } statement
                    && body.Places[statement.Place.Index] is { Base: PlaceBase.Local } place && place.Id == local);
            }

            body.Locals[local] = body.Locals[local] with { Type = builder.Primitive(TypeKind.Bool) };
        }
    }

    private static bool DropUnreadViews(Module module, Body body)
    {
        var read = new HashSet<int>(Enumerable.Range(0, body.Blocks.Count).SelectMany(block => LocalUses.Of(body, block).Read));
        bool dropped = false;
        foreach (Block block in body.Blocks)
        {
            dropped |= block.Statements.RemoveAll(id => IsUnreadView(module, body, body.Statements[id.Index], read)) > 0;
        }

        return dropped;
    }

    private static bool IsUnreadView(Module module, Body body, Statement statement, HashSet<int> read)
    {
        if (statement.Kind != StatementKind.Assign || body.Places[statement.Place.Index] is not { Base: PlaceBase.Local, Projections.Count: 0 } target
            || read.Contains(target.Id) || body.Locals[target.Id].Kind != LocalKind.Temp)
        {
            return false;
        }

        Rvalue rvalue = body.Rvalues[statement.Rvalue.Index];
        return rvalue.Kind == RvalueKind.Cast && body.Operands[rvalue.A.Index] is { Kind: OperandKind.Copy } source
            && body.Places[source.A] is { Base: PlaceBase.Local } from
            && IrTypes.ContainsComptimeOnly(module, body.Locals[from.Id].Type);
    }

    private static void EraseUnusedComptimeLocals(Module module, ModuleBuilder builder, Body body, bool dropWrites)
    {
        bool changed = true;
        var erased = new HashSet<int>();
        while (changed)
        {
            changed = DropUnreadViews(module, body);
            var used = new HashSet<int>(Enumerable.Range(0, body.Blocks.Count)
                .Select(block => LocalUses.Of(body, block))
                .SelectMany(uses => dropWrites ? uses.Read : uses.All));
            for (int local = 0; local < body.Locals.Count; local++)
            {
                if (erased.Contains(local) || used.Contains(local) || body.Locals[local].Kind == LocalKind.Param
                    || !IrTypes.ContainsComptimeOnly(module, body.Locals[local].Type))
                {
                    continue;
                }

                foreach (Block block in body.Blocks)
                {
                    block.Statements.RemoveAll(id => body.Statements[id.Index] is { Place.IsNone: false } statement
                        && body.Places[statement.Place.Index] is { Base: PlaceBase.Local } place && place.Id == local);
                }

                erased.Add(local);
                changed = true;
            }
        }

        foreach (int local in erased)
        {
            body.Locals[local] = body.Locals[local] with { Type = builder.Primitive(TypeKind.Bool) };
        }
    }

    public static IEnumerable<BlockId> Targets(Body body, Terminator terminator)
    {
        switch (terminator.Kind)
        {
            case TermKind.Goto:
                yield return terminator.Then;
                break;
            case TermKind.Branch:
                yield return terminator.Then;
                yield return terminator.Else;
                break;
            case TermKind.Switch:
                for (int i = 0; i < terminator.Cases.Count; i++)
                {
                    yield return body.SwitchCases[terminator.Cases.Start + i].Target;
                }

                yield return terminator.Else;
                break;
        }
    }

    private static bool FoldTypeTests(Module module, ModuleBuilder builder, Body body)
    {
        TypeId boolean = builder.Primitive(TypeKind.Bool);
        bool folded = false;
        for (int i = 0; i < body.Rvalues.Count; i++)
        {
            Rvalue rvalue = body.Rvalues[i];
            if (rvalue.Kind != RvalueKind.Binop || (BinOp)rvalue.Op is not (BinOp.Eq or BinOp.Ne)
                || !TryTypeOf(module, body, rvalue.A, out Int128 left) || !TryTypeOf(module, body, rvalue.B, out Int128 right))
            {
                continue;
            }

            bool value = (left == right) == ((BinOp)rvalue.Op == BinOp.Eq);
            body.Operands.Add(new Operand(OperandKind.Const, builder.BoolConstant(boolean, value).Index));
            body.Rvalues[i] = rvalue with { Kind = RvalueKind.Use, Op = 0, A = new OperandId(body.Operands.Count - 1), B = OperandId.None };
            folded = true;
        }

        return folded;
    }

    private static bool TryTypeOf(Module module, Body body, OperandId operand, out Int128 type)
    {
        type = 0;
        Operand item = body.Operands[operand.Index];
        if (item.Kind != OperandKind.Const || module.Constants[item.A].Kind != ConstKind.Type)
        {
            return false;
        }

        type = module.Constants[item.A].Value;
        return true;
    }

    private static Dictionary<int, StatementId> SingleAssignments(Body body)
    {
        var writes = new Dictionary<int, int>();
        var assigned = new Dictionary<int, StatementId>();
        foreach (Block block in body.Blocks)
        {
            foreach (StatementId id in block.Statements)
            {
                Statement statement = body.Statements[id.Index];
                if (!statement.Rvalue.IsNone && body.Rvalues[statement.Rvalue.Index] is { Kind: RvalueKind.Addr or RvalueKind.Slice } taking
                    && body.Places[taking.Place.Index] is { Base: not PlaceBase.Global } taken)
                {
                    writes[taken.Id] = writes.GetValueOrDefault(taken.Id) + 2;
                }

                if (statement.Kind != StatementKind.Assign || body.Places[statement.Place.Index] is not { Base: PlaceBase.Local } place)
                {
                    continue;
                }

                writes[place.Id] = writes.GetValueOrDefault(place.Id) + (place.Projections.Count == 0 ? 1 : 2);
                assigned[place.Id] = id;
            }
        }

        return assigned
            .Where(pair => writes[pair.Key] == 1 && body.Locals[pair.Key].Kind != LocalKind.Param)
            .ToDictionary(pair => pair.Key, pair => pair.Value);
    }

    private static ConstId? ValueOf(Module module, Body body, ComptimeEvaluator? evaluator, SafetyOverride safety, Statement statement, TypeId type)
    {
        RvalueId id = statement.Rvalue;
        Rvalue rvalue = body.Rvalues[id.Index];
        if (rvalue.Kind == RvalueKind.Use)
        {
            Operand operand = body.Operands[rvalue.A.Index];
            return operand.Kind == OperandKind.Const && module.Constants[operand.A].Type == type ? new ConstId(operand.A) : null;
        }

        bool pure = rvalue.Kind switch
        {
            RvalueKind.Binop => IsConstant(body, rvalue.A) && IsConstant(body, rvalue.B),
            RvalueKind.Unop or RvalueKind.Cast => IsConstant(body, rvalue.A),
            RvalueKind.SizeOf or RvalueKind.AlignOf => true,
            RvalueKind.Intrinsic => (module.Strings[rvalue.Aux].StartsWith(IrTyper.TypeInfoPrefix, StringComparison.Ordinal)
                    || module.Strings[rvalue.Aux] is IrTyper.MethodInfoAsIntrinsic or IrTyper.AttributeIsIntrinsic
                    || module.Strings[rvalue.Aux].StartsWith(IrTyper.BuiltinPrefix, StringComparison.Ordinal)
                    || module.Strings[rvalue.Aux] == IrTyper.EmbedIntrinsic)
                && Enumerable.Range(rvalue.Args.Start, rvalue.Args.Count).All(index => IsConstant(body, body.Args[index])),
            _ => false,
        };
        TypeKind kind = IrTypes.ScalarKind(module, type);
        bool scalar = kind == TypeKind.Bool || IrTypes.IsInteger(kind) || IrTypes.IsFloat(kind) || IrTypes.IsComptimeOnly(kind)
            || rvalue.Kind == RvalueKind.Intrinsic;
        return pure && scalar ? evaluator?.TryFold(body, id, type, safety, statement.Span) : null;
    }

    private static bool IsConstant(Body body, OperandId operand) => body.Operands[operand.Index].Kind == OperandKind.Const;

    private static bool Substitute(Body body, Dictionary<int, ConstId> known)
    {
        bool changed = false;
        for (int i = 0; i < body.Operands.Count; i++)
        {
            Operand operand = body.Operands[i];
            if (operand.Kind == OperandKind.Copy
                && body.Places[operand.A] is { Base: PlaceBase.Local, Projections.Count: 0 } place
                && known.TryGetValue(place.Id, out ConstId value))
            {
                body.Operands[i] = new Operand(OperandKind.Const, value.Index);
                changed = true;
            }
        }

        return changed;
    }

    private static bool FoldBranches(Module module, Body body)
    {
        bool folded = false;
        for (int i = 0; i < body.Blocks.Count; i++)
        {
            if (body.Blocks[i].Terminator is not { Kind: TermKind.Branch or TermKind.Switch } terminator
                || body.Operands[terminator.Operand.Index] is not { Kind: OperandKind.Const } operand)
            {
                continue;
            }

            ConstNode subject = module.Constants[operand.A];
            BlockId target;
            if (terminator.Kind == TermKind.Branch)
            {
                if (subject.Kind != ConstKind.Bool)
                {
                    continue;
                }

                target = subject.Value != 0 ? terminator.Then : terminator.Else;
            }
            else
            {
                if (subject.Kind != ConstKind.Int)
                {
                    continue;
                }

                target = terminator.Else;
                for (int j = 0; j < terminator.Cases.Count; j++)
                {
                    SwitchCase item = body.SwitchCases[terminator.Cases.Start + j];
                    if (module.Constants[item.Value.Index].Value == subject.Value)
                    {
                        target = item.Target;
                    }
                }
            }

            body.Blocks[i] = body.Blocks[i] with
            {
                Terminator = terminator with { Kind = TermKind.Goto, Operand = OperandId.None, Then = target, Else = BlockId.None, Cases = IdRange.Empty },
            };
            folded = true;
        }

        return folded;
    }

    private static void RemoveUnreachable(Body body)
    {
        bool[] reached = new bool[body.Blocks.Count];
        var pending = new Stack<int>();
        pending.Push(0);
        while (pending.Count > 0)
        {
            int index = pending.Pop();
            if (reached[index])
            {
                continue;
            }

            reached[index] = true;
            if (body.Blocks[index].Terminator is not { } terminator)
            {
                continue;
            }

            foreach (BlockId target in Targets(body, terminator))
            {
                pending.Push(target.Index);
            }
        }

        int[] renumbered = new int[reached.Length];
        var kept = new List<Block>();
        for (int i = 0; i < reached.Length; i++)
        {
            renumbered[i] = kept.Count;
            if (reached[i])
            {
                kept.Add(body.Blocks[i]);
            }
        }

        BlockId Map(BlockId block) => block.IsNone ? block : new BlockId(renumbered[block.Index]);
        for (int i = 0; i < kept.Count; i++)
        {
            if (kept[i].Terminator is { } terminator)
            {
                kept[i] = kept[i] with { Terminator = terminator with { Then = Map(terminator.Then), Else = Map(terminator.Else) } };
            }
        }

        for (int i = 0; i < body.SwitchCases.Count; i++)
        {
            body.SwitchCases[i] = body.SwitchCases[i] with { Target = Map(body.SwitchCases[i].Target) };
        }

        body.Blocks.Clear();
        body.Blocks.AddRange(kept);
    }
}
