using CDelta.Ir;

namespace CDelta.Core;

internal sealed class BodyCopier(Body body, IReadOnlyDictionary<int, int> locals, Dictionary<int, int> origins)
{
    public StatementId Statement(Statement statement)
    {
        Statement copy = statement with
        {
            Place = Place(statement.Place),
            Rvalue = Rvalue(statement.Rvalue),
            Operand = Operand(statement.Operand),
        };
        body.Statements.Add(copy);
        return new StatementId(body.Statements.Count - 1);
    }

    public OperandId Operand(OperandId id)
    {
        if (id.IsNone || body.Operands[id.Index] is not { Kind: OperandKind.Copy } operand)
        {
            return id;
        }

        PlaceId place = Place(new PlaceId(operand.A));
        body.Operands.Add(operand with { A = place.Index });
        return new OperandId(body.Operands.Count - 1);
    }

    public IdRange Cases(IdRange cases, Func<BlockId, BlockId> map)
    {
        if (cases.Count == 0)
        {
            return cases;
        }

        var copies = Enumerable.Range(cases.Start, cases.Count)
            .Select(index => body.SwitchCases[index] with { Target = map(body.SwitchCases[index].Target) })
            .ToList();
        var range = new IdRange(body.SwitchCases.Count, copies.Count);
        body.SwitchCases.AddRange(copies);
        return range;
    }

    private RvalueId Rvalue(RvalueId id)
    {
        if (id.IsNone)
        {
            return id;
        }

        Rvalue rvalue = body.Rvalues[id.Index];
        IdRange args = rvalue.Args;
        if (args.Count > 0)
        {
            var copies = Enumerable.Range(args.Start, args.Count).Select(index => Operand(body.Args[index])).ToList();
            args = new IdRange(body.Args.Count, copies.Count);
            body.Args.AddRange(copies);
        }

        int callee = rvalue.Kind == RvalueKind.Call && rvalue.Callee is CalleeKind.Indirect or CalleeKind.Closure or CalleeKind.Dyn or CalleeKind.Union
            ? Operand(new OperandId(rvalue.CalleeId)).Index
            : rvalue.CalleeId;
        Rvalue copy = rvalue with { A = Operand(rvalue.A), B = Operand(rvalue.B), Place = Place(rvalue.Place), Args = args, CalleeId = callee };
        return Append(body, origins, id, copy);
    }

    public static RvalueId Append(Body body, Dictionary<int, int> origins, RvalueId from, Rvalue copy)
    {
        origins[body.Rvalues.Count] = origins.GetValueOrDefault(from.Index, from.Index);
        body.Rvalues.Add(copy);
        return new RvalueId(body.Rvalues.Count - 1);
    }

    private PlaceId Place(PlaceId id)
    {
        if (id.IsNone)
        {
            return id;
        }

        Place place = body.Places[id.Index];
        IdRange projections = place.Projections;
        if (projections.Count > 0)
        {
            var copies = Enumerable.Range(projections.Start, projections.Count)
                .Select(index => body.Projections[index])
                .Select(item => item.Kind == ProjectionKind.Index ? item with { Value = Operand(new OperandId(item.Value)).Index } : item)
                .ToList();
            projections = new IdRange(body.Projections.Count, copies.Count);
            body.Projections.AddRange(copies);
        }

        int local = place.Base != PlaceBase.Global && locals.TryGetValue(place.Id, out int renamed) ? renamed : place.Id;
        body.Places.Add(place with { Id = local, Projections = projections });
        return new PlaceId(body.Places.Count - 1);
    }
}
