using System.Numerics;
using CDelta.Diagnostics;
using CDelta.Ir;

namespace CDelta.Core.Comptime;

internal sealed partial class Interpreter
{
    private const int SliceLengthSize = 4;
    private const int ErrorCodeSize = 2;
    private const string NullDereference = "null pointer dereference";
    private const string BitFieldAtComptime = "bit-fields are not available at comptime";
    private const string ThreadLocalAtComptime = "thread-local storage is not available at comptime";

    private (Pointer Address, TypeId Type) Place(Body body, Allocation[] frame, PlaceId id, SourceSpan span)
    {
        Place place = body.Places[id.Index];
        Pointer address;
        TypeId type;
        switch (place.Base)
        {
            case PlaceBase.Local:
                address = new Pointer(frame[place.Id].Id, 0);
                type = body.Locals[place.Id].Type;
                break;
            case PlaceBase.Global:
                address = new Pointer(GlobalAllocation(new GlobalId(place.Id), span).Id, 0);
                type = _module.Globals[place.Id].Type;
                break;
            default:
                Value held = _memory.Read(new Pointer(frame[place.Id].Id, 0), _target.PointerSize, span);
                address = _memory.Resolve(held, 0, span) ?? throw new ComptimeError(DiagnosticCode.CD4007, NullDereference, span);
                type = IrTyper.Pointee(_module, body.Locals[place.Id].Type);
                break;
        }

        for (int i = 0; i < place.Projections.Count; i++)
        {
            Projection projection = body.Projections[place.Projections.Start + i];
            TypeNode node = _module.Types[type.Index];
            switch (projection.Kind)
            {
                case ProjectionKind.Field:
                    _layouts.OfStruct(new StructId(node.A));
                    FieldDecl field = _module.Fields[_module.Structs[node.A].Fields.Start + projection.Value];
                    if (field.BitWidth != FieldDecl.NoBits)
                    {
                        throw new ComptimeError(DiagnosticCode.CD4010, BitFieldAtComptime, span);
                    }

                    address = address with { Offset = address.Offset + field.Offset };
                    break;
                case ProjectionKind.Index:
                    TypeId elementType = new(node.A);
                    BigInteger index = ReadInteger(
                        Operand(body, frame, new OperandId(projection.Value), span),
                        IrTyper.OfOperand(_module, body, new OperandId(projection.Value)),
                        span);
                    if (node.Kind == TypeKind.Slice)
                    {
                        Value slice = _memory.Read(address, SizeOf(type), span);
                        address = _memory.Resolve(slice, 0, span) ?? new Pointer(0, 0);
                    }

                    address = address with { Offset = address.Offset + (int)index * SizeOf(elementType) };
                    break;
                default:
                    address = address with { Offset = address.Offset + PayloadOffset(type, span) };
                    break;
            }

            type = IrTyper.Project(_module, type, projection);
        }

        return (address, type);
    }

    private int PayloadOffset(TypeId container, SourceSpan span)
    {
        TypeNode node = _module.Types[container.Index];
        if (node.Kind != TypeKind.Union)
        {
            return 0;
        }

        _layouts.OfUnion(new UnionId(node.A));
        UnionDecl union = _module.Unions[node.A];
        int alignment = 1;
        for (int i = 0; i < union.Members.Count; i++)
        {
            alignment = Math.Max(alignment, AlignOf(_module.UnionMembers[union.Members.Start + i]));
        }

        return Scalars.AlignUp(SizeOf(union.Tag), alignment);
    }

    private int ResultErrorOffset(TypeId result)
    {
        TypeNode node = _module.Types[result.Index];
        return Scalars.AlignUp(SizeOf(new TypeId(node.A)), ErrorCodeSize);
    }

    private Value Operand(Body body, Allocation[] frame, OperandId id, SourceSpan span)
    {
        Operand operand = body.Operands[id.Index];
        switch (operand.Kind)
        {
            case OperandKind.Copy when body.Places[operand.A] is { Base: PlaceBase.Local, Projections.Count: 0 } local:
                Allocation slot = frame[local.Id];
                return _memory.Read(new Pointer(slot.Id, 0), slot.Data.Length, span);
            case OperandKind.Copy:
                (Pointer address, TypeId type) = Place(body, frame, new PlaceId(operand.A), span);
                return _memory.Read(address, SizeOf(type), span);
            case OperandKind.Const:
                return ConstantValue(new ConstId(operand.A));
            case OperandKind.FnRef:
                return Scalars.Encode(operand.A + 1, _target.PointerSize);
            default:
                return Value.Undefined(SizeOf(new TypeId(operand.A)));
        }
    }

    private byte[]? EmbeddedBytes(GlobalDecl declaration)
    {
        if (declaration.Initializer.IsNone || _module.Types[declaration.Type.Index].Kind != TypeKind.Array)
        {
            return null;
        }

        ConstNode initial = _module.Constants[declaration.Initializer.Index];
        return initial.Kind == ConstKind.Bytes ? _module.Bytes[initial.Bytes.Index] : null;
    }

    private Allocation GlobalAllocation(GlobalId id, SourceSpan span)
    {
        if (_globals.TryGetValue(id.Index, out Allocation? existing))
        {
            return existing;
        }

        _host.EnsureGlobal(id);
        GlobalDecl declaration = _module.Globals[id.Index];
        if (declaration.ThreadLocal)
        {
            throw new ComptimeError(DiagnosticCode.CD4010, ThreadLocalAtComptime, span);
        }

        if (declaration.Linkage == LinkageKind.Extern)
        {
            throw new ComptimeError(DiagnosticCode.CD4001, ExternCall, span);
        }

        byte[]? embedded = EmbeddedBytes(declaration);
        Allocation allocation = embedded is null
            ? _memory.Allocate(SizeOf(declaration.Type), AllocationKind.Global)
            : _memory.AllocateOver(embedded, AllocationKind.Global);
        allocation.Global = id;
        _globals.Add(id.Index, allocation);
        if (embedded is null && !declaration.Initializer.IsNone)
        {
            Value initial = ConstantValue(declaration.Initializer);
            Array.Copy(initial.Bytes, allocation.Data, initial.Size);
            Array.Copy(initial.Defined, allocation.Defined, initial.Size);
        }

        return allocation;
    }
}
