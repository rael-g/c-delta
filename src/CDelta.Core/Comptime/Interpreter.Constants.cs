using System.Numerics;
using CDelta.Diagnostics;
using CDelta.Ir;

namespace CDelta.Core.Comptime;

internal sealed partial class Interpreter
{
    private const int OptionalHasSize = 1;

    public Value ConstantValue(ConstId id)
    {
        ConstNode node = _module.Constants[id.Index];
        int size = SizeOf(node.Type);
        switch (node.Kind)
        {
            case ConstKind.Int:
            case ConstKind.Float:
            case ConstKind.Bool:
                if (!_scalarConstants.TryGetValue(id.Index, out Value? scalar))
                {
                    scalar = Scalars.Encode((BigInteger)node.Value, size);
                    _scalarConstants.Add(id.Index, scalar);
                }

                return scalar;
            case ConstKind.Type:
                return _memory.TypeHandle((int)node.Value);
            case ConstKind.Function:
                var function = Value.Zero(size);
                function.Put(0, Scalars.Encode((BigInteger)node.Value + 1, _target.PointerSize));
                return function;
            case ConstKind.Address:
                Allocation addressed = GlobalAllocation(new GlobalId((int)node.Value), SourceSpan.None);
                return _memory.Handle(new Pointer(addressed.Id, node.Offset));
            case ConstKind.Dyn:
                var self = new ConstId(_module.TypeLists[node.Items.Index][0]);
                return MakePair(ConstantValue(self), Scalars.Encode((BigInteger)node.Value + 1, _target.PointerSize));
            case ConstKind.Null:
                return Value.Zero(size);
            case ConstKind.Undef:
                return Value.Undefined(size);
            case ConstKind.Error:
                TryError(_module.Strings[(int)node.Value], out int code);
                return Scalars.Encode(code, size);
            case ConstKind.Bytes:
                return BytesValue(node, size);
            default:
                return AggregateValue(node, size);
        }
    }

    private Value BytesValue(ConstNode node, int size)
    {
        byte[] data = _module.Bytes[node.Bytes.Index];
        if (_module.Types[node.Type.Index].Kind == TypeKind.Array)
        {
            var held = Value.Zero(size);
            Array.Copy(data, held.Bytes, data.Length);
            return held;
        }

        if (!_byteConstants.TryGetValue(node.Bytes.Index, out Pointer pointer))
        {
            Allocation allocation = _memory.Allocate(data.Length + 1, AllocationKind.Constant);
            Array.Copy(data, allocation.Data, data.Length);
            Array.Fill(allocation.Defined, true);
            pointer = new Pointer(allocation.Id, 0);
            _byteConstants.Add(node.Bytes.Index, pointer);
        }

        var result = Value.Zero(size);
        result.Put(0, _memory.Handle(pointer));
        if (_module.Types[node.Type.Index].Kind == TypeKind.Slice)
        {
            result.Put(_target.PointerSize, Scalars.Encode(data.Length, SliceLengthSize));
        }

        return result;
    }

    private Value AggregateValue(ConstNode node, int size)
    {
        int[] items = _module.TypeLists[node.Items.Index];
        TypeNode type = _module.Types[node.Type.Index];
        var result = Value.Zero(size);
        switch (type.Kind)
        {
            case TypeKind.Array when Kind(new TypeId(type.A)) == TypeKind.U8 && items.All(item => _module.Constants[item].Kind == ConstKind.Int):
                for (int i = 0; i < items.Length; i++)
                {
                    result.Bytes[i] = (byte)_module.Constants[items[i]].Value;
                }

                break;
            case TypeKind.Array:
                int elementSize = SizeOf(new TypeId(type.A));
                for (int i = 0; i < items.Length; i++)
                {
                    result.Put(i * elementSize, ConstantValue(new ConstId(items[i])));
                }

                break;
            case TypeKind.Struct:
                _layouts.OfStruct(new StructId(type.A));
                StructDecl declaration = _module.Structs[type.A];
                for (int i = 0; i < items.Length; i++)
                {
                    FieldDecl field = _module.Fields[declaration.Fields.Start + i];
                    if (field.BitWidth != FieldDecl.NoBits)
                    {
                        throw new ComptimeError(DiagnosticCode.CD4010, BitFieldAtComptime, SourceSpan.None);
                    }

                    result.Put(field.Offset, ConstantValue(new ConstId(items[i])));
                }

                break;
            case TypeKind.Optional:
                result.Put(0, ConstantValue(new ConstId(items[0])));
                result.Put(SizeOf(new TypeId(type.A)), ConstantValue(new ConstId(items[1])));
                break;
            case TypeKind.Result:
                if (items.Length > 1)
                {
                    result.Put(0, ConstantValue(new ConstId(items[0])));
                }

                result.Put(ResultErrorOffset(node.Type), ConstantValue(new ConstId(items[^1])));
                break;
            case TypeKind.Slice:
                result.Put(0, ConstantValue(new ConstId(items[0])));
                result.Put(_target.PointerSize, ConstantValue(new ConstId(items[1])));
                break;
        }

        return result;
    }
}
