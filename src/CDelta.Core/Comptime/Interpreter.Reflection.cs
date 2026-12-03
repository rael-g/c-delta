using CDelta.Diagnostics;
using CDelta.Ir;

namespace CDelta.Core.Comptime;

internal sealed partial class Interpreter
{
    private const int KindSize = 4;
    private const string NameMember = "Name";
    private const string OffsetMember = "Offset";
    private const string TypeMember = "Type";
    private const string ValueMember = "Value";
    private const string NoSuchMember = "the type has no such member";

    private enum ReflectedKind
    {
        Bool,
        Int,
        Float,
        Pointer,
        Span,
        Struct,
        Enum,
        Union,
        Optional,
        Result,
        Delegate,
        FunctionPointer,
        Interface,
        Void,
    }

    private Value TypeInfoMember(string name, TypeId type, TypeId result, SourceSpan span)
    {
        TypeNode node = _module.Types[type.Index];
        switch (name)
        {
            case IrTyper.TypeInfoFieldsIntrinsic:
                return Described(result, FieldsOf(type));
            case IrTyper.TypeInfoMembersIntrinsic:
                return Described(result, MembersOf(type));
            case IrTyper.TypeInfoTypeArgumentsIntrinsic:
                return Handles(result, TypeArgumentsOf(node, span));
            case IrTyper.TypeInfoKindIntrinsic:
                return Scalars.Encode((int)KindOf(node.Kind, span), KindSize);
            case IrTyper.TypeInfoNameIntrinsic:
                return ByteSlice(System.Text.Encoding.UTF8.GetBytes(NameOf(node, span)));
            case IrTyper.TypeInfoSizeIntrinsic:
                return Scalars.Encode(SizeOf(type), SliceLengthSize);
            case IrTyper.TypeInfoAlignmentIntrinsic:
                return Scalars.Encode(AlignOf(type), SliceLengthSize);
            case IrTyper.TypeInfoSignedIntrinsic:
                TypeKind scalar = IrTypes.ScalarKind(_module, type);
                return Scalars.Encode(IrTypes.IsInteger(scalar) && IrTypes.IsSigned(scalar, _target) ? 1 : 0, 1);
            default:
                return node.Kind is TypeKind.Ptr or TypeKind.Slice or TypeKind.Optional or TypeKind.Array
                    ? _memory.TypeHandle(node.A)
                    : throw new ComptimeError(DiagnosticCode.CD4010, NoSuchMember, span);
        }
    }

    private List<Dictionary<string, Value>> FieldsOf(TypeId type)
    {
        TypeNode node = _module.Types[type.Index];
        var items = new List<Dictionary<string, Value>>();
        if (node.Kind != TypeKind.Struct)
        {
            return items;
        }

        _layouts.OfStruct(new StructId(node.A));
        StructDecl declaration = _module.Structs[node.A];
        for (int i = 0; i < declaration.Fields.Count; i++)
        {
            FieldDecl field = _module.Fields[declaration.Fields.Start + i];
            items.Add(new Dictionary<string, Value>
            {
                [NameMember] = ByteSlice(System.Text.Encoding.UTF8.GetBytes(_module.Text(field.Name))),
                [OffsetMember] = Scalars.Encode(field.Offset, SliceLengthSize),
                [TypeMember] = _memory.TypeHandle(IrSubstitution.FieldType(_module, node, i).Index),
            });
        }

        return items;
    }

    private List<Dictionary<string, Value>> MembersOf(TypeId type)
    {
        TypeNode node = _module.Types[type.Index];
        var items = new List<Dictionary<string, Value>>();
        if (node.Kind != TypeKind.Enum)
        {
            return items;
        }

        EnumDecl declaration = _module.Enums[node.A];
        for (int i = 0; i < declaration.Members.Count; i++)
        {
            EnumMember member = _module.EnumMembers[declaration.Members.Start + i];
            items.Add(new Dictionary<string, Value>
            {
                [NameMember] = ByteSlice(System.Text.Encoding.UTF8.GetBytes(_module.Text(member.Name))),
                [ValueMember] = Scalars.Encode((System.Numerics.BigInteger)member.Value, sizeof(long)),
            });
        }

        return items;
    }

    private IReadOnlyList<TypeId> TypeArgumentsOf(TypeNode node, SourceSpan span) => node.Kind switch
    {
        TypeKind.Struct => _host.TypeArgumentsOf(new StructId(node.A)),
        TypeKind.Slice or TypeKind.Optional => [new TypeId(node.A)],
        TypeKind.Result or TypeKind.Closure or TypeKind.Interface or TypeKind.Dyn or TypeKind.Union =>
            throw new ComptimeError(DiagnosticCode.CD4010, NoSuchMember, span),
        _ => [],
    };

    private Value Handles(TypeId slice, IReadOnlyList<TypeId> types)
    {
        int size = _target.PointerSize;
        Allocation data = _memory.Allocate(size * types.Count, AllocationKind.Constant);
        for (int i = 0; i < types.Count; i++)
        {
            Value handle = _memory.TypeHandle(types[i].Index);
            Array.Copy(handle.Bytes, 0, data.Data, i * size, size);
            Array.Fill(data.Defined, true, i * size, size);
        }

        var result = Value.Zero(SizeOf(slice));
        result.Put(0, _memory.Handle(new Pointer(data.Id, 0)));
        result.Put(size, Scalars.Encode(types.Count, SliceLengthSize));
        return result;
    }

    private Value Described(TypeId slice, List<Dictionary<string, Value>> items)
    {
        var element = new TypeId(_module.Types[slice.Index].A);
        StructId id = new(_module.Types[element.Index].A);
        _layouts.OfStruct(id);
        StructDecl declaration = _module.Structs[id.Index];
        int size = SizeOf(element);
        Allocation data = _memory.Allocate(size * items.Count, AllocationKind.Constant);
        for (int i = 0; i < items.Count; i++)
        {
            for (int j = 0; j < declaration.Fields.Count; j++)
            {
                FieldDecl field = _module.Fields[declaration.Fields.Start + j];
                Value value = items[i][_module.Text(field.Name)];
                Array.Copy(value.Bytes, 0, data.Data, (i * size) + field.Offset, value.Size);
                Array.Fill(data.Defined, true, (i * size) + field.Offset, value.Size);
            }
        }

        var result = Value.Zero(SizeOf(slice));
        result.Put(0, _memory.Handle(new Pointer(data.Id, 0)));
        result.Put(_target.PointerSize, Scalars.Encode(items.Count, SliceLengthSize));
        return result;
    }

    private static ReflectedKind KindOf(TypeKind kind, SourceSpan span) => kind switch
    {
        TypeKind.Bool => ReflectedKind.Bool,
        TypeKind.F16 or TypeKind.F32 or TypeKind.F64 => ReflectedKind.Float,
        TypeKind.Ptr => ReflectedKind.Pointer,
        TypeKind.Slice => ReflectedKind.Span,
        TypeKind.Struct => ReflectedKind.Struct,
        TypeKind.Enum => ReflectedKind.Enum,
        TypeKind.Union => ReflectedKind.Union,
        TypeKind.Optional => ReflectedKind.Optional,
        TypeKind.Result => ReflectedKind.Result,
        TypeKind.Closure => ReflectedKind.Delegate,
        TypeKind.Fn => ReflectedKind.FunctionPointer,
        TypeKind.Interface or TypeKind.Dyn => ReflectedKind.Interface,
        TypeKind.Void => ReflectedKind.Void,
        _ when IrTypes.IsInteger(kind) => ReflectedKind.Int,
        _ => throw new ComptimeError(DiagnosticCode.CD4010, NoSuchMember, span),
    };

    private string NameOf(TypeNode node, SourceSpan span)
    {
        switch (node.Kind)
        {
            case TypeKind.Struct:
                return SimpleName(_module.Text(_module.Structs[node.A].Name));
            case TypeKind.Enum:
                return SimpleName(_module.Text(_module.Enums[node.A].Name));
            case TypeKind.Bool:
                return nameof(Boolean);
            case TypeKind.I8:
                return nameof(SByte);
            case TypeKind.I16:
                return nameof(Int16);
            case TypeKind.I32:
                return nameof(Int32);
            case TypeKind.I64:
                return nameof(Int64);
            case TypeKind.I128:
                return nameof(Int128);
            case TypeKind.U8:
                return nameof(Byte);
            case TypeKind.U16:
                return nameof(UInt16);
            case TypeKind.U32:
                return nameof(UInt32);
            case TypeKind.U64:
                return nameof(UInt64);
            case TypeKind.U128:
                return nameof(UInt128);
            case TypeKind.ISize:
                return nameof(IntPtr);
            case TypeKind.USize:
                return nameof(UIntPtr);
            case TypeKind.F16:
                return nameof(Half);
            case TypeKind.F32:
                return nameof(Single);
            case TypeKind.F64:
                return nameof(Double);
            default:
                throw new ComptimeError(DiagnosticCode.CD4010, NoSuchMember, span);
        }
    }

    private static string SimpleName(string name)
    {
        int arguments = name.IndexOfAny(['<', '`']);
        string definition = arguments < 0 ? name : name[..arguments];
        return definition[(definition.LastIndexOf('.') + 1)..];
    }
}
