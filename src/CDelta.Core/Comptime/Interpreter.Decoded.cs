using CDelta.Ir;

namespace CDelta.Core.Comptime;

internal sealed partial class Interpreter
{
    private const int WidestDecoded = 64;
    private const int NoTarget = -1;

    private readonly Dictionary<Body, DecodedBlock[]> _decoded = new(ReferenceEqualityComparer.Instance);

    private delegate bool Operation(Allocation[] frame);

    private delegate int Jump(Allocation[] frame);

    private sealed record DecodedBlock(Operation?[] Steps, Statement[] Sources, Jump? Next);

    private readonly record struct Scalar(int Size, int Width, bool Signed)
    {
        public Int128 Minimum => Signed ? -((Int128)1 << (Width - 1)) : 0;

        public Int128 Maximum => ((Int128)1 << (Signed ? Width - 1 : Width)) - 1;

        public bool Holds(Int128 value) => value >= Minimum && value <= Maximum;
    }

    private delegate bool Locator(Allocation[] frame, out Allocation allocation, out int offset);

    private delegate bool Source(Allocation[] frame, out Int128 value);

    private DecodedBlock[] Decoded(Body body)
    {
        if (_decoded.TryGetValue(body, out DecodedBlock[]? existing))
        {
            return existing;
        }

        var blocks = new DecodedBlock[body.Blocks.Count];
        for (int i = 0; i < blocks.Length; i++)
        {
            Block block = body.Blocks[i];
            Statement[] sources = [.. block.Statements.Select(id => body.Statements[id.Index])];
            Operation?[] steps = [.. sources.Select(statement => Decode(body, statement))];
            blocks[i] = new DecodedBlock(steps, sources, block.Terminator is { } terminator ? DecodeJump(body, terminator) : null);
        }

        _decoded.Add(body, blocks);
        return blocks;
    }

    private Operation? Decode(Body body, Statement statement) => statement.Kind switch
    {
        StatementKind.Assign => DecodeAssign(body, statement),
        StatementKind.Check => DecodeCheck(body, statement.Operand),
        StatementKind.Live or StatementKind.Dead => static _ => true,
        _ => null,
    };

    private Operation? DecodeCheck(Body body, OperandId condition)
    {
        if (DecodeSource(body, condition) is not { } held)
        {
            return null;
        }

        return frame => held.Read(frame, out Int128 value) && value != 0;
    }

    private Jump? DecodeJump(Body body, Terminator terminator)
    {
        int then = terminator.Then.Index;
        if (terminator.Kind == TermKind.Goto)
        {
            return _ => then;
        }

        if (terminator.Kind != TermKind.Branch || DecodeSource(body, terminator.Operand) is not { } held)
        {
            return null;
        }

        int otherwise = terminator.Else.Index;
        return frame => held.Read(frame, out Int128 value) ? value != 0 ? then : otherwise : NoTarget;
    }

    private Scalar? ScalarOf(TypeId type)
    {
        TypeKind kind = IrTypes.ScalarKind(_module, type);
        if (kind == TypeKind.Bool)
        {
            return new Scalar(1, 1, false);
        }

        if (!IrTypes.IsInteger(kind))
        {
            return null;
        }

        int width = IrTypes.BitWidth(kind, _target);
        return width > WidestDecoded ? null : new Scalar(SizeOf(type), width, IrTypes.IsSigned(kind, _target));
    }

    private (Source Read, Scalar Type)? DecodeSource(Body body, OperandId id)
    {
        Operand operand = body.Operands[id.Index];
        TypeId type = IrTyper.OfOperand(_module, body, id);
        if (type.IsNone || ScalarOf(type) is not { } scalar)
        {
            return null;
        }

        if (operand.Kind == OperandKind.Const)
        {
            ConstNode node = _module.Constants[operand.A];
            if (node.Kind is not (ConstKind.Int or ConstKind.Bool))
            {
                return null;
            }

            Int128 constant = node.Value;
            return ((Source)((Allocation[] _, out Int128 value) =>
            {
                value = constant;
                return true;
            }), scalar);
        }

        if (operand.Kind == OperandKind.Copy && body.Places[operand.A] is { Base: PlaceBase.Local, Projections.Count: 0 } whole
            && SizeOf(body.Locals[whole.Id].Type) == scalar.Size)
        {
            return (LocalSource(whole.Id, scalar), scalar);
        }

        if (operand.Kind != OperandKind.Copy || DecodePlace(body, new PlaceId(operand.A), scalar.Size) is not { } locate)
        {
            return null;
        }

        return ((Source)((Allocation[] frame, out Int128 value) =>
        {
            if (!locate(frame, out Allocation allocation, out int offset) || !IsWritten(allocation, offset, scalar.Size))
            {
                value = 0;
                return false;
            }

            value = Load(allocation.Data, offset, scalar);
            return true;
        }), scalar);
    }

    private static Source LocalSource(int local, Scalar scalar) => (Allocation[] frame, out Int128 value) =>
    {
        Allocation allocation = frame[local];
        if (!IsWritten(allocation, 0, scalar.Size))
        {
            value = 0;
            return false;
        }

        value = Load(allocation.Data, 0, scalar);
        return true;
    };

    private static bool IsWritten(Allocation allocation, int offset, int size) => !allocation.Defined.AsSpan(offset, size).Contains(false);

    private static Int128 Load(byte[] data, int offset, Scalar scalar)
    {
        ulong bits = 0;
        for (int i = scalar.Size - 1; i >= 0; i--)
        {
            bits = bits << 8 | data[offset + i];
        }

        int unused = WidestDecoded - scalar.Size * 8;
        return scalar.Signed ? (Int128)((long)(bits << unused) >> unused) : bits;
    }

    private static void Keep(Allocation allocation, int offset, int size, Int128 value)
    {
        ulong bits = unchecked((ulong)value);
        for (int i = 0; i < size; i++)
        {
            allocation.Data[offset + i] = (byte)(bits >> (i * 8));
        }

        allocation.Defined.AsSpan(offset, size).Fill(true);
    }

    /// <summary>A locator of a place of a known size, which gives <c>false</c> for any access the general path must judge.</summary>
    private Locator? DecodePlace(Body body, PlaceId id, int size)
    {
        Place place = body.Places[id.Index];
        TypeId type;
        Locator locate;
        int local = place.Id;
        switch (place.Base)
        {
            case PlaceBase.Local:
                type = body.Locals[local].Type;
                locate = (Allocation[] frame, out Allocation allocation, out int offset) =>
                {
                    allocation = frame[local];
                    offset = 0;
                    return true;
                };
                break;
            case PlaceBase.DerefLocal:
                type = IrTyper.Pointee(_module, body.Locals[local].Type);
                locate = (Allocation[] frame, out Allocation allocation, out int offset) =>
                    _memory.TryFollow(frame[local], 0, out allocation, out offset);
                break;
            default:
                return null;
        }

        for (int i = 0; i < place.Projections.Count; i++)
        {
            Projection projection = body.Projections[place.Projections.Start + i];
            TypeNode node = _module.Types[type.Index];
            Locator inner = locate;
            if (projection.Kind == ProjectionKind.Field && node.Kind == TypeKind.Struct)
            {
                _layouts.OfStruct(new StructId(node.A));
                FieldDecl field = _module.Fields[_module.Structs[node.A].Fields.Start + projection.Value];
                if (field.BitWidth != FieldDecl.NoBits)
                {
                    return null;
                }

                int shift = field.Offset;
                locate = (Allocation[] frame, out Allocation allocation, out int offset) =>
                {
                    bool found = inner(frame, out allocation, out offset);
                    offset += shift;
                    return found;
                };
            }
            else if (projection.Kind == ProjectionKind.Index && node.Kind is TypeKind.Array or TypeKind.Slice or TypeKind.Ptr
                && DecodeSource(body, new OperandId(projection.Value)) is { } index)
            {
                int stride = SizeOf(new TypeId(node.A));
                bool sliced = node.Kind == TypeKind.Slice;
                locate = (Allocation[] frame, out Allocation allocation, out int offset) =>
                {
                    if (!inner(frame, out allocation, out offset) || !index.Read(frame, out Int128 position))
                    {
                        return false;
                    }

                    if (sliced && !_memory.TryFollow(allocation, offset, out allocation, out offset))
                    {
                        return false;
                    }

                    Int128 moved = offset + position * stride;
                    if (moved < 0 || moved > int.MaxValue)
                    {
                        return false;
                    }

                    offset = (int)moved;
                    return true;
                };
            }
            else
            {
                return null;
            }

            type = IrTyper.Project(_module, type, projection);
        }

        if (SizeOf(type) != size)
        {
            return null;
        }

        Locator whole = locate;
        return (Allocation[] frame, out Allocation allocation, out int offset) =>
            whole(frame, out allocation, out offset) && allocation.Live && offset >= 0 && offset <= allocation.Data.Length - size;
    }

    private Operation? DecodeAssign(Body body, Statement statement)
    {
        Rvalue rvalue = body.Rvalues[statement.Rvalue.Index];
        TypeId type = IrTyper.OfPlace(_module, body, statement.Place);
        if (type.IsNone)
        {
            return null;
        }

        if (rvalue.Kind == RvalueKind.Use && ScalarOf(type) is null)
        {
            return DecodeCopy(body, statement.Place, rvalue.A, SizeOf(type));
        }

        if (ScalarOf(type) is not { } result || Computation(body, rvalue, result) is not { } compute)
        {
            return null;
        }

        if (body.Places[statement.Place.Index] is { Base: PlaceBase.Local, Projections.Count: 0 } slot)
        {
            int local = slot.Id;
            return frame =>
            {
                if (!compute(frame, out Int128 value))
                {
                    return false;
                }

                Keep(frame[local], 0, result.Size, value);
                return true;
            };
        }

        if (DecodePlace(body, statement.Place, result.Size) is not { } target)
        {
            return null;
        }

        return frame =>
        {
            if (!compute(frame, out Int128 value) || !target(frame, out Allocation allocation, out int offset) || !allocation.IsWritable)
            {
                return false;
            }

            Keep(allocation, offset, result.Size, value);
            return true;
        };
    }

    private Operation? DecodeCopy(Body body, PlaceId into, OperandId from, int size)
    {
        Operand operand = body.Operands[from.Index];
        if (operand.Kind != OperandKind.Copy || DecodePlace(body, new PlaceId(operand.A), size) is not { } source
            || DecodePlace(body, into, size) is not { } target)
        {
            return null;
        }

        return frame =>
        {
            if (!source(frame, out Allocation held, out int at) || !target(frame, out Allocation allocation, out int offset) || !allocation.IsWritable)
            {
                return false;
            }

            Array.Copy(held.Data, at, allocation.Data, offset, size);
            Array.Copy(held.Defined, at, allocation.Defined, offset, size);
            return true;
        };
    }

    private Source? Computation(Body body, Rvalue rvalue, Scalar result)
    {
        switch (rvalue.Kind)
        {
            case RvalueKind.Use:
                return DecodeSource(body, rvalue.A) is { } used && used.Type.Size == result.Size ? used.Read : null;
            case RvalueKind.Cast when (CastKind)rvalue.Op is CastKind.IntInt or CastKind.IntEnum or CastKind.EnumInt:
                if (DecodeSource(body, rvalue.A) is not { } converted)
                {
                    return null;
                }

                bool wraps = rvalue.Mode == ArithMode.Wrap || (CastKind)rvalue.Op != CastKind.IntInt;
                return (Allocation[] frame, out Int128 value) => converted.Read(frame, out value) && (wraps || result.Holds(value));
            case RvalueKind.Binop:
                return DecodeSource(body, rvalue.A) is { } left && DecodeSource(body, rvalue.B) is { } right
                    ? Arithmetic((BinOp)rvalue.Op, rvalue.Mode == ArithMode.Wrap, left, right)
                    : null;
            case RvalueKind.Unop when (UnOp)rvalue.Op == UnOp.Not:
                return DecodeSource(body, rvalue.A) is { } negated
                    ? (Allocation[] frame, out Int128 value) =>
                    {
                        bool read = negated.Read(frame, out Int128 held);
                        value = held == 0 ? 1 : 0;
                        return read;
                    }
                    : null;
            case RvalueKind.Len:
                return DecodeLength(body, rvalue.Place);
            default:
                return null;
        }
    }

    private Source? DecodeLength(Body body, PlaceId id)
    {
        TypeId type = IrTyper.OfPlace(_module, body, id);
        if (type.IsNone || _module.Types[type.Index].Kind != TypeKind.Slice || DecodePlace(body, id, SizeOf(type)) is not { } slice)
        {
            return null;
        }

        int shift = _target.PointerSize;
        var length = new Scalar(SliceLengthSize, SliceLengthSize * 8, true);
        return (Allocation[] frame, out Int128 value) =>
        {
            if (!slice(frame, out Allocation allocation, out int offset) || !IsWritten(allocation, offset + shift, length.Size))
            {
                value = 0;
                return false;
            }

            value = Load(allocation.Data, offset + shift, length);
            return true;
        };
    }

    private static Source? Arithmetic(BinOp op, bool wraps, (Source Read, Scalar Type) left, (Source Read, Scalar Type) right)
    {
        Scalar type = left.Type;
        Source Both(Func<Int128, Int128, Int128> apply) => (Allocation[] frame, out Int128 value) =>
        {
            value = 0;
            if (!left.Read(frame, out Int128 x) || !right.Read(frame, out Int128 y))
            {
                return false;
            }

            value = apply(x, y);
            return true;
        };
        Source Checked(Func<Int128, Int128, Int128> apply)
        {
            Source computed = Both(apply);
            return wraps ? computed : (Allocation[] frame, out Int128 value) => computed(frame, out value) && type.Holds(value);
        }

        return op switch
        {
            BinOp.Eq => Both(static (x, y) => x == y ? 1 : 0),
            BinOp.Ne => Both(static (x, y) => x != y ? 1 : 0),
            BinOp.Lt => Both(static (x, y) => x < y ? 1 : 0),
            BinOp.Le => Both(static (x, y) => x <= y ? 1 : 0),
            BinOp.Gt => Both(static (x, y) => x > y ? 1 : 0),
            BinOp.Ge => Both(static (x, y) => x >= y ? 1 : 0),
            BinOp.Add => Checked(static (x, y) => unchecked(x + y)),
            BinOp.Sub => Checked(static (x, y) => unchecked(x - y)),
            BinOp.Mul when type.Signed || type.Width < WidestDecoded => Checked(static (x, y) => unchecked(x * y)),
            BinOp.And => Both(static (x, y) => x & y),
            BinOp.Or => Both(static (x, y) => x | y),
            BinOp.Xor => Both(static (x, y) => x ^ y),
            _ => null,
        };
    }
}
