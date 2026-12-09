using System.Numerics;
using CDelta.Diagnostics;
using CDelta.Ir;

namespace CDelta.Core.Comptime;

internal sealed partial class Interpreter
{
    private const string ResizingBitcast = "the two types differ in size";
    private const string DivisionByZero = "division by zero";
    private const int HalfSize = 2;
    private const int SingleSize = 4;
    private const uint ShiftCountMask = uint.MaxValue;
    private const int NarrowBits = 32;

    private BigInteger ReadInteger(Value value, TypeId type, SourceSpan span)
    {
        RequireDefined(value, span);
        TypeKind kind = IrTypes.ScalarKind(_module, type);
        bool signed = IrTypes.IsInteger(kind) && IrTypes.IsSigned(kind, _target);
        return Scalars.Decode(value, 0, value.Size, signed);
    }

    private double ReadFloat(Value value, TypeId type, SourceSpan span)
    {
        RequireDefined(value, span);
        return Kind(type) switch
        {
            TypeKind.F16 => (double)BitConverter.ToHalf(value.Bytes, 0),
            TypeKind.F32 => BitConverter.ToSingle(value.Bytes, 0),
            _ => BitConverter.ToDouble(value.Bytes, 0),
        };
    }

    private Value WriteFloat(double number, TypeId type) => Kind(type) switch
    {
        TypeKind.F16 => Value.Of(BitConverter.GetBytes((Half)number)),
        TypeKind.F32 => Value.Of(BitConverter.GetBytes((float)number)),
        _ => Value.Of(BitConverter.GetBytes(number)),
    };

    private Value Binop(Rvalue rvalue, Value left, Value right, TypeId operandType, TypeId rightType, SourceSpan span)
    {
        var op = (BinOp)rvalue.Op;
        TypeKind kind = Kind(operandType);
        if (kind == TypeKind.Ptr)
        {
            return PointerBinop(op, left, right, operandType, rightType, span);
        }

        if (op is >= BinOp.FAdd and <= BinOp.FRem or >= BinOp.FEq)
        {
            return FloatBinop(op, ReadFloat(left, operandType, span), ReadFloat(right, operandType, span), operandType);
        }

        if (NarrowBinop(rvalue, left, right, operandType, span) is { } narrow)
        {
            return narrow;
        }

        BigInteger x = ReadInteger(left, operandType, span);
        BigInteger y = ReadInteger(right, operandType, span);
        if (op >= BinOp.Eq)
        {
            return Scalars.Encode(Compare(op, x, y) ? 1 : 0, 1);
        }

        int size = SizeOf(operandType);
        TypeKind scalar = IrTypes.ScalarKind(_module, operandType);
        if (scalar == TypeKind.Bool)
        {
            return Scalars.Encode(op switch { BinOp.And => x & y, BinOp.Or => x | y, _ => x ^ y }, size);
        }

        int width = IrTypes.BitWidth(scalar, _target);
        bool signed = IrTypes.IsSigned(scalar, _target);
        switch (op)
        {
            case BinOp.Add or BinOp.Sub or BinOp.Mul:
                BigInteger result = op == BinOp.Add ? x + y : op == BinOp.Sub ? x - y : x * y;
                if (rvalue.Mode != ArithMode.Wrap && !Scalars.Fits(result, width, signed))
                {
                    throw new ComptimeError(DiagnosticCode.CD4007, IntegerOverflow, span);
                }

                return Scalars.Encode(result, size);
            case BinOp.Div or BinOp.Rem:
                if (y.IsZero)
                {
                    throw new ComptimeError(DiagnosticCode.CD4007, DivisionByZero, span);
                }

                if (!Scalars.Fits(BigInteger.Divide(x, y), width, signed))
                {
                    throw new ComptimeError(DiagnosticCode.CD4007, IntegerOverflow, span);
                }

                return Scalars.Encode(op == BinOp.Div ? BigInteger.Divide(x, y) : BigInteger.Remainder(x, y), size);
            case BinOp.Shl:
                return Scalars.Encode(x << ShiftCount(y, width), size);
            case BinOp.Shr:
                return Scalars.Encode(x >> ShiftCount(y, width), size);
            case BinOp.And:
                return Scalars.Encode(x & y, size);
            case BinOp.Or:
                return Scalars.Encode(x | y, size);
            default:
                return Scalars.Encode(x ^ y, size);
        }
    }

    private Value? NarrowBinop(Rvalue rvalue, Value left, Value right, TypeId operandType, SourceSpan span)
    {
        if (NarrowOperation((BinOp)rvalue.Op, operandType) is not { } operation || right.Size != left.Size)
        {
            return null;
        }

        RequireDefined(left, span);
        RequireDefined(right, span);
        long result = Compute(operation, rvalue.Mode, Scalars.Narrow(left.Bytes, operation.Signed), Scalars.Narrow(right.Bytes, operation.Signed), span);
        return operation.Op >= BinOp.Eq ? Scalars.Flag(result != 0) : Scalars.Truncate(result, left.Size);
    }

    private NarrowOp? NarrowOperation(BinOp op, TypeId operandType)
    {
        TypeKind scalar = IrTypes.ScalarKind(_module, operandType);
        if (!IrTypes.IsInteger(scalar) || op is not (BinOp.Add or BinOp.Sub or BinOp.Mul or >= BinOp.Eq and <= BinOp.Ge))
        {
            return null;
        }

        int width = IrTypes.BitWidth(scalar, _target);
        bool signed = IrTypes.IsSigned(scalar, _target);
        return width > NarrowBits || op == BinOp.Mul && !signed ? null : new NarrowOp(op, width, signed);
    }

    private static long Compute(NarrowOp operation, ArithMode mode, long x, long y, SourceSpan span) => operation.Op switch
    {
        BinOp.Eq => x == y ? 1 : 0,
        BinOp.Ne => x != y ? 1 : 0,
        BinOp.Lt => x < y ? 1 : 0,
        BinOp.Le => x <= y ? 1 : 0,
        BinOp.Gt => x > y ? 1 : 0,
        BinOp.Ge => x >= y ? 1 : 0,
        BinOp.Add => Checked(x + y, operation.Width, operation.Signed, mode, span),
        BinOp.Sub => Checked(x - y, operation.Width, operation.Signed, mode, span),
        _ => Checked(x * y, operation.Width, operation.Signed, mode, span),
    };

    private static long Checked(long result, int width, bool signed, ArithMode mode, SourceSpan span)
    {
        long limit = 1L << (signed ? width - 1 : width);
        if (mode != ArithMode.Wrap && (result >= limit || result < (signed ? -limit : 0)))
        {
            throw new ComptimeError(DiagnosticCode.CD4007, IntegerOverflow, span);
        }

        return result;
    }

    private Value? NarrowCast(ArithMode mode, Value source, TypeId sourceType, TypeId targetType, int size, SourceSpan span)
    {
        if (NarrowConversion(sourceType, targetType) is not { } conversion)
        {
            return null;
        }

        RequireDefined(source, span);
        return Scalars.Truncate(Checked(Scalars.Narrow(source.Bytes, conversion.FromSigned), conversion.Width, conversion.Signed, mode, span), size);
    }

    private (bool FromSigned, int Width, bool Signed)? NarrowConversion(TypeId sourceType, TypeId targetType)
    {
        TypeKind from = IrTypes.ScalarKind(_module, sourceType);
        TypeKind to = IrTypes.ScalarKind(_module, targetType);
        if (!IrTypes.IsInteger(from) || !IrTypes.IsInteger(to))
        {
            return null;
        }

        int width = IrTypes.BitWidth(to, _target);
        return width > NarrowBits || IrTypes.BitWidth(from, _target) > NarrowBits
            ? null
            : (IrTypes.IsSigned(from, _target), width, IrTypes.IsSigned(to, _target));
    }

    private static int ShiftCount(BigInteger count, int width) => (int)((long)(count & ShiftCountMask) & (width - 1));

    private static bool Compare(BinOp op, BigInteger x, BigInteger y) => op switch
    {
        BinOp.Eq => x == y,
        BinOp.Ne => x != y,
        BinOp.Lt => x < y,
        BinOp.Le => x <= y,
        BinOp.Gt => x > y,
        _ => x >= y,
    };

    private Value FloatBinop(BinOp op, double x, double y, TypeId type)
    {
        switch (op)
        {
            case BinOp.FAdd:
                return WriteFloat(x + y, type);
            case BinOp.FSub:
                return WriteFloat(x - y, type);
            case BinOp.FMul:
                return WriteFloat(x * y, type);
            case BinOp.FDiv:
                return WriteFloat(x / y, type);
            case BinOp.FRem:
                return WriteFloat(x % y, type);
            default:
                bool result = op switch
                {
                    BinOp.FEq => x == y,
                    BinOp.FNe => x != y,
                    BinOp.FLt => x < y,
                    BinOp.FLe => x <= y,
                    BinOp.FGt => x > y,
                    _ => x >= y,
                };
                return Scalars.Encode(result ? 1 : 0, 1);
        }
    }

    private Value PointerBinop(BinOp op, Value left, Value right, TypeId type, TypeId rightType, SourceSpan span)
    {
        Pointer? a = _memory.Resolve(left, 0, span);
        if (op is BinOp.Eq or BinOp.Ne)
        {
            Pointer? b = _memory.Resolve(right, 0, span);
            return Scalars.Encode((a == b) == (op == BinOp.Eq) ? 1 : 0, 1);
        }

        int elementSize = Math.Max(SizeOf(new TypeId(_module.Types[type.Index].A)), 1);
        if (op == BinOp.Sub && Kind(rightType) == TypeKind.Ptr)
        {
            Pointer? b = _memory.Resolve(right, 0, span);
            if (a is not { } first || b is not { } second || first.Allocation != second.Allocation)
            {
                throw new ComptimeError(DiagnosticCode.CD4007, PointerToInteger, span);
            }

            return Scalars.Encode((first.Offset - second.Offset) / elementSize, _target.PointerSize);
        }

        if (op is BinOp.Add or BinOp.Sub)
        {
            return OffsetPointer(op, a, right, elementSize, span);
        }

        throw new ComptimeError(DiagnosticCode.CD4010, PointerToInteger, span);
    }

    private Value OffsetPointer(BinOp op, Pointer? origin, Value count, int elementSize, SourceSpan span)
    {
        if (origin is not { } start)
        {
            throw new ComptimeError(DiagnosticCode.CD4007, NullDereference, span);
        }

        BigInteger steps = Scalars.Decode(count, 0, count.Size, true);
        int delta = (int)steps * elementSize * (op == BinOp.Add ? 1 : -1);
        return _memory.Handle(start with { Offset = start.Offset + delta });
    }

    private Value Unop(Rvalue rvalue, Value operand, TypeId type, SourceSpan span)
    {
        var op = (UnOp)rvalue.Op;
        if (op == UnOp.FNeg)
        {
            return WriteFloat(-ReadFloat(operand, type, span), type);
        }

        BigInteger x = ReadInteger(operand, type, span);
        int size = SizeOf(type);
        switch (op)
        {
            case UnOp.Not:
                return Scalars.Encode(x == 0 ? 1 : 0, size);
            case UnOp.BitNot:
                return Scalars.Encode(~x, size);
            default:
                TypeKind scalar = IrTypes.ScalarKind(_module, type);
                if (rvalue.Mode != ArithMode.Wrap && !Scalars.Fits(-x, IrTypes.BitWidth(scalar, _target), IrTypes.IsSigned(scalar, _target)))
                {
                    throw new ComptimeError(DiagnosticCode.CD4007, IntegerOverflow, span);
                }

                return Scalars.Encode(-x, size);
        }
    }

    private Value ExtendedDyn(Value source, TypeId target, SourceSpan span)
    {
        Value held = source.Part(_target.PointerSize, _target.PointerSize);
        RequireDefined(held, span);
        int index = (int)Scalars.Decode(held, 0, held.Size, false) - 1;
        if (index < 0 || index >= _module.Impls.Count)
        {
            throw new ComptimeError(DiagnosticCode.CD4010, NotAtComptime, span);
        }

        ImplDecl impl = _module.Impls[index];
        int extended = _module.Impls.FindIndex(candidate => candidate.Type == impl.Type && candidate.Interface.Index == _module.Types[target.Index].A);
        if (extended < 0)
        {
            throw new ComptimeError(DiagnosticCode.CD4010, NotAtComptime, span);
        }

        return MakePair(source.Part(0, _target.PointerSize), Scalars.Encode(extended + 1, _target.PointerSize));
    }

    private Value Cast(Rvalue rvalue, Value source, TypeId sourceType, SourceSpan span)
    {
        TypeId target = rvalue.Type;
        int size = SizeOf(target);
        switch ((CastKind)rvalue.Op)
        {
            case CastKind.IntInt when NarrowCast(rvalue.Mode, source, sourceType, target, size, span) is { } narrow:
                return narrow;
            case CastKind.IntInt:
                BigInteger number = ReadInteger(source, sourceType, span);
                TypeKind to = IrTypes.ScalarKind(_module, target);
                if (rvalue.Mode != ArithMode.Wrap && !Scalars.Fits(number, IrTypes.BitWidth(to, _target), IrTypes.IsSigned(to, _target)))
                {
                    throw new ComptimeError(DiagnosticCode.CD4007, IntegerOverflow, span);
                }

                return Scalars.Encode(number, size);
            case CastKind.IntEnum or CastKind.EnumInt:
                return Scalars.Encode(ReadInteger(source, sourceType, span), size);
            case CastKind.IntFloat:
                return WriteFloat((double)ReadInteger(source, sourceType, span), target);
            case CastKind.FloatFloat:
                return WriteFloat(ReadFloat(source, sourceType, span), target);
            case CastKind.FloatInt:
                return FloatToInteger(ReadFloat(source, sourceType, span), target, rvalue.Mode, span);
            case CastKind.PtrInt or CastKind.IntPtr:
                throw new ComptimeError(DiagnosticCode.CD4010, PointerToInteger, span);
            case CastKind.Bitcast when SizeOf(sourceType) != size:
                throw new ComptimeError(DiagnosticCode.CD2012, ResizingBitcast, span);
            case CastKind.PtrPtr or CastKind.Bitcast or CastKind.ErrorError:
                return source;
            case CastKind.SlicePtr:
                return source.Part(0, _target.PointerSize);
            case CastKind.DynUp:
                return ExtendedDyn(source, target, span);
            case CastKind.EnumError:
                return EnumToError(source, sourceType, span);
            default:
                return ErrorToEnum(source, target, span);
        }
    }

    private Value FloatToInteger(double number, TypeId target, ArithMode mode, SourceSpan span)
    {
        TypeKind to = IrTypes.ScalarKind(_module, target);
        int width = IrTypes.BitWidth(to, _target);
        bool signed = IrTypes.IsSigned(to, _target);
        BigInteger min = signed ? -(BigInteger.One << (width - 1)) : BigInteger.Zero;
        BigInteger max = signed ? (BigInteger.One << (width - 1)) - 1 : (BigInteger.One << width) - 1;
        if (double.IsNaN(number))
        {
            if (mode == ArithMode.Wrap)
            {
                return Scalars.Encode(0, SizeOf(target));
            }

            throw new ComptimeError(DiagnosticCode.CD4007, IntegerOverflow, span);
        }

        BigInteger truncated = double.IsInfinity(number) ? (number > 0 ? max + 1 : min - 1) : new BigInteger(Math.Truncate(number));
        if (Scalars.Fits(truncated, width, signed))
        {
            return Scalars.Encode(truncated, SizeOf(target));
        }

        if (mode == ArithMode.Wrap)
        {
            return Scalars.Encode(truncated > max ? max : min, SizeOf(target));
        }

        throw new ComptimeError(DiagnosticCode.CD4007, IntegerOverflow, span);
    }

    private Value EnumToError(Value source, TypeId enumType, SourceSpan span)
    {
        EnumDecl declaration = _module.Enums[_module.Types[enumType.Index].A];
        BigInteger value = ReadInteger(source, enumType, span);
        for (int i = 0; i < declaration.Members.Count; i++)
        {
            EnumMember member = _module.EnumMembers[declaration.Members.Start + i];
            if (member.Value == value)
            {
                TryError(_module.Text(member.Name), out int code);
                return Scalars.Encode(code, ErrorCodeSize);
            }
        }

        throw new ComptimeError(DiagnosticCode.CD4007, "invalid enum value", span);
    }

    private Value ErrorToEnum(Value source, TypeId enumType, SourceSpan span)
    {
        RequireDefined(source, span);
        string name = ErrorName((int)Scalars.Decode(source, 0, ErrorCodeSize, false));
        EnumDecl declaration = _module.Enums[_module.Types[enumType.Index].A];
        for (int i = 0; i < declaration.Members.Count; i++)
        {
            EnumMember member = _module.EnumMembers[declaration.Members.Start + i];
            if (_module.Text(member.Name) == name)
            {
                return Scalars.Encode((BigInteger)member.Value, SizeOf(enumType));
            }
        }

        throw new ComptimeError(DiagnosticCode.CD4007, "the error is not a member of the enum", span);
    }
}
