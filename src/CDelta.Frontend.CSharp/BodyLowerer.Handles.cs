using System.Text;
using CDelta.Frontend.CSharp.Rules;
using CDelta.Ir;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.FlowAnalysis;
using Microsoft.CodeAnalysis.Operations;
using TypeKind = CDelta.Ir.TypeKind;

namespace CDelta.Frontend.CSharp;

internal sealed partial class BodyLowerer
{
    private const string StaleHandle = "stale handle";
    private const int SlotField = 0;
    private const int GenerationField = 1;
    private const int GenerationOffset = -8;
    private const int BorrowsOffset = -16;

    private readonly List<PlaceId> _checked = [];
    private readonly Dictionary<(ControlFlowGraph Cfg, CaptureId Id), PlaceId[]> _captureChecks = [];

    private static bool IsHandleAccessor(IOperation operation) =>
        operation is IPropertyReferenceOperation reference && HandledMembers.IsStub(reference.Property)
        && HandledMembers.Member(reference.Property) is IPropertySymbol { RefKind: RefKind.None, SetMethod: not null } member
        && !IsStoredProperty(member);

    private static bool IsStoredProperty(IPropertySymbol property) =>
        TypeMapper.BackingFieldOf(property) is { IsStatic: false }
        && property.GetMethod!.DeclaringSyntaxReferences.All(reference => reference.GetSyntax() is Microsoft.CodeAnalysis.CSharp.Syntax.AccessorDeclarationSyntax { Body: null, ExpressionBody: null }
            or Microsoft.CodeAnalysis.CSharp.Syntax.ParameterSyntax);

    private PlaceId HandleValue(IOperation instance)
    {
        OperandId value = LowerValue(instance);
        return _f.LocalPlace(Spill(value, SpanOf(instance)));
    }

    private LocalId Reach(PlaceId handle, SourceSpan span)
    {
        PlaceId held = _f.Project(handle, ProjectionKind.Field, SlotField);
        TypeId pointer = IrTyper.OfPlace(_module, _body, held);
        LocalId slot = Spill(_f.Copy(held), span);
        TypeId boolean = _builder.Primitive(TypeKind.Bool);
        BlockId stale = _f.NewBlock();
        BlockId present = _f.NewBlock();
        BlockId live = _f.NewBlock();
        OperandId empty = Emit(boolean, _f.Binop(BinOp.Eq, ArithMode.Default, _f.Copy(_f.LocalPlace(slot)), _f.Const(_builder.NullConstant(pointer))), span);
        _f.Branch(empty, stale, present, span);
        _f.SetBlock(present);
        TypeId generation = _builder.Primitive(TypeKind.U64);
        OperandId found = _f.Copy(Header(slot, GenerationOffset, generation, span));
        OperandId expected = _f.Copy(_f.Project(handle, ProjectionKind.Field, GenerationField));
        _f.Branch(Emit(boolean, _f.Binop(BinOp.Ne, ArithMode.Default, found, expected), span), stale, live, span);
        _f.SetBlock(stale);
        _f.Panic(_f.Const(_builder.BytesConstant(_builder.SliceOf(_builder.Primitive(TypeKind.U8), true), Encoding.UTF8.GetBytes(StaleHandle))), span);
        _f.SetBlock(live);
        return slot;
    }

    private PlaceId Header(LocalId slot, int offset, TypeId held, SourceSpan span)
    {
        TypeId bytes = _builder.Pointer(_builder.Primitive(TypeKind.U8), TypeFlags.Nullable | TypeFlags.Many);
        OperandId start = Emit(bytes, _f.Cast(CastKind.PtrPtr, ArithMode.Default, _f.Copy(_f.LocalPlace(slot)), bytes), span);
        OperandId moved = Emit(bytes, _f.Binop(BinOp.Add, ArithMode.Default, start, _f.Const(_builder.IntConstant(_builder.Primitive(TypeKind.ISize), offset))), span);
        TypeId typed = _builder.Pointer(held, TypeFlags.Nullable | TypeFlags.Many);
        OperandId pointer = Emit(typed, _f.Cast(CastKind.PtrPtr, ArithMode.Default, moved, typed), span);
        return _f.DerefPlace(Spill(pointer, span));
    }

    private void Borrow(LocalId slot, BinOp change, SourceSpan span)
    {
        TypeId count = _builder.Primitive(TypeKind.ISize);
        PlaceId borrows = Header(slot, BorrowsOffset, count, span);
        OperandId next = Emit(count, _f.Binop(change, ArithMode.Wrap, _f.Copy(borrows), _f.Const(_builder.IntConstant(count, 1))), span);
        _f.Assign(borrows, _f.Use(next), span);
    }

    private LocalId[] BorrowAll(PlaceId[] handles, SourceSpan span)
    {
        var slots = new LocalId[handles.Length];
        for (int i = 0; i < handles.Length; i++)
        {
            slots[i] = Reach(handles[i], span);
            Borrow(slots[i], BinOp.Add, span);
        }

        return slots;
    }

    private void ReturnAll(LocalId[] slots, SourceSpan span)
    {
        foreach (LocalId slot in slots)
        {
            Borrow(slot, BinOp.Sub, span);
        }
    }

    private void Recheck(PlaceId[] handles, SourceSpan span)
    {
        foreach (PlaceId handle in handles)
        {
            Reach(handle, span);
            _checked.Add(handle);
        }
    }

    private PlaceId HandlePlace(IPropertyReferenceOperation reference)
    {
        SourceSpan span = SpanOf(reference);
        int mark = _checked.Count;
        PlaceId handle = HandleValue(reference.Instance!);
        ISymbol member = HandledMembers.Member(reference.Property);
        if (member is IPropertySymbol { RefKind: not RefKind.None } viewed)
        {
            OperandId pointer = CallHandleAccessor(reference, viewed.GetMethod!, null, handle)!.Value;
            Truncate(mark);
            _checked.Add(handle);
            return _f.DerefPlace(Spill(pointer, span));
        }

        if (member is IPropertySymbol computed && !IsStoredProperty(computed))
        {
            OperandId value = CallHandleAccessor(reference, computed.GetMethod!, null, handle)!.Value;
            Truncate(mark);
            return _f.LocalPlace(Spill(value, span));
        }

        IFieldSymbol field = member as IFieldSymbol ?? TypeMapper.BackingFieldOf((IPropertySymbol)member)!;
        LocalId slot = Reach(handle, span);
        Truncate(mark);
        _checked.Add(handle);
        return _f.Project(_f.DerefPlace(slot), ProjectionKind.Field, frontend.Types.FieldIndex(field.ContainingType, field));
    }

    private void Truncate(int count) => _checked.RemoveRange(count, _checked.Count - count);

    private OperandId? CallHandleAccessor(IPropertyReferenceOperation reference, IMethodSymbol accessor, OperandId? assigned, PlaceId handle)
    {
        SourceSpan span = SpanOf(reference);
        IOperation instance = reference.Instance!;
        LocalId slot = Reach(handle, span);
        Borrow(slot, BinOp.Add, span);
        _held[instance] = _f.DerefPlace(slot);
        try
        {
            frontend.Referenced(accessor, reference.Syntax.GetLocation());
            return LowerDirectCall(accessor, instance, reference.Arguments, assigned, span);
        }
        finally
        {
            _held.Remove(instance);
            Borrow(slot, BinOp.Sub, span);
        }
    }

    private OperandId? LowerHandleCall(IInvocationOperation invocation, SourceSpan span)
    {
        var member = (IMethodSymbol)HandledMembers.Member(invocation.TargetMethod);
        IOperation instance = invocation.Instance!;
        PlaceId handle = HandleValue(instance);
        LocalId slot = LocalId.None;
        frontend.Referenced(member, invocation.Syntax.GetLocation());
        try
        {
            return LowerDirectCall(member, instance, invocation.Arguments, null, span, () =>
            {
                slot = Reach(handle, span);
                Borrow(slot, BinOp.Add, span);
                _held[instance] = _f.DerefPlace(slot);
            }, () =>
            {
                _held.Remove(instance);
                Borrow(slot, BinOp.Sub, span);
            });
        }
        finally
        {
            _held.Remove(instance);
        }
    }

    private void RequireWritable(IOperation target)
    {
        for (IOperation? part = target; part is not null;)
        {
            if (part != target && part is IPropertyReferenceOperation reference && HandledMembers.IsStub(reference.Property)
                && HandledMembers.Member(reference.Property) is IPropertySymbol { RefKind: RefKind.None } computed && !IsStoredProperty(computed))
            {
                throw new UnsupportedConstructException("the value of a property read through a handle is a copy; assign the whole property", target.Syntax.GetLocation());
            }

            part = part switch
            {
                IFieldReferenceOperation { Instance: { Type.IsValueType: true } owner } => owner,
                IArrayElementReferenceOperation element => element.ArrayReference,
                _ => null,
            };
        }
    }
}
