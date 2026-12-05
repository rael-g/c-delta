using CDelta.Ir;

namespace CDelta.Core.Comptime;

internal sealed partial class Interpreter
{
    private bool AssignInPlace(Body body, Allocation[] frame, Statement statement)
    {
        if (Local(body, frame, statement.Place) is not { } destination)
        {
            return false;
        }

        Rvalue rvalue = body.Rvalues[statement.Rvalue.Index];
        switch (rvalue.Kind)
        {
            case RvalueKind.Use:
                Operand operand = body.Operands[rvalue.A.Index];
                if (operand.Kind != OperandKind.Copy || Local(body, frame, new PlaceId(operand.A)) is not { } source || source.Data.Length != destination.Data.Length)
                {
                    return false;
                }

                source.Data.CopyTo(destination.Data, 0);
                source.Defined.CopyTo(destination.Defined, 0);
                return true;
            case RvalueKind.Binop:
                TypeId operandType = IrTyper.OfOperand(_module, body, rvalue.A);
                if (NarrowOperation((BinOp)rvalue.Op, operandType) is not { } operation
                    || Defined(body, frame, rvalue.A) is not { } left
                    || Defined(body, frame, rvalue.B) is not { } right
                    || left.Length != right.Length
                    || destination.Data.Length != (operation.Op >= BinOp.Eq ? 1 : left.Length))
                {
                    return false;
                }

                Store(destination, Compute(operation, rvalue.Mode, Scalars.Narrow(left, operation.Signed), Scalars.Narrow(right, operation.Signed), statement.Span));
                return true;
            case RvalueKind.Cast when (CastKind)rvalue.Op == CastKind.IntInt:
                if (NarrowConversion(IrTyper.OfOperand(_module, body, rvalue.A), rvalue.Type) is not { } conversion
                    || Defined(body, frame, rvalue.A) is not { } value
                    || destination.Data.Length != SizeOf(rvalue.Type))
                {
                    return false;
                }

                Store(destination, Checked(Scalars.Narrow(value, conversion.FromSigned), conversion.Width, conversion.Signed, rvalue.Mode, statement.Span));
                return true;
            case RvalueKind.Len:
                Place place = body.Places[rvalue.Place.Index];
                if (place is not { Base: PlaceBase.Local, Projections.Count: 0 }
                    || _module.Types[body.Locals[place.Id].Type.Index].Kind != TypeKind.Slice
                    || destination.Data.Length != SliceLengthSize
                    || frame[place.Id].Defined.AsSpan(_target.PointerSize, SliceLengthSize).Contains(false))
                {
                    return false;
                }

                frame[place.Id].Data.AsSpan(_target.PointerSize, SliceLengthSize).CopyTo(destination.Data);
                destination.Defined.AsSpan().Fill(true);
                return true;
            default:
                return false;
        }
    }

    private bool Condition(Body body, Allocation[] frame, OperandId id, SourceSpan span) =>
        Defined(body, frame, id) is { } held ? held[0] != 0 : Truth(Operand(body, frame, id, span), span);

    private static Allocation? Local(Body body, Allocation[] frame, PlaceId id) =>
        body.Places[id.Index] is { Base: PlaceBase.Local, Projections.Count: 0 } place ? frame[place.Id] : null;

    private byte[]? Defined(Body body, Allocation[] frame, OperandId id)
    {
        Operand operand = body.Operands[id.Index];
        if (operand.Kind == OperandKind.Const)
        {
            Value constant = ConstantValue(new ConstId(operand.A));
            return constant.IsFullyDefined() ? constant.Bytes : null;
        }

        return operand.Kind == OperandKind.Copy && Local(body, frame, new PlaceId(operand.A)) is { } slot && !slot.Defined.AsSpan().Contains(false)
            ? slot.Data
            : null;
    }

    private static void Store(Allocation destination, long value)
    {
        Scalars.Write(destination.Data, value);
        destination.Defined.AsSpan().Fill(true);
    }
}
