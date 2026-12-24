using CDelta.Ir;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;
using TypeKind = CDelta.Ir.TypeKind;

namespace CDelta.Frontend.CSharp;

internal sealed partial class BodyLowerer
{
    private const ulong DoubleInfinityBits = 0x7FF0000000000000UL;
    private const ulong DoubleSignBit = 0x8000000000000000UL;
    private const ulong SingleInfinityBits = 0x7F800000UL;
    private const ulong SingleSignBit = 0x80000000UL;
    private const ulong HalfInfinityBits = 0x7C00UL;
    private const ulong HalfSignBit = 0x8000UL;
    private const ulong HalfOneBits = 0x3C00UL;
    private const ulong HalfLargestBits = 0x7BFFUL;
    private const ulong HalfSmallestPositiveBits = 0x0001UL;
    private const ulong HalfDefaultNaNBits = 0xFE00UL;
    private const string ClampBoundsMessage = "Clamp: min is greater than max";
    private const string SignOfNaNMessage = "Sign: the value is not a number";

    private static bool IsMathMember(IMethodSymbol target) =>
        !target.IsExtern
        && target.ContainingType is { Name: "Math" or "MathF", ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true } }
        && target.Name is "Abs" or "Min" or "Max" or "Clamp" or "Sign";

    private static bool IsClassifier(IMethodSymbol target) =>
        !target.IsExtern
        && target.ContainingType is
        {
            Name: "Double" or "Single" or "Half",
            ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true },
        }
        && target.Name is "IsNaN" or "IsInfinity" or "IsFinite" or "IsNegative";

    private OperandId LowerClassifier(IInvocationOperation invocation, IMethodSymbol target, SourceSpan span)
    {
        OperandId value = Snapshot(LowerValue(invocation.Arguments[0].Value), span);
        TypeId type = OperandType(value);
        switch (target.Name)
        {
            case "IsNaN":
                return Compare(BinOp.Ne, value, value, span);
            case "IsNegative":
                return IsNegative(value, span);
            case "IsFinite":
                OperandId difference = Emit(type, _f.Binop(BinOp.Sub, ArithMode.Default, value, value), span);
                return Compare(BinOp.Eq, difference, ZeroOf(type), span);
            default:
                (ulong infinity, ulong sign) = _module.Types[type.Index].Kind switch
                {
                    TypeKind.F16 => (HalfInfinityBits, HalfSignBit),
                    TypeKind.F32 => (SingleInfinityBits, SingleSignBit),
                    _ => (DoubleInfinityBits, DoubleSignBit),
                };
                OperandId positive = Compare(BinOp.Eq, value, _f.Const(_builder.FloatConstant(type, infinity)), span);
                OperandId negativeInfinity =
                    _f.Const(_builder.FloatConstant(type, infinity | sign));
                OperandId negative = Compare(BinOp.Eq, value, negativeInfinity, span);
                return Choose(BoolType(), positive, positive, negative, span);
        }
    }

    private static bool IsHalfComparison(IMethodSymbol target) =>
        target is
        {
            IsStatic: false,
            Name: "Equals" or "CompareTo",
            Parameters: [{ Type: var other }],
        }
        && TypeMapper.CorelibNumberKind(target.ContainingType) == TypeKind.F16
        && SymbolEqualityComparer.Default.Equals(other, target.ContainingType);

    private OperandId LowerHalfComparison(
        IInvocationOperation invocation,
        IMethodSymbol target,
        SourceSpan span)
    {
        OperandId left = Snapshot(LowerValue(invocation.Instance!), span);
        OperandId right = Snapshot(LowerValue(invocation.Arguments[0].Value), span);
        OperandId equal = Compare(BinOp.Eq, left, right, span);
        if (target.Name == "Equals")
        {
            OperandId leftNaN = Compare(BinOp.Ne, left, left, span);
            OperandId rightNaN = Compare(BinOp.Ne, right, right, span);
            OperandId bothNaN = Choose(BoolType(), leftNaN, rightNaN, equal, span);
            return Choose(BoolType(), equal, equal, bothNaN, span);
        }

        TypeId result = _builder.Primitive(TypeKind.I32);
        OperandId Answer(int value) => _f.Const(_builder.IntConstant(result, value));
        OperandId rightIsNaN = Compare(BinOp.Ne, right, right, span);
        OperandId leftOnly = Choose(result, rightIsNaN, Answer(0), Answer(-1), span);
        OperandId leftIsNaN = Compare(BinOp.Ne, left, left, span);
        OperandId unordered = Choose(result, leftIsNaN, leftOnly, Answer(1), span);
        OperandId same = Choose(result, equal, Answer(0), unordered, span);
        OperandId above = Compare(BinOp.Gt, left, right, span);
        OperandId greater = Choose(result, above, Answer(1), same, span);
        return Choose(result, Compare(BinOp.Lt, left, right, span), Answer(-1), greater, span);
    }

    private OperandId LowerHalfBound(string name, TypeId type)
    {
        ulong bits = name switch
        {
            "Epsilon" => HalfSmallestPositiveBits,
            "MaxValue" => HalfLargestBits,
            "MinValue" => HalfSignBit | HalfLargestBits,
            "NaN" => HalfDefaultNaNBits,
            "PositiveInfinity" => HalfInfinityBits,
            "NegativeInfinity" => HalfSignBit | HalfInfinityBits,
            "NegativeZero" => HalfSignBit,
            "NegativeOne" => HalfSignBit | HalfOneBits,
            "One" => HalfOneBits,
            _ => 0,
        };
        return _f.Const(_builder.FloatConstant(type, bits));
    }

    private OperandId LowerMath(IInvocationOperation invocation, IMethodSymbol target, SourceSpan span)
    {
        var values = new OperandId[invocation.Arguments.Length];
        foreach (IArgumentOperation argument in invocation.Arguments)
        {
            values[argument.Parameter!.Ordinal] = Snapshot(LowerValue(argument.Value), span);
        }

        TypeId type = OperandType(values[0]);
        bool isFloat = IrTypes.IsFloat(_module.Types[type.Index].Kind);
        switch (target.Name)
        {
            case "Abs":
                OperandId negated = Emit(type, _f.Unop(UnOp.Neg, ModeOf(invocation), values[0]), span);
                return Choose(type, Compare(BinOp.Lt, values[0], ZeroOf(type), span), negated, values[0], span);
            case "Min":
                return isFloat ? FloatMin(type, values[0], values[1], span) : Choose(type, Compare(BinOp.Lt, values[0], values[1], span), values[0], values[1], span);
            case "Max":
                return isFloat ? FloatMax(type, values[0], values[1], span) : Choose(type, Compare(BinOp.Gt, values[0], values[1], span), values[0], values[1], span);
            case "Clamp":
                return LowerClamp(type, values, span);
            default:
                return LowerSign(type, isFloat, values[0], span);
        }
    }

    private OperandId Compare(BinOp op, OperandId left, OperandId right, SourceSpan span) =>
        Emit(BoolType(), _f.Binop(op, ArithMode.Default, left, right), span);

    private OperandId ZeroOf(TypeId type)
    {
        TypeKind kind = _module.Types[type.Index].Kind;
        return IrTypes.IsFloat(kind)
            ? _f.Const(_builder.FloatConstant(type, 0))
            : _f.Const(_builder.IntConstant(type, 0));
    }

    private OperandId Choose(TypeId type, OperandId condition, OperandId whenTrue, OperandId whenFalse, SourceSpan span)
    {
        LocalId result = NewTemp(type);
        BlockId taken = _f.NewBlock();
        BlockId skipped = _f.NewBlock();
        BlockId join = _f.NewBlock();
        _f.Branch(condition, taken, skipped, span);
        _f.SetBlock(taken);
        _f.Assign(_f.LocalPlace(result), _f.Use(whenTrue), span);
        _f.Goto(join, span);
        _f.SetBlock(skipped);
        _f.Assign(_f.LocalPlace(result), _f.Use(whenFalse), span);
        _f.Goto(join, span);
        _f.SetBlock(join);
        return _f.Copy(_f.LocalPlace(result));
    }

    private OperandId IsNegative(OperandId value, SourceSpan span)
    {
        TypeId type = OperandType(value);
        TypeKind bits = _module.Types[type.Index].Kind switch
        {
            TypeKind.F16 => TypeKind.I16,
            TypeKind.F32 => TypeKind.I32,
            _ => TypeKind.I64,
        };
        TypeId integer = _builder.Primitive(bits);
        OperandId raw = Emit(integer, _f.Cast(CastKind.Bitcast, ArithMode.Default, value, integer), span);
        return Compare(BinOp.Lt, raw, _f.Const(_builder.IntConstant(integer, 0)), span);
    }

    private OperandId FloatMax(TypeId type, OperandId x, OperandId y, SourceSpan span)
    {
        OperandId different = Compare(BinOp.Ne, x, y, span);
        OperandId xIsNaN = Compare(BinOp.Ne, x, x, span);
        OperandId larger = Choose(type, Compare(BinOp.Lt, y, x, span), x, y, span);
        OperandId whenDifferent = Choose(type, xIsNaN, x, larger, span);
        OperandId whenEqual = Choose(type, IsNegative(y, span), x, y, span);
        return Choose(type, different, whenDifferent, whenEqual, span);
    }

    private OperandId FloatMin(TypeId type, OperandId x, OperandId y, SourceSpan span)
    {
        OperandId different = Compare(BinOp.Ne, x, y, span);
        OperandId xIsNaN = Compare(BinOp.Ne, x, x, span);
        OperandId smaller = Choose(type, Compare(BinOp.Lt, x, y, span), x, y, span);
        OperandId whenDifferent = Choose(type, xIsNaN, x, smaller, span);
        OperandId whenEqual = Choose(type, IsNegative(x, span), x, y, span);
        return Choose(type, different, whenDifferent, whenEqual, span);
    }

    private OperandId LowerClamp(TypeId type, OperandId[] values, SourceSpan span)
    {
        _f.Check(CheckKind.Argument, Compare(BinOp.Le, values[1], values[2], span), ClampBoundsMessage, span);
        OperandId capped = Choose(type, Compare(BinOp.Gt, values[0], values[2], span), values[2], values[0], span);
        return Choose(type, Compare(BinOp.Lt, values[0], values[1], span), values[1], capped, span);
    }

    private OperandId LowerSign(TypeId type, bool isFloat, OperandId value, SourceSpan span)
    {
        TypeId result = _builder.Primitive(TypeKind.I32);
        if (isFloat)
        {
            _f.Check(CheckKind.Argument, Compare(BinOp.Eq, value, value, span), SignOfNaNMessage, span);
        }

        OperandId zero = ZeroOf(type);
        OperandId one = _f.Const(_builder.IntConstant(result, 1));
        OperandId minusOne = _f.Const(_builder.IntConstant(result, -1));
        OperandId none = _f.Const(_builder.IntConstant(result, 0));
        OperandId negative = Choose(result, Compare(BinOp.Lt, value, zero, span), minusOne, none, span);
        return Choose(result, Compare(BinOp.Gt, value, zero, span), one, negative, span);
    }
}
