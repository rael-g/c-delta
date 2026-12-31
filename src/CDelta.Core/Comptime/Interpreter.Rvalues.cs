using System.Numerics;
using CDelta.Diagnostics;
using CDelta.Ir;

namespace CDelta.Core.Comptime;

internal sealed partial class Interpreter
{
    private const string IntegerOverflow = "integer overflow";
    private const string PointerToInteger = "a pointer is not an address at comptime";
    private const string NotAtComptime = "this operation is not available at comptime";
    private const int OptionalNone = 0;
    private const int OptionalSome = 1;

    private Value Rvalue(Body body, Allocation[] frame, RvalueId id, SourceSpan span)
    {
        Rvalue rvalue = body.Rvalues[id.Index];
        switch (rvalue.Kind)
        {
            case RvalueKind.Use:
                return Operand(body, frame, rvalue.A, span);
            case RvalueKind.Binop:
                return Binop(rvalue, Operand(body, frame, rvalue.A, span), Operand(body, frame, rvalue.B, span), IrTyper.OfOperand(_module, body, rvalue.A), IrTyper.OfOperand(_module, body, rvalue.B), span);
            case RvalueKind.Unop:
                return Unop(rvalue, Operand(body, frame, rvalue.A, span), IrTyper.OfOperand(_module, body, rvalue.A), span);
            case RvalueKind.Cast:
                return Cast(rvalue, Operand(body, frame, rvalue.A, span), IrTyper.OfOperand(_module, body, rvalue.A), span);
            case RvalueKind.Call:
                return CallRvalue(body, frame, rvalue, span);
            case RvalueKind.Addr:
                (Pointer address, _) = Place(body, frame, rvalue.Place, span);
                return _memory.Handle(address);
            case RvalueKind.Aggregate:
                return Aggregate(body, frame, rvalue, span);
            case RvalueKind.Len:
                return Length(body, frame, rvalue, span);
            case RvalueKind.SizeOf:
                return Scalars.Encode(SizeOf(rvalue.Type), SliceLengthSize);
            case RvalueKind.AlignOf:
                return Scalars.Encode(AlignOf(rvalue.Type), SliceLengthSize);
            case RvalueKind.OffsetOf:
                _layouts.OfStruct(new StructId(_module.Types[rvalue.Type.Index].A));
                return Scalars.Encode(_module.Fields[_module.Structs[_module.Types[rvalue.Type.Index].A].Fields.Start + rvalue.Aux].Offset, SliceLengthSize);
            case RvalueKind.Slice:
                return SliceOf(body, frame, id, rvalue, span);
            case RvalueKind.Alloca:
                return Alloca(body, frame, rvalue, span);
            case RvalueKind.HasPayload:
                return HasPayload(body, frame, rvalue, span);
            case RvalueKind.OptionalSome:
            case RvalueKind.OptionalNone:
                return MakeOptional(body, frame, id, rvalue, span);
            case RvalueKind.ResultOk:
            case RvalueKind.ResultErr:
                return MakeResult(body, frame, rvalue, span);
            case RvalueKind.Err:
                (Pointer failed, TypeId resultType) = Place(body, frame, rvalue.Place, span);
                return _memory.Read(failed with { Offset = failed.Offset + ResultErrorOffset(resultType) }, ErrorCodeSize, span);
            case RvalueKind.Errcode:
                return Operand(body, frame, rvalue.A, span);
            case RvalueKind.UnionMake:
                return MakeUnion(body, frame, rvalue, span);
            case RvalueKind.Tag:
                return TagOf(body, frame, rvalue, span);
            case RvalueKind.ClosureMake:
                return MakeClosure(body, frame, rvalue, span);
            case RvalueKind.DynMake:
                return MakePair(Operand(body, frame, rvalue.A, span), Scalars.Encode(rvalue.Aux + 1, _target.PointerSize));
            case RvalueKind.Intrinsic:
                return IntrinsicCall(body, frame, id, rvalue, span);
            default:
                throw new ComptimeError(DiagnosticCode.CD4010, NotAtComptime, span);
        }
    }

    private Value CallRvalue(Body body, Allocation[] frame, Rvalue rvalue, SourceSpan span)
    {
        var arguments = new List<Value>();
        for (int i = 0; i < rvalue.Args.Count; i++)
        {
            arguments.Add(Operand(body, frame, body.Args[rvalue.Args.Start + i], span));
        }

        switch (rvalue.Callee)
        {
            case CalleeKind.Direct:
                return Call(new FunctionId(rvalue.CalleeId), arguments, span);
            case CalleeKind.Indirect:
                return Call(Callable(Operand(body, frame, new OperandId(rvalue.CalleeId), span), 0, span), arguments, span);
            case CalleeKind.Closure:
                Value closure = Operand(body, frame, new OperandId(rvalue.CalleeId), span);
                arguments.Insert(0, closure.Part(_target.PointerSize, _target.PointerSize));
                arguments.Insert(1, closure.Part(TypeLayouts.ContextWordOffset(_target), sizeof(ulong)));
                return Call(Callable(closure, 0, span), arguments, span);
            case CalleeKind.Dyn:
                Value held = Operand(body, frame, new OperandId(rvalue.CalleeId), span);
                if (IsComptimeAllocator(held))
                {
                    var contract = new TypeId(_module.Types[IrTyper.OfOperand(_module, body, new OperandId(rvalue.CalleeId)).Index].A);
                    TypeId returned = _module.Sigs[IrTypes.FlatMethods(_module, contract)[rvalue.Aux].Method.Sig.Index].Return;
                    return Allocator((AllocatorMethod)rvalue.Aux, arguments, returned, span);
                }

                arguments.Insert(0, held.Part(0, _target.PointerSize));
                return Call(Dispatched(held, rvalue.Aux, span), arguments, span);
            default:
                throw new ComptimeError(DiagnosticCode.CD4010, NotAtComptime, span);
        }
    }

    private Value MakeClosure(Body body, Allocation[] frame, Rvalue rvalue, SourceSpan span)
    {
        TypeId type = IrTyper.OfOperand(_module, body, rvalue.A);
        Value context = Operand(body, frame, rvalue.A, span);
        var closure = Value.Zero(TypeLayouts.ContextWordOffset(_target) + sizeof(ulong));
        closure.Put(0, Scalars.Encode(rvalue.CalleeId + 1, _target.PointerSize));
        TypeNode node = _module.Types[type.Index];
        if (node.Kind == TypeKind.Struct)
        {
            closure.Put(_target.PointerSize, context.Part(0, _target.PointerSize));
            closure.Put(TypeLayouts.ContextWordOffset(_target), context.Part(TypeLayouts.ContextWordOffset(_target) - _target.PointerSize, sizeof(ulong)));
        }
        else
        {
            closure.Put(_target.PointerSize, context);
        }

        return closure;
    }

    private Value MakePair(Value first, Value second)
    {
        var pair = Value.Zero(2 * _target.PointerSize);
        pair.Put(0, first);
        pair.Put(_target.PointerSize, second);
        return pair;
    }

    private int HandleAt(Value value, int offset, SourceSpan span)
    {
        Value part = value.Part(offset, _target.PointerSize);
        RequireDefined(part, span);
        int handle = (int)Scalars.Decode(part, 0, part.Size, false) - 1;
        return handle >= 0 ? handle : throw new ComptimeError(DiagnosticCode.CD4007, NullDereference, span);
    }

    private FunctionId Callable(Value value, int offset, SourceSpan span) => new(HandleAt(value, offset, span));

    private FunctionId Dispatched(Value dyn, int method, SourceSpan span)
    {
        ImplDecl impl = _module.Impls[HandleAt(dyn, _target.PointerSize, span)];
        StringId name = IrTypes.FlatMethods(_module, impl.Interface)[method].Method.Name;
        return Enumerable.Range(impl.Methods.Start, impl.Methods.Count)
            .Select(index => _module.ImplMethods[index])
            .First(item => item.Name == name)
            .Function;
    }

    private Value Aggregate(Body body, Allocation[] frame, Rvalue rvalue, SourceSpan span)
    {
        TypeNode type = _module.Types[rvalue.Type.Index];
        var result = Value.Zero(SizeOf(rvalue.Type));
        var items = new List<Value>();
        for (int i = 0; i < rvalue.Args.Count; i++)
        {
            items.Add(Operand(body, frame, body.Args[rvalue.Args.Start + i], span));
        }

        switch (type.Kind)
        {
            case TypeKind.Array:
                int elementSize = SizeOf(new TypeId(type.A));
                for (int i = 0; i < items.Count; i++)
                {
                    result.Put(i * elementSize, items[i]);
                }

                break;
            case TypeKind.Struct:
                _layouts.OfStruct(new StructId(type.A));
                StructDecl declaration = _module.Structs[type.A];
                for (int i = 0; i < items.Count; i++)
                {
                    FieldDecl field = _module.Fields[declaration.Fields.Start + i];
                    if (field.BitWidth != FieldDecl.NoBits)
                    {
                        throw new ComptimeError(DiagnosticCode.CD4010, BitFieldAtComptime, span);
                    }

                    result.Put(field.Offset, items[i]);
                }

                break;
            case TypeKind.Slice:
                result.Put(0, items[0]);
                result.Put(_target.PointerSize, items[1]);
                break;
            default:
                throw new ComptimeError(DiagnosticCode.CD4010, NotAtComptime, span);
        }

        return result;
    }

    private Value Length(Body body, Allocation[] frame, Rvalue rvalue, SourceSpan span)
    {
        (Pointer address, TypeId type) = Place(body, frame, rvalue.Place, span);
        TypeNode node = _module.Types[type.Index];
        if (node.Kind == TypeKind.Array)
        {
            return Scalars.Truncate(node.B, SliceLengthSize);
        }

        return _memory.Read(address with { Offset = address.Offset + _target.PointerSize }, SliceLengthSize, span);
    }

    private Value SliceOf(Body body, Allocation[] frame, RvalueId id, Rvalue rvalue, SourceSpan span)
    {
        (Pointer address, TypeId type) = Place(body, frame, rvalue.Place, span);
        TypeNode node = _module.Types[type.Index];
        TypeId elementType = new(node.A);
        Pointer? start;
        if (node.Kind == TypeKind.Array)
        {
            start = address;
        }
        else
        {
            start = _memory.Resolve(_memory.Read(address, SizeOf(type), span), 0, span);
        }

        BigInteger from = ReadInteger(Operand(body, frame, rvalue.A, span), IrTyper.OfOperand(_module, body, rvalue.A), span);
        BigInteger to = ReadInteger(Operand(body, frame, rvalue.B, span), IrTyper.OfOperand(_module, body, rvalue.B), span);
        var result = Value.Zero(SizeOf(IrTyper.OfRvalue(_module, body, id)));
        Pointer? begin = start is { } origin ? origin with { Offset = origin.Offset + (int)from * SizeOf(elementType) } : null;
        result.Put(0, _memory.Handle(begin));
        result.Put(_target.PointerSize, Scalars.Encode(to - from, SliceLengthSize));
        return result;
    }

    private Value Alloca(Body body, Allocation[] frame, Rvalue rvalue, SourceSpan span)
    {
        BigInteger count = ReadInteger(Operand(body, frame, rvalue.A, span), IrTyper.OfOperand(_module, body, rvalue.A), span);
        Allocation block = _memory.Allocate(SizeOf(rvalue.Type) * (int)count, AllocationKind.Frame);
        if ((AllocaInit)rvalue.Aux == AllocaInit.Zero)
        {
            Array.Fill(block.Defined, true);
        }

        return _memory.Handle(new Pointer(block.Id, 0));
    }

    private Value HasPayload(Body body, Allocation[] frame, Rvalue rvalue, SourceSpan span)
    {
        (Pointer address, TypeId type) = Place(body, frame, rvalue.Place, span);
        TypeNode node = _module.Types[type.Index];
        if (node.Kind == TypeKind.Result)
        {
            Value error = _memory.Read(address with { Offset = address.Offset + ResultErrorOffset(type) }, ErrorCodeSize, span);
            RequireDefined(error, span);
            return Scalars.Encode(Scalars.Decode(error, 0, ErrorCodeSize, false) == 0 ? 1 : 0, 1);
        }

        Value has = _memory.Read(address with { Offset = address.Offset + SizeOf(new TypeId(node.A)) }, OptionalHasSize, span);
        RequireDefined(has, span);
        return has;
    }

    private Value MakeOptional(Body body, Allocation[] frame, RvalueId id, Rvalue rvalue, SourceSpan span)
    {
        TypeId optional = IrTyper.OfRvalue(_module, body, id);
        TypeId payload = new(_module.Types[optional.Index].A);
        var result = Value.Undefined(SizeOf(optional));
        bool some = rvalue.Kind == RvalueKind.OptionalSome;
        if (some)
        {
            result.Put(0, Operand(body, frame, rvalue.A, span));
        }

        result.Put(SizeOf(payload), Scalars.Encode(some ? OptionalSome : OptionalNone, OptionalHasSize));
        return result;
    }

    private Value MakeResult(Body body, Allocation[] frame, Rvalue rvalue, SourceSpan span)
    {
        var result = Value.Undefined(SizeOf(rvalue.Type));
        int errorOffset = ResultErrorOffset(rvalue.Type);
        if (rvalue.Kind == RvalueKind.ResultOk)
        {
            if (!rvalue.A.IsNone)
            {
                result.Put(0, Operand(body, frame, rvalue.A, span));
            }

            result.Put(errorOffset, Scalars.Encode(0, ErrorCodeSize));
        }
        else
        {
            result.Put(errorOffset, Operand(body, frame, rvalue.A, span));
        }

        return result;
    }

    private Value MakeUnion(Body body, Allocation[] frame, Rvalue rvalue, SourceSpan span)
    {
        _layouts.OfUnion(new UnionId(_module.Types[rvalue.Type.Index].A));
        UnionDecl union = _module.Unions[_module.Types[rvalue.Type.Index].A];
        var result = Value.Zero(SizeOf(rvalue.Type));
        result.Put(0, Scalars.Encode(UnionDecl.TagOf(rvalue.Aux), SizeOf(union.Tag)));
        result.Put(PayloadOffset(rvalue.Type, span), Operand(body, frame, rvalue.A, span));
        return result;
    }

    private Value TagOf(Body body, Allocation[] frame, Rvalue rvalue, SourceSpan span)
    {
        (Pointer address, TypeId type) = Place(body, frame, rvalue.Place, span);
        _layouts.OfUnion(new UnionId(_module.Types[type.Index].A));
        UnionDecl union = _module.Unions[_module.Types[type.Index].A];
        Value tag = _memory.Read(address, SizeOf(union.Tag), span);
        RequireDefined(tag, span);
        return Scalars.Encode(Scalars.Decode(tag, 0, tag.Size, false), SliceLengthSize);
    }

    private Value IntrinsicCall(Body body, Allocation[] frame, RvalueId id, Rvalue rvalue, SourceSpan span)
    {
        string name = _module.Strings[rvalue.Aux];
        switch (name)
        {
            case IrTyper.TracePrintIntrinsic:
            case IrTyper.ErrorReportIntrinsic:
                return Value.Zero(0);
            case var builtin when builtin.StartsWith(IrTyper.BuiltinPrefix, StringComparison.Ordinal):
                return Builtin(body, frame, id, rvalue, builtin, span);
            case IrTyper.EmbedIntrinsic:
                string path = System.Text.Encoding.UTF8.GetString(SliceBytes(Operand(body, frame, body.Args[rvalue.Args.Start], span), span));
                return Embedded(_host.EmbeddedFile(path, span), SizeOf(IrTyper.OfRvalue(_module, body, id)), span);
            case IrTyper.CompileErrorIntrinsic:
                byte[] message = SliceBytes(Operand(body, frame, body.Args[rvalue.Args.Start], span), span);
                Location? target = rvalue.Args.Count > 1 ? ErrorTarget(body, frame, body.Args[rvalue.Args.Start + 1], span) : null;
                throw new ComptimeError(DiagnosticCode.CD4004, System.Text.Encoding.UTF8.GetString(message), span) { Target = target };
            case IrTyper.ErrorNameIntrinsic:
                Value error = Operand(body, frame, body.Args[rvalue.Args.Start], span);
                RequireDefined(error, span);
                return ByteSlice(System.Text.Encoding.UTF8.GetBytes(ErrorName((int)Scalars.Decode(error, 0, ErrorCodeSize, false))));
            case IrTyper.SpansOverlapIntrinsic:
                return Scalars.Encode(0, 1);
            case IrTyper.PtrAlignedIntrinsic:
                return Scalars.Encode(1, 1);
            case IrTyper.DynIsNullIntrinsic:
                Value dyn = Operand(body, frame, body.Args[rvalue.Args.Start], span);
                RequireDefined(dyn, span);
                int word = _module.Types[IrTyper.OfOperand(_module, body, body.Args[rvalue.Args.Start]).Index].Kind == TypeKind.Dyn ? _target.PointerSize : 0;
                Value impl = dyn.Part(word, Math.Min(_target.PointerSize, dyn.Size - word));
                return Scalars.Encode(Scalars.Decode(impl, 0, impl.Size, false) == 0 ? 1 : 0, 1);
            case IrTyper.TextEqlIntrinsic:
                Value left = Operand(body, frame, body.Args[rvalue.Args.Start], span);
                Value right = Operand(body, frame, body.Args[rvalue.Args.Start + 1], span);
                return Scalars.Encode(SliceBytes(left, span).AsSpan().SequenceEqual(SliceBytes(right, span)) ? 1 : 0, 1);
            case IrTyper.TypeInfoKindIntrinsic or IrTyper.TypeInfoNameIntrinsic or IrTyper.TypeInfoSizeIntrinsic
                or IrTyper.TypeInfoAlignmentIntrinsic or IrTyper.TypeInfoSignedIntrinsic or IrTyper.TypeInfoElementIntrinsic
                or IrTyper.TypeInfoFieldsIntrinsic or IrTyper.TypeInfoMembersIntrinsic or IrTyper.TypeInfoTypeArgumentsIntrinsic or IrTyper.TypeInfoAttributesIntrinsic
                or IrTyper.TypeInfoMethodsIntrinsic or IrTyper.TypeInfoInvokeIntrinsic or IrTyper.TypeInfoInterfacesIntrinsic or IrTyper.TypeInfoGenericMethodsIntrinsic or IrTyper.TypeInfoConstructorsIntrinsic or IrTyper.TypeInfoFlagsIntrinsic or IrTyper.TypeInfoPropertiesIntrinsic or IrTyper.TypeInfoLengthIntrinsic
                or IrTyper.TypeInfoNamespaceIntrinsic or IrTyper.TypeInfoPartialIntrinsic or IrTyper.TypeInfoLocationIntrinsic or IrTyper.TypeInfoDeclaringIntrinsic:
                var described = new TypeId(_memory.ResolveType(Operand(body, frame, body.Args[rvalue.Args.Start], span), span));
                return TypeInfoMember(name, described, IrTyper.OfRvalue(_module, body, id), span);
            case IrTyper.TypeInfoImplementsIntrinsic or IrTyper.TypeInfoImplementationIntrinsic:
                var subject = new TypeId(_memory.ResolveType(Operand(body, frame, body.Args[rvalue.Args.Start], span), span));
                var contract = new TypeId(_memory.ResolveType(Operand(body, frame, body.Args[rvalue.Args.Start + 1], span), span));
                return name == IrTyper.TypeInfoImplementsIntrinsic
                    ? Scalars.Encode(_host.Implementation(subject, contract) is null ? 0 : 1, 1)
                    : ImplementationMember(subject, contract, IrTyper.OfRvalue(_module, body, id), span);
            case IrTyper.AttributeIsIntrinsic:
                return Scalars.Encode(AttributeIs(body, frame, rvalue, span) ? 1 : 0, 1);
            case IrTyper.CompilationReferencesIntrinsic:
                return References(body, frame, rvalue, IrTyper.OfRvalue(_module, body, id), span);
            case IrTyper.InputAtIntrinsic:
                return InputAt(body, frame, rvalue, IrTyper.OfRvalue(_module, body, id), span);
            case IrTyper.HookAddIntrinsic:
                return Add(body, frame, rvalue, span);
            case IrTyper.HookReportIntrinsic:
                return Report(body, frame, rvalue, span);
            case IrTyper.MethodInfoAsIntrinsic:
                Value method = Operand(body, frame, body.Args[rvalue.Args.Start], span);
                return BoundDelegate(method, IrTyper.OfOperand(_module, body, body.Args[rvalue.Args.Start]), IrTyper.OfRvalue(_module, body, id), span);
            default:
                throw new ComptimeError(DiagnosticCode.CD4010, NotAtComptime, span);
        }
    }

    private Value Embedded(GlobalId file, int size, SourceSpan span)
    {
        var result = Value.Zero(size);
        if (file.IsNone)
        {
            return result;
        }

        Allocation data = GlobalAllocation(file, span);
        result.Put(0, _memory.Handle(new Pointer(data.Id, 0)));
        result.Put(_target.PointerSize, Scalars.Encode(data.Data.Length, SliceLengthSize));
        return result;
    }

    private byte[] SliceBytes(Value slice, SourceSpan span)
    {
        RequireDefined(slice, span);
        int length = (int)Scalars.Decode(slice, _target.PointerSize, SliceLengthSize, true);
        Pointer? start = _memory.Resolve(slice, 0, span);
        return start is { } pointer ? _memory.Read(pointer, length, span).Bytes : [];
    }

    private Value ByteSlice(byte[] data)
    {
        Allocation allocation = _memory.Allocate(data.Length + 1, AllocationKind.Constant);
        Array.Copy(data, allocation.Data, data.Length);
        Array.Fill(allocation.Defined, true);
        var result = Value.Zero(Scalars.AlignUp(_target.PointerSize + SliceLengthSize, _target.PointerSize));
        result.Put(0, _memory.Handle(new Pointer(allocation.Id, 0)));
        result.Put(_target.PointerSize, Scalars.Encode(data.Length, SliceLengthSize));
        return result;
    }
}
