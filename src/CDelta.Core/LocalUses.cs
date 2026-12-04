using CDelta.Ir;

namespace CDelta.Core;

internal sealed class LocalUses
{
    private readonly Body _body;

    private LocalUses(Body body) => _body = body;

    public HashSet<int> Read { get; } = [];

    public HashSet<int> All { get; } = [];

    public static LocalUses Of(Body body, int block)
    {
        var uses = new LocalUses(body);
        foreach (StatementId id in body.Blocks[block].Statements)
        {
            uses.Statement(body.Statements[id.Index]);
        }

        if (body.Blocks[block].Terminator is { } terminator)
        {
            uses.Operand(terminator.Operand);
            uses.Operand(terminator.File);
            uses.Operand(terminator.Line);
        }

        return uses;
    }

    private void Statement(Statement statement)
    {
        if (!statement.Place.IsNone)
        {
            Place place = _body.Places[statement.Place.Index];
            if (place.Base != PlaceBase.Global)
            {
                All.Add(place.Id);
                if (place.Base == PlaceBase.DerefLocal)
                {
                    Read.Add(place.Id);
                }
            }

            Indices(place);
        }

        Operand(statement.Operand);
        if (statement.Rvalue.IsNone)
        {
            return;
        }

        Rvalue rvalue = _body.Rvalues[statement.Rvalue.Index];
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
        if (!id.IsNone && _body.Operands[id.Index] is { Kind: OperandKind.Copy } operand)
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

        Place place = _body.Places[id.Index];
        if (place.Base != PlaceBase.Global)
        {
            Read.Add(place.Id);
            All.Add(place.Id);
        }

        Indices(place);
    }

    private void Indices(Place place)
    {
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
