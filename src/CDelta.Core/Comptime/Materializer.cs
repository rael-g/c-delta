using System.Numerics;
using CDelta.Diagnostics;
using CDelta.Ir;

namespace CDelta.Core.Comptime;

internal sealed class Materializer(Module module, Target target, TypeLayouts layouts, Interpreter interpreter, bool isResult)
{
    private const int LengthSize = 4;
    private const string UndefinedResult = "a comptime result contains an undefined value";
    private const string PointerResult = "a comptime result holds a pointer";
    private const string DynResult = "a comptime result holds an interface value";
    private const string UnionResult = "a comptime result holds a union";
    private const string HeapKeyPrefix = "synthetic:heap:";

    private readonly ModuleBuilder _builder = new(module);

    public ConstId Materialize(Value value, TypeId type, SourceSpan span)
    {
        TypeNode node = module.Types[type.Index];
        switch (node.Kind)
        {
            case TypeKind.ComptimeType or TypeKind.ComptimeTypeInfo:
                return _builder.TypeConstant(new TypeId(interpreter.Memory.ResolveType(value, span)), node.Kind);
            case TypeKind.Void:
            case TypeKind.NoReturn:
                return _builder.UndefConstant(type);
            case TypeKind.Bool:
                return _builder.BoolConstant(type, Defined(value, 0, 1, span)[0] != 0);
            case TypeKind.F16 or TypeKind.F32 or TypeKind.F64:
                Value bits = Part(value, 0, value.Size, span);
                return _builder.FloatConstant(type, (ulong)Scalars.Decode(bits, 0, bits.Size, false));
            case TypeKind.Enum:
                return _builder.IntConstant(type, Scalars.ToInt128(IntegerOf(value, module.Enums[node.A].Underlying, span)));
            case TypeKind.ErrorSet or TypeKind.AnyError:
                return ErrorOf(value, type, span);
            case TypeKind.Fn:
                return FunctionOf(value, type, span);
            case TypeKind.Closure:
                if (interpreter.Memory.Resolve(Part(value, target.PointerSize, target.PointerSize, span), 0, span) is not null)
                {
                    throw new ComptimeError(DiagnosticCode.CD4006, PointerResult, span);
                }

                return FunctionOf(value, type, span);
            case TypeKind.Dyn:
                return DynOf(value, type, span);
            case TypeKind.Ptr:
                return PointerOf(value, type, span);
            case TypeKind.Slice:
                return SliceOf(value, type, span);
            case TypeKind.Array:
                return ArrayOf(value, type, node, span);
            case TypeKind.Struct:
                return StructOf(value, type, node, span);
            case TypeKind.Optional:
                return OptionalOf(value, type, node, span);
            case TypeKind.Result:
                return ResultOf(value, type, node, span);
            case TypeKind.Union:
                throw new ComptimeError(DiagnosticCode.CD4006, UnionResult, span);
            default:
                return _builder.IntConstant(type, Scalars.ToInt128(IntegerOf(value, type, span)));
        }
    }

    private byte[] Defined(Value value, int offset, int size, SourceSpan span) => Part(value, offset, size, span).Bytes;

    private static Value Part(Value value, int offset, int size, SourceSpan span)
    {
        Value part = value.Part(offset, size);
        if (!part.IsFullyDefined())
        {
            throw new ComptimeError(DiagnosticCode.CD4007, UndefinedResult, span);
        }

        return part;
    }

    private BigInteger IntegerOf(Value value, TypeId type, SourceSpan span)
    {
        TypeKind kind = IrTypes.ScalarKind(module, type);
        bool signed = IrTypes.IsInteger(kind) && IrTypes.IsSigned(kind, target);
        Value part = Part(value, 0, value.Size, span);
        return Scalars.Decode(part, 0, part.Size, signed);
    }

    private ConstId ErrorOf(Value value, TypeId type, SourceSpan span)
    {
        Value part = Part(value, 0, value.Size, span);
        int code = (int)Scalars.Decode(part, 0, part.Size, false);
        return code == 0
            ? _builder.IntConstant(type, 0)
            : _builder.ErrorConstant(type, interpreter.ErrorName(code));
    }

    private ConstId FunctionOf(Value value, TypeId type, SourceSpan span)
    {
        Value handle = Part(value, 0, target.PointerSize, span);
        int function = (int)Scalars.Decode(handle, 0, handle.Size, false) - 1;
        return function < 0 ? _builder.NullConstant(type) : _builder.FunctionConstant(type, new FunctionId(function));
    }

    private ConstId DynOf(Value value, TypeId type, SourceSpan span)
    {
        Value whole = Part(value, 0, value.Size, span);
        if (whole.Bytes.All(item => item == 0))
        {
            return _builder.NullConstant(type);
        }

        return isResult && interpreter.IsStaticOrComptimeAllocator(whole)
            ? new StaticAllocator(module, target).Constant(type)
            : throw new ComptimeError(DiagnosticCode.CD4006, DynResult, span);
    }

    private ConstId PointerOf(Value value, TypeId type, SourceSpan span)
    {
        Value handle = Part(value, 0, target.PointerSize, span);
        return interpreter.Memory.Resolve(handle, 0, span) is { } pointer ? Address(pointer, type, span) : _builder.NullConstant(type);
    }

    private ConstId Address(Pointer pointer, TypeId type, SourceSpan span)
    {
        Allocation allocation = interpreter.Memory.Get(pointer.Allocation);
        if (!allocation.Global.IsNone)
        {
            return _builder.AddressConstant(type, allocation.Global, pointer.Offset);
        }

        if (allocation is { Kind: AllocationKind.Heap, Live: true })
        {
            return _builder.AddressConstant(type, Promote(allocation, type, span), pointer.Offset);
        }

        throw new ComptimeError(allocation.Kind == AllocationKind.Frame ? DiagnosticCode.CD4009 : DiagnosticCode.CD4006, PointerResult, span);
    }

    private GlobalId Promote(Allocation allocation, TypeId pointer, SourceSpan span)
    {
        TypeId element = new(module.Types[pointer.Index].A);
        TypeId bytes = _builder.Primitive(TypeKind.U8);
        if (module.Types[element.Index].Kind == TypeKind.Void)
        {
            element = bytes;
        }

        int size = layouts.Of(element).Size;
        if (size == 0 || allocation.Data.Length % size != 0)
        {
            element = bytes;
            size = 1;
        }

        TypeId type = _builder.ArrayOf(element, allocation.Data.Length / size);
        string key = HeapKeyPrefix + module.Globals.Count;
        GlobalId global = _builder.DeclareGlobal(key, key, SourceSpan.None, Origin.Synthetic, type, true, false, _builder.UndefConstant(type), LinkageKind.Internal, null);
        if (allocation.Alignment > layouts.Of(element).Alignment)
        {
            module.Globals[global.Index] = module.Globals[global.Index] with { Alignment = allocation.Alignment };
        }

        allocation.Global = global;
        var items = new List<ConstId>();
        for (int i = 0; i < allocation.Data.Length / size; i++)
        {
            Value item = interpreter.Memory.Read(new Pointer(allocation.Id, i * size), size, span);
            items.Add(item.Defined.Any(defined => defined) ? Materialize(item, element, span) : Zero(element));
        }

        module.Globals[global.Index] = module.Globals[global.Index] with { Initializer = _builder.AggregateConstant(type, items) };
        return global;
    }

    private ConstId SliceOf(Value value, TypeId type, SourceSpan span)
    {
        Value handle = Part(value, 0, target.PointerSize, span);
        if (interpreter.Memory.Resolve(handle, 0, span) is not { } pointer)
        {
            return _builder.NullConstant(type);
        }

        TypeNode node = module.Types[type.Index];
        TypeId element = new(node.A);
        int length = (int)Scalars.Decode(Part(value, target.PointerSize, LengthSize, span), 0, LengthSize, true);
        if (module.Types[element.Index].Kind == TypeKind.U8 && interpreter.Memory.ConstantAt(pointer) is { } data)
        {
            return _builder.BytesConstant(type, data.Data.AsSpan(pointer.Offset, length).ToArray());
        }

        TypeFlags flags = TypeFlags.Nullable | TypeFlags.Many | (node.Flags & TypeFlags.Const);
        ConstId start = Address(pointer, _builder.Pointer(element, flags), span);
        ConstId count = _builder.IntConstant(_builder.Primitive(TypeKind.I32), length);
        return _builder.AggregateConstant(type, [start, count]);
    }

    private ConstId ArrayOf(Value value, TypeId type, TypeNode node, SourceSpan span)
    {
        TypeId element = new(node.A);
        int size = layouts.Of(element).Size;
        var items = new List<ConstId>();
        for (int i = 0; i < node.B; i++)
        {
            items.Add(Materialize(value.Part(i * size, size), element, span));
        }

        return _builder.AggregateConstant(type, items);
    }

    private ConstId StructOf(Value value, TypeId type, TypeNode node, SourceSpan span)
    {
        layouts.OfStruct(new StructId(node.A));
        StructDecl declaration = module.Structs[node.A];
        var items = new List<ConstId>();
        for (int i = 0; i < declaration.Fields.Count; i++)
        {
            FieldDecl field = module.Fields[declaration.Fields.Start + i];
            if (field.BitWidth != FieldDecl.NoBits)
            {
                throw new ComptimeError(DiagnosticCode.CD4010, "bit-fields are not available at comptime", span);
            }

            items.Add(Materialize(value.Part(field.Offset, layouts.Of(field.Type).Size), IrSubstitution.FieldType(module, node, i), span));
        }

        return _builder.AggregateConstant(type, items);
    }

    private ConstId OptionalOf(Value value, TypeId type, TypeNode node, SourceSpan span)
    {
        TypeId payload = new(node.A);
        int size = layouts.Of(payload).Size;
        bool has = Defined(value, size, 1, span)[0] != 0;
        ConstId inner = has ? Materialize(value.Part(0, size), payload, span) : Zero(payload);
        TypeId flag = _builder.Primitive(TypeKind.Bool);
        return _builder.AggregateConstant(type, [inner, _builder.BoolConstant(flag, has)]);
    }

    private ConstId ResultOf(Value value, TypeId type, TypeNode node, SourceSpan span)
    {
        TypeId payload = new(node.A);
        TypeId errors = new(node.B);
        int size = layouts.Of(payload).Size;
        int errorOffset = Scalars.AlignUp(size, 2);
        Value codeValue = Part(value, errorOffset, 2, span);
        int code = (int)Scalars.Decode(codeValue, 0, 2, false);
        ConstId error = ErrorOf(codeValue, errors, span);
        bool voidPayload = module.Types[payload.Index].Kind == TypeKind.Void;
        if (voidPayload)
        {
            return _builder.AggregateConstant(type, [error]);
        }

        ConstId inner = code == 0 ? Materialize(value.Part(0, size), payload, span) : Zero(payload);
        return _builder.AggregateConstant(type, [inner, error]);
    }

    private ConstId Zero(TypeId type)
    {
        TypeNode node = module.Types[type.Index];
        switch (node.Kind)
        {
            case TypeKind.Bool:
                return _builder.BoolConstant(type, false);
            case TypeKind.F16 or TypeKind.F32 or TypeKind.F64:
                return _builder.FloatConstant(type, 0);
            case TypeKind.Ptr or TypeKind.Slice:
                return _builder.NullConstant(type);
            case TypeKind.Array:
                var elements = new List<ConstId>();
                for (int i = 0; i < node.B; i++)
                {
                    elements.Add(Zero(new TypeId(node.A)));
                }

                return _builder.AggregateConstant(type, elements);
            case TypeKind.Struct:
                StructDecl declaration = module.Structs[node.A];
                var fields = new List<ConstId>();
                for (int i = 0; i < declaration.Fields.Count; i++)
                {
                    fields.Add(Zero(IrSubstitution.FieldType(module, node, i)));
                }

                return _builder.AggregateConstant(type, fields);
            case TypeKind.Optional:
                return _builder.AggregateConstant(type, [Zero(new TypeId(node.A)), _builder.BoolConstant(_builder.Primitive(TypeKind.Bool), false)]);
            case TypeKind.Result:
                return module.Types[node.A].Kind == TypeKind.Void
                    ? _builder.AggregateConstant(type, [_builder.IntConstant(new TypeId(node.B), 0)])
                    : _builder.AggregateConstant(type, [Zero(new TypeId(node.A)), _builder.IntConstant(new TypeId(node.B), 0)]);
            case TypeKind.Void or TypeKind.NoReturn:
                return _builder.UndefConstant(type);
            default:
                return _builder.IntConstant(type, 0);
        }
    }
}
