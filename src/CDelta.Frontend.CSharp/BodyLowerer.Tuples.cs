using CDelta.Ir;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Operations;
using TypeKind = CDelta.Ir.TypeKind;

namespace CDelta.Frontend.CSharp;

internal sealed partial class BodyLowerer
{
    private sealed record Compared(ITypeSymbol? Type, PlaceId Place, Compared[]? Literal, bool Absent);

    private OperandId LowerTupleBinary(ITupleBinaryOperation binary)
    {
        Compared left = Operand(binary.LeftOperand);
        Compared right = Operand(binary.RightOperand);
        return Compare(binary, left, right);
    }

    private Compared Operand(IOperation operation)
    {
        while (operation is IConversionOperation { IsImplicit: true, Type: { } converted } erasing && Erases(converted))
        {
            operation = erasing.Operand;
        }

        if (operation is ITupleOperation literal)
        {
            return new(literal.Type, default, [.. literal.Elements.Select(Operand)], false);
        }

        return IsAbsent(operation)
            ? new(null, default, null, true)
            : new(operation.Type, SpillToPlace(LowerValue(operation), SpanOf(operation)), null, false);
    }

    private static bool Erases(ITypeSymbol type) =>
        type.SpecialType is SpecialType.System_Object or SpecialType.System_Delegate
        || type is INamedTypeSymbol { IsTupleType: true } tuple && tuple.TupleElements.Any(element => Erases(element.Type));

    private static bool IsAbsent(IOperation operation)
    {
        while (operation is IConversionOperation conversion)
        {
            operation = conversion.Operand;
        }

        return operation is { ConstantValue: { HasValue: true, Value: null } } || operation is IDefaultValueOperation { Type.IsReferenceType: true };
    }

    private OperandId Compare(ITupleBinaryOperation binary, Compared left, Compared right)
    {
        SourceSpan span = SpanOf(binary);
        TypeId boolean = _builder.Primitive(TypeKind.Bool);
        bool equals = binary.OperatorKind == BinaryOperatorKind.Equals;

        if (left.Absent || right.Absent)
        {
            return CompareAbsent(binary, left.Absent ? right : left);
        }

        if (TypeMapper.IsNullable(left.Type) || TypeMapper.IsNullable(right.Type))
        {
            return CompareLifted(binary, left, right);
        }

        if (left.Literal is not null || right.Literal is not null || left.Type is INamedTypeSymbol { IsTupleType: true })
        {
            return CompareElements(binary, left, right);
        }

        if (TypeMapper.IsString(left.Type))
        {
            OperandId same = TextEquals(_f.Copy(left.Place), _f.Copy(right.Place), span);
            return equals ? same : Emit(boolean, _f.Unop(UnOp.Not, ArithMode.Default, same), span);
        }

        return ElementOperator(binary, left.Type!, right.Type!) is { } method
            ? CallOperator(method, [_f.Copy(left.Place), _f.Copy(right.Place)], ModeOf(binary), span)!.Value
            : Emit(boolean, _f.Binop(equals ? BinOp.Eq : BinOp.Ne, ArithMode.Default, _f.Copy(left.Place), _f.Copy(right.Place)), span);
    }

    private OperandId CompareAbsent(ITupleBinaryOperation binary, Compared other)
    {
        SourceSpan span = SpanOf(binary);
        TypeId boolean = _builder.Primitive(TypeKind.Bool);
        bool equals = binary.OperatorKind == BinaryOperatorKind.Equals;
        OperandId Constant(bool value) => _f.Const(_builder.BoolConstant(boolean, value));
        OperandId Negated(OperandId value) => equals ? value : Emit(boolean, _f.Unop(UnOp.Not, ArithMode.Default, value), span);

        if (other.Absent)
        {
            return Constant(equals);
        }

        if (TypeMapper.IsNullable(other.Type))
        {
            return Negated(Emit(boolean, _f.Unop(UnOp.Not, ArithMode.Default, Emit(boolean, _f.HasPayload(other.Place), span)), span));
        }

        if (IsNullableReference(other.Type))
        {
            return Negated(NullTest(_f.Copy(other.Place), span));
        }

        if (other.Type is IPointerTypeSymbol)
        {
            OperandId pointer = _f.Copy(other.Place);
            return Emit(boolean, _f.Binop(equals ? BinOp.Eq : BinOp.Ne, ArithMode.Default, pointer, _f.Const(_builder.NullConstant(OperandType(pointer)))), span);
        }

        return Constant(!equals);
    }

    private OperandId CompareLifted(ITupleBinaryOperation binary, Compared left, Compared right)
    {
        SourceSpan span = SpanOf(binary);
        TypeId boolean = _builder.Primitive(TypeKind.Bool);
        OperandId Present(Compared side) => TypeMapper.IsNullable(side.Type)
            ? Emit(boolean, _f.HasPayload(side.Place), span)
            : _f.Const(_builder.BoolConstant(boolean, true));
        OperandId leftPresent = Present(left);
        OperandId rightPresent = Present(right);
        LocalId result = NewTemp(boolean);
        BinOp op = binary.OperatorKind == BinaryOperatorKind.Equals ? BinOp.Eq : BinOp.Ne;
        _f.Assign(_f.LocalPlace(result), _f.Binop(op, ArithMode.Default, leftPresent, rightPresent), span);
        BlockId checkRight = _f.NewBlock();
        BlockId both = _f.NewBlock();
        BlockId join = _f.NewBlock();
        _f.Branch(leftPresent, checkRight, join, span);
        _f.SetBlock(checkRight);
        _f.Branch(rightPresent, both, join, span);
        _f.SetBlock(both);
        OperandId payloads = Compare(binary, Payload(left), Payload(right));
        _f.Assign(_f.LocalPlace(result), _f.Use(payloads), span);
        _f.Goto(join, span);
        _f.SetBlock(join);
        return _f.Copy(_f.LocalPlace(result));
    }

    private OperandId CompareElements(ITupleBinaryOperation binary, Compared left, Compared right)
    {
        SourceSpan span = SpanOf(binary);
        TypeId boolean = _builder.Primitive(TypeKind.Bool);
        bool equals = binary.OperatorKind == BinaryOperatorKind.Equals;
        LocalId result = NewTemp(boolean);
        _f.Assign(_f.LocalPlace(result), _f.Use(_f.Const(_builder.BoolConstant(boolean, equals))), span);
        BlockId decided = _f.NewBlock();
        BlockId join = _f.NewBlock();
        int count = left.Literal?.Length ?? ((INamedTypeSymbol)left.Type!).TupleElements.Length;
        for (int i = 0; i < count; i++)
        {
            OperandId element = Compare(binary, Element(left, i), Element(right, i));
            BlockId next = _f.NewBlock();
            _f.Branch(element, equals ? next : decided, equals ? decided : next, span);
            _f.SetBlock(next);
        }

        _f.Goto(join, span);
        _f.SetBlock(decided);
        _f.Assign(_f.LocalPlace(result), _f.Use(_f.Const(_builder.BoolConstant(boolean, !equals))), span);
        _f.Goto(join, span);
        _f.SetBlock(join);
        return _f.Copy(_f.LocalPlace(result));
    }

    private Compared Payload(Compared value) => TypeMapper.IsNullable(value.Type)
        ? new(((INamedTypeSymbol)value.Type!).TypeArguments[0], _f.Project(value.Place, ProjectionKind.Payload, 0), null, false)
        : value;

    private Compared Element(Compared tuple, int index) => tuple.Literal is { } literal
        ? literal[index]
        : new(((INamedTypeSymbol)tuple.Type!).TupleElements[index].Type, _f.Project(tuple.Place, ProjectionKind.Field, index), null, false);

    private IMethodSymbol? ElementOperator(ITupleBinaryOperation binary, ITypeSymbol left, ITypeSymbol right)
    {
        if (!MayDeclareOperators(left) && !MayDeclareOperators(right))
        {
            return null;
        }

        SemanticModel model = frontend.ModelOf(binary.Syntax.SyntaxTree);
        int position = binary.Syntax.SpanStart;
        string token = binary.OperatorKind == BinaryOperatorKind.Equals ? "==" : "!=";
        string comparison = "default(" + left.ToMinimalDisplayString(model, position) + ") " + token + " default(" + right.ToMinimalDisplayString(model, position) + ")";
        SymbolInfo bound = model.GetSpeculativeSymbolInfo(position, SyntaxFactory.ParseExpression(comparison), SpeculativeBindingOption.BindAsExpression);
        return UserOperator(bound.Symbol as IMethodSymbol);
    }

    private static bool MayDeclareOperators(ITypeSymbol type) =>
        type.TypeKind == Microsoft.CodeAnalysis.TypeKind.TypeParameter
        || type is { TypeKind: Microsoft.CodeAnalysis.TypeKind.Struct, SpecialType: SpecialType.None };
}
