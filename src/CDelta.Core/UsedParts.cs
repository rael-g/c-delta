using CDelta.Ir;

namespace CDelta.Core;

internal sealed class UsedParts
{
    private readonly Body _body;

    public UsedParts(Body body)
    {
        _body = body;
        foreach (Block block in body.Blocks)
        {
            foreach (StatementId id in block.Statements)
            {
                Statement statement = body.Statements[id.Index];
                Place(statement.Place);
                Operand(statement.Operand);
                if (!statement.Rvalue.IsNone)
                {
                    Rvalue(statement.Rvalue, statement.Span);
                }
            }

            if (block.Terminator is { } terminator)
            {
                Operand(terminator.Operand);
                Operand(terminator.File);
                Operand(terminator.Line);
            }
        }
    }

    public Dictionary<int, SourceSpan> Rvalues { get; } = [];

    public HashSet<int> Operands { get; } = [];

    public HashSet<int> Places { get; } = [];

    private void Rvalue(RvalueId id, SourceSpan span)
    {
        Rvalues[id.Index] = span;
        Rvalue rvalue = _body.Rvalues[id.Index];
        Operand(rvalue.A);
        Operand(rvalue.B);
        Place(rvalue.Place);
        for (int i = 0; i < rvalue.Args.Count; i++)
        {
            Operand(_body.Args[rvalue.Args.Start + i]);
        }

        if (rvalue.Kind == RvalueKind.Call && rvalue.Callee is CalleeKind.Indirect or CalleeKind.Closure or CalleeKind.Dyn or CalleeKind.Union)
        {
            Operand(new OperandId(rvalue.CalleeId));
        }
    }

    private void Operand(OperandId id)
    {
        if (id.IsNone || !Operands.Add(id.Index))
        {
            return;
        }

        Operand operand = _body.Operands[id.Index];
        if (operand.Kind == OperandKind.Copy)
        {
            Place(new PlaceId(operand.A));
        }
    }

    private void Place(PlaceId id)
    {
        if (id.IsNone)
        {
            return;
        }

        Places.Add(id.Index);
        Place place = _body.Places[id.Index];
        for (int i = 0; i < place.Projections.Count; i++)
        {
            Projection projection = _body.Projections[place.Projections.Start + i];
            if (projection.Kind == ProjectionKind.Index)
            {
                Operand(new OperandId(projection.Value));
            }
        }
    }
}
