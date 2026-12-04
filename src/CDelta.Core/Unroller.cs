using CDelta.Core.Comptime;
using CDelta.Diagnostics;
using CDelta.Ir;

namespace CDelta.Core;

internal sealed class Unroller
{
    private const string QuotaExceeded = "unrolling the loop exceeded the comptime branch quota";

    private readonly Module _module;
    private readonly Body _body;
    private readonly PartialFrame _frame;
    private readonly HashSet<int> _untracked;
    private readonly Dictionary<int, int> _origins;
    private readonly UnrollQuota _quota;
    private readonly ComptimeEvaluator _evaluator;

    private Unroller(Module module, Body body, ComptimeEvaluator evaluator, SafetyOverride safety, Dictionary<int, int> origins, UnrollQuota quota)
    {
        _evaluator = evaluator;
        _quota = quota;
        _origins = origins;
        _module = module;
        _body = body;
        _frame = evaluator.Partial(body, safety);
        _untracked = Untracked(body);
    }

    private sealed record Flow(Dictionary<int, Dictionary<int, Value>> Entries, Dictionary<int, Value>? Arriving, bool DecidedExit);

    public static bool UnrollOne(Module module, Body body, ComptimeEvaluator evaluator, SafetyOverride safety, Dictionary<int, int> origins, UnrollQuota quota)
    {
        if (quota.Exceeded)
        {
            return false;
        }

        List<Loop> loops = [.. LoopForest.Find(body).Where(loop => loop.Blocks.Any(block => ReadsComptimeValue(module, body, block)))];
        if (loops.Count == 0)
        {
            return false;
        }

        var unroller = new Unroller(module, body, evaluator, safety, origins, quota);
        return loops.Any(loop => !quota.Exceeded && unroller.TryUnroll(loop));
    }

    private bool TryUnroll(Loop loop)
    {
        Dictionary<int, Value>? entry = loop.Header == 0 ? [] : Run(0, [], loop, whole: true).Arriving;
        if (entry is null)
        {
            return false;
        }

        HashSet<int> local = IterationLocals(loop);
        if (Count(loop, entry, local) is not { } count)
        {
            return false;
        }

        var iterations = new List<Flow>();
        Dictionary<int, Value>? state = entry;
        while (state is not null)
        {
            iterations.Add(Iterate(loop, state, local));
            state = iterations[^1].Arriving;
        }

        _quota.Use(count);
        Emit(loop, iterations, local);
        return true;
    }

    private long? Count(Loop loop, Dictionary<int, Value> entry, HashSet<int> local)
    {
        long count = 0;
        Dictionary<int, Value>? state = entry;
        while (state is not null)
        {
            Flow flow = Iterate(loop, state, local);
            if (flow.Arriving is not null && count == _quota.Remaining)
            {
                _quota.Exhaust();
                _evaluator.Report(new ComptimeError(DiagnosticCode.CD4002, QuotaExceeded, _body.Blocks[loop.Header].Terminator!.Value.Span));
                return null;
            }

            if (flow.Arriving is not null && !flow.DecidedExit)
            {
                return null;
            }

            count += flow.Arriving is null ? 0 : 1;
            state = flow.Arriving;
        }

        return count;
    }

    private Flow Iterate(Loop loop, Dictionary<int, Value> state, HashSet<int> local)
    {
        Flow flow = Run(loop.Header, state, loop, whole: false);
        foreach (int item in local)
        {
            flow.Arriving?.Remove(item);
        }

        return flow;
    }

    private Flow Run(int start, Dictionary<int, Value> initial, Loop loop, bool whole)
    {
        var entries = new Dictionary<int, Dictionary<int, Value>> { [start] = initial };
        var exits = new HashSet<int>();
        Dictionary<int, Value>? arriving = null;
        var pending = new SortedSet<int> { start };
        var headerEdges = new Dictionary<int, Dictionary<int, Value>>();
        while (pending.Count > 0)
        {
            int index = pending.Min;
            pending.Remove(index);
            var known = new Dictionary<int, Value>(entries[index]);
            Block block = _body.Blocks[index];
            foreach (StatementId id in block.Statements)
            {
                Transfer(known, _body.Statements[id.Index]);
            }

            headerEdges.Remove(index);
            exits.Remove(index);
            if (block.Terminator is not { } terminator)
            {
                continue;
            }

            BlockId? decided = _frame.Target(known, terminator);
            if (decided is not null && Folding.Targets(_body, terminator).Any(target => !loop.Blocks.Contains(target.Index)))
            {
                exits.Add(index);
            }

            foreach (BlockId target in decided is { } only ? [only] : Folding.Targets(_body, terminator))
            {
                if (target.Index == loop.Header && !(whole && loop.Blocks.Contains(index)))
                {
                    headerEdges[index] = headerEdges.TryGetValue(index, out Dictionary<int, Value>? held) ? Meet(held, known) : known;
                }

                if (whole || (target.Index != loop.Header && loop.Blocks.Contains(target.Index)))
                {
                    if (!entries.TryGetValue(target.Index, out Dictionary<int, Value>? existing))
                    {
                        entries.Add(target.Index, new Dictionary<int, Value>(known));
                        pending.Add(target.Index);
                    }
                    else if (Meet(existing, known) is var met && met.Count != existing.Count)
                    {
                        entries[target.Index] = met;
                        pending.Add(target.Index);
                    }
                }
            }
        }

        foreach (Dictionary<int, Value> edge in headerEdges.Values)
        {
            arriving = arriving is null ? new Dictionary<int, Value>(edge) : Meet(arriving, edge);
        }

        return new Flow(entries, arriving, exits.Count > 0);
    }

    private static Dictionary<int, Value> Meet(Dictionary<int, Value> left, Dictionary<int, Value> right) =>
        left.Where(pair => right.TryGetValue(pair.Key, out Value? other)
                && pair.Value.Bytes.AsSpan().SequenceEqual(other.Bytes) && pair.Value.Defined.AsSpan().SequenceEqual(other.Defined))
            .ToDictionary(pair => pair.Key, pair => pair.Value);

    private void Transfer(Dictionary<int, Value> known, Statement statement)
    {
        if (statement.Place.IsNone || statement.Kind == StatementKind.Check)
        {
            return;
        }

        Place place = _body.Places[statement.Place.Index];
        if (place.Base != PlaceBase.Local)
        {
            return;
        }

        Value? value = statement.Kind == StatementKind.Assign ? _frame.Evaluate(known, statement.Rvalue, statement.Span) : null;
        if (value is not null && place.Projections.Count > 0)
        {
            value = _frame.Write(known, statement.Place, value, statement.Span);
        }

        if (value is null || _untracked.Contains(place.Id))
        {
            known.Remove(place.Id);
        }
        else
        {
            known[place.Id] = value;
        }
    }

    private void Emit(Loop loop, List<Flow> iterations, HashSet<int> local)
    {
        var starts = new List<Dictionary<int, int>>();
        int next = _body.Blocks.Count;
        foreach (Flow flow in iterations)
        {
            starts.Add(flow.Entries.Keys.Order().ToDictionary(block => block, _ => next++));
        }

        for (int i = 0; i < iterations.Count; i++)
        {
            var locals = new Dictionary<int, int>();
            foreach (int item in local.Order())
            {
                locals.Add(item, _body.Locals.Count);
                _body.Locals.Add(_body.Locals[item]);
            }

            var copier = new BodyCopier(_body, locals, _origins);
            foreach (int index in starts[i].Keys)
            {
                var known = new Dictionary<int, Value>(iterations[i].Entries[index]);
                Block block = _body.Blocks[index];
                var statements = new List<StatementId>();
                foreach (StatementId id in block.Statements)
                {
                    Statement statement = _body.Statements[id.Index];
                    statements.Add(copier.Statement(Specialize(known, statement)));
                    Transfer(known, statement);
                }

                Terminator? terminator = block.Terminator;
                if (terminator is { } ending)
                {
                    BlockId Map(BlockId target) => target.IsNone ? target
                        : target.Index == loop.Header ? new BlockId(starts[i + 1][loop.Header])
                        : starts[i].TryGetValue(target.Index, out int copy) ? new BlockId(copy)
                        : target;

                    if (_frame.Target(known, ending) is { } decided)
                    {
                        terminator = ending with { Kind = TermKind.Goto, Operand = OperandId.None, Then = Map(decided), Else = BlockId.None, Cases = IdRange.Empty };
                    }
                    else
                    {
                        IdRange cases = copier.Cases(ending.Cases, Map);
                        terminator = ending with
                        {
                            Operand = copier.Operand(Specialize(known, ending.Operand, ending.Span)),
                            File = ending.File.IsNone ? OperandId.None : copier.Operand(Specialize(known, ending.File, ending.Span)),
                            Line = ending.Line.IsNone ? OperandId.None : copier.Operand(Specialize(known, ending.Line, ending.Span)),
                            Then = Map(ending.Then),
                            Else = Map(ending.Else),
                            Cases = cases,
                        };
                    }
                }

                _body.Blocks.Add(new Block(statements, terminator));
            }
        }

        _body.Blocks[loop.Header] = new Block([], new Terminator(TermKind.Goto, OperandId.None, new BlockId(starts[0][loop.Header]), BlockId.None, IdRange.Empty, default, _body.Blocks[loop.Header].Terminator!.Value.Span));
    }

    private Statement Specialize(Dictionary<int, Value> known, Statement statement)
    {
        if (statement.Kind == StatementKind.Assign && _frame.Evaluate(known, statement.Rvalue, statement.Span) is { } value)
        {
            TypeId type = IrTyper.OfPlace(_module, _body, statement.Place);
            if (_frame.Constant(value, type, statement.Span) is { } constant)
            {
                Rvalue use = _body.Rvalues[statement.Rvalue.Index] with
                {
                    Kind = RvalueKind.Use,
                    Op = 0,
                    A = Constant(constant),
                    B = OperandId.None,
                    Args = IdRange.Empty,
                    Place = PlaceId.None,
                    Aux = 0,
                };
                return statement with { Rvalue = BodyCopier.Append(_body, _origins, statement.Rvalue, use) };
            }
        }

        if (!statement.Rvalue.IsNone)
        {
            Rvalue rvalue = _body.Rvalues[statement.Rvalue.Index];
            var args = Enumerable.Range(rvalue.Args.Start, rvalue.Args.Count).Select(index => Specialize(known, _body.Args[index], statement.Span)).ToList();
            var range = new IdRange(_body.Args.Count, args.Count);
            _body.Args.AddRange(args);
            Rvalue specialized = rvalue with
            {
                A = Specialize(known, rvalue.A, statement.Span),
                B = Specialize(known, rvalue.B, statement.Span),
                Args = rvalue.Args.Count == 0 ? rvalue.Args : range,
            };
            statement = statement with { Rvalue = BodyCopier.Append(_body, _origins, statement.Rvalue, specialized) };
        }

        return statement with { Operand = Specialize(known, statement.Operand, statement.Span) };
    }

    private OperandId Specialize(Dictionary<int, Value> known, OperandId id, SourceSpan span)
    {
        if (id.IsNone || _body.Operands[id.Index].Kind != OperandKind.Copy || _frame.Read(known, id, span) is not { } value)
        {
            return id;
        }

        TypeId type = IrTyper.OfOperand(_module, _body, id);
        return _frame.Constant(value, type, span) is { } constant ? Constant(constant) : id;
    }

    private OperandId Constant(ConstId constant)
    {
        _body.Operands.Add(new Operand(OperandKind.Const, constant.Index));
        return new OperandId(_body.Operands.Count - 1);
    }

    private HashSet<int> IterationLocals(Loop loop)
    {
        var inside = new HashSet<int>();
        var outside = new HashSet<int>();
        for (int i = 0; i < _body.Blocks.Count; i++)
        {
            (loop.Blocks.Contains(i) ? inside : outside).UnionWith(LocalUses.Of(_body, i).All);
        }

        inside.ExceptWith(outside);
        inside.RemoveWhere(local => _body.Locals[local].Kind == LocalKind.Param);
        return inside;
    }

    private static bool ReadsComptimeValue(Module module, Body body, int block) =>
        LocalUses.Of(body, block).Read.Any(local => IrTypes.ContainsComptimeOnly(module, body.Locals[local].Type));

    private static HashSet<int> Untracked(Body body)
    {
        var untracked = new HashSet<int>();
        for (int i = 0; i < body.Locals.Count; i++)
        {
            if (body.Locals[i].Kind == LocalKind.Param)
            {
                untracked.Add(i);
            }
        }

        foreach (StatementId id in body.Blocks.SelectMany(block => block.Statements))
        {
            Statement statement = body.Statements[id.Index];
            if (!statement.Rvalue.IsNone && body.Rvalues[statement.Rvalue.Index] is { Kind: RvalueKind.Addr or RvalueKind.Slice } taking
                && body.Places[taking.Place.Index] is { Base: PlaceBase.Local } place)
            {
                untracked.Add(place.Id);
            }
        }

        return untracked;
    }
}
