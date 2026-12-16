using System.Text;
using CDelta.Ir;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;
using TypeKind = CDelta.Ir.TypeKind;

namespace CDelta.Frontend.CSharp;

internal sealed partial class BodyLowerer
{
    private const string ClampBoundsMessage = "Clamp: min is greater than max";
    private const string SignOfNaNMessage = "Sign: the value is not a number";

    private static bool IsMathMember(IMethodSymbol target) =>
        !target.IsExtern
        && target.ContainingType is { Name: "Math" or "MathF", ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true } }
        && target.Name is "Abs" or "Min" or "Max" or "Clamp" or "Sign";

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
        TypeKind bits = _module.Types[type.Index].Kind == TypeKind.F32 ? TypeKind.I32 : TypeKind.I64;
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
        OperandId inverted = Compare(BinOp.Gt, values[1], values[2], span);
        BlockId rejected = _f.NewBlock();
        BlockId accepted = _f.NewBlock();
        _f.Branch(inverted, rejected, accepted, span);
        _f.SetBlock(rejected);
        _f.Panic(PanicText(ClampBoundsMessage), span);
        _f.SetBlock(accepted);
        OperandId capped = Choose(type, Compare(BinOp.Gt, values[0], values[2], span), values[2], values[0], span);
        return Choose(type, Compare(BinOp.Lt, values[0], values[1], span), values[1], capped, span);
    }

    private OperandId LowerSign(TypeId type, bool isFloat, OperandId value, SourceSpan span)
    {
        TypeId result = _builder.Primitive(TypeKind.I32);
        if (isFloat)
        {
            BlockId rejected = _f.NewBlock();
            BlockId accepted = _f.NewBlock();
            _f.Branch(Compare(BinOp.Ne, value, value, span), rejected, accepted, span);
            _f.SetBlock(rejected);
            _f.Panic(PanicText(SignOfNaNMessage), span);
            _f.SetBlock(accepted);
        }

        OperandId zero = ZeroOf(type);
        OperandId one = _f.Const(_builder.IntConstant(result, 1));
        OperandId minusOne = _f.Const(_builder.IntConstant(result, -1));
        OperandId none = _f.Const(_builder.IntConstant(result, 0));
        OperandId negative = Choose(result, Compare(BinOp.Lt, value, zero, span), minusOne, none, span);
        return Choose(result, Compare(BinOp.Gt, value, zero, span), one, negative, span);
    }

    private OperandId PanicText(string text) =>
        _f.Const(_builder.BytesConstant(_builder.SliceOf(_builder.Primitive(TypeKind.U8), true), Encoding.UTF8.GetBytes(text)));
}
