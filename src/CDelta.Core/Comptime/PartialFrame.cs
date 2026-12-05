using CDelta.Diagnostics;
using CDelta.Ir;

namespace CDelta.Core.Comptime;

internal sealed class PartialFrame(Module module, Body body, SafetyOverride safety, Interpreter interpreter, Materializer materializer, IComptimeHost host)
{
    private const int NoLocal = -1;
    private readonly Dictionary<int, Allocation> _slots = [];

    public Value? Evaluate(IReadOnlyDictionary<int, Value> known, RvalueId id, SourceSpan span)
    {
        Rvalue rvalue = body.Rvalues[id.Index];
        if (!IsPure(rvalue) || !Reads(id, known).All(known.ContainsKey))
        {
            return null;
        }

        return Attempt(() =>
        {
            try
            {
                return interpreter.Evaluate(body, Load(known, Reads(id, known)), id, safety, span);
            }
            catch (ComptimeError error) when (error.Code == DiagnosticCode.CD4011)
            {
                host.Unbound(span);
                throw;
            }
        });
    }

    public Value? Read(IReadOnlyDictionary<int, Value> known, OperandId operand, SourceSpan span)
    {
        List<int> reads = ReadsOf(operand, known);
        return reads.All(known.ContainsKey) ? Attempt(() => interpreter.Read(body, Load(known, reads), operand, span)) : null;
    }

    public Value? Write(IReadOnlyDictionary<int, Value> known, PlaceId id, Value value, SourceSpan span)
    {
        Place place = body.Places[id.Index];
        var reads = new List<int>();
        Collect(id, reads, null);
        if (!reads.All(known.ContainsKey))
        {
            return null;
        }

        return Attempt(() =>
        {
            Allocation[] frame = Load(known, reads);
            interpreter.Memory.Write(interpreter.Locate(body, frame, id, span), value, span);
            return interpreter.Memory.Read(new Pointer(frame[place.Id].Id, 0), frame[place.Id].Data.Length, span);
        });
    }

    public BlockId? Target(IReadOnlyDictionary<int, Value> known, Terminator terminator)
    {
        if (terminator.Kind is not (TermKind.Branch or TermKind.Switch))
        {
            return null;
        }

        List<int> reads = ReadsOf(terminator.Operand, known);
        if (!reads.All(known.ContainsKey))
        {
            return null;
        }

        try
        {
            Allocation[] frame = Load(known, reads);
            if (terminator.Kind == TermKind.Switch)
            {
                return new BlockId(interpreter.CaseTarget(body, frame, terminator));
            }

            return interpreter.Holds(interpreter.Read(body, frame, terminator.Operand, terminator.Span), terminator.Span) ? terminator.Then : terminator.Else;
        }
        catch (ComptimeError)
        {
            return null;
        }
    }

    public ConstId? Constant(Value value, TypeId type, SourceSpan span)
    {
        try
        {
            return materializer.Materialize(value, type, span);
        }
        catch (ComptimeError)
        {
            return null;
        }
    }

    private static Value? Attempt(Func<Value> action)
    {
        try
        {
            return action();
        }
        catch (ComptimeError)
        {
            return null;
        }
        catch (ComptimeAbort)
        {
            return null;
        }
    }

    private bool IsPure(Rvalue rvalue) => rvalue.Kind switch
    {
        RvalueKind.Use or RvalueKind.Binop or RvalueKind.Unop or RvalueKind.Cast or RvalueKind.Aggregate or RvalueKind.Len
            or RvalueKind.SizeOf or RvalueKind.AlignOf or RvalueKind.OffsetOf or RvalueKind.HasPayload
            or RvalueKind.OptionalSome or RvalueKind.OptionalNone or RvalueKind.Tag => true,
        RvalueKind.Intrinsic => module.Strings[rvalue.Aux].StartsWith(IrTyper.TypeInfoPrefix, StringComparison.Ordinal)
            || module.Strings[rvalue.Aux].StartsWith(IrTyper.BuiltinPrefix, StringComparison.Ordinal)
            || module.Strings[rvalue.Aux] is IrTyper.MethodInfoAsIntrinsic or IrTyper.AttributeIsIntrinsic,
        _ => false,
    };

    private Allocation[] Load(IReadOnlyDictionary<int, Value> known, IEnumerable<int> locals)
    {
        var frame = new Allocation[body.Locals.Count];
        foreach (int local in locals)
        {
            if (!_slots.TryGetValue(local, out Allocation? slot))
            {
                slot = interpreter.Slot(body.Locals[local].Type);
                _slots.Add(local, slot);
            }

            Value value = known[local];
            Array.Copy(value.Bytes, slot.Data, value.Size);
            Array.Copy(value.Defined, slot.Defined, value.Size);
            frame[local] = slot;
        }

        return frame;
    }

    private bool PointsToConstant(Value pointer) =>
        pointer.IsFullyDefined() && interpreter.Memory.IsConstantPointer(pointer);

    private List<int> Reads(RvalueId id, IReadOnlyDictionary<int, Value> known)
    {
        Rvalue rvalue = body.Rvalues[id.Index];
        var reads = new List<int>();
        reads.AddRange(ReadsOf(rvalue.A, known));
        reads.AddRange(ReadsOf(rvalue.B, known));
        Collect(rvalue.Place, reads, known);
        for (int i = 0; i < rvalue.Args.Count; i++)
        {
            reads.AddRange(ReadsOf(body.Args[rvalue.Args.Start + i], known));
        }

        return reads;
    }

    private List<int> ReadsOf(OperandId id, IReadOnlyDictionary<int, Value>? known)
    {
        var reads = new List<int>();
        if (!id.IsNone && body.Operands[id.Index] is { Kind: OperandKind.Copy } operand)
        {
            Collect(new PlaceId(operand.A), reads, known);
        }

        return reads;
    }

    private void Collect(PlaceId id, List<int> reads, IReadOnlyDictionary<int, Value>? known)
    {
        if (id.IsNone)
        {
            return;
        }

        Place place = body.Places[id.Index];
        reads.Add(place.Base == PlaceBase.Global ? NoLocal : place.Id);
        if (place.Base == PlaceBase.DerefLocal && !(known is not null && known.TryGetValue(place.Id, out Value? held) && PointsToConstant(held)))
        {
            reads.Add(NoLocal);
        }

        for (int i = 0; i < place.Projections.Count; i++)
        {
            Projection projection = body.Projections[place.Projections.Start + i];
            if (projection.Kind == ProjectionKind.Index)
            {
                reads.AddRange(ReadsOf(new OperandId(projection.Value), known));
            }
        }
    }
}
