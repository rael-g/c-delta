using System.Numerics;
using CDelta.Diagnostics;
using CDelta.Ir;

namespace CDelta.Core.Comptime;

internal sealed partial class Interpreter
{
    private const int ComptimeAllocatorImpl = int.MaxValue;
    private const int AllocationLimit = 1 << 30;
    private const string TooLarge = "the allocation does not fit in comptime memory";
    private const string NotAllocated = "the memory was not returned by this allocator";

    private enum AllocatorMethod
    {
        Alloc,
        Resize,
        Free,
    }

    private Value ComptimeAllocator() =>
        MakePair(Value.Zero(_target.PointerSize), Scalars.Encode(ComptimeAllocatorImpl, _target.PointerSize));

    private bool IsComptimeAllocator(Value dyn)
    {
        Value impl = dyn.Part(_target.PointerSize, _target.PointerSize);
        return impl.IsFullyDefined() && Scalars.Decode(impl, 0, impl.Size, false) == ComptimeAllocatorImpl;
    }

    public bool IsStaticOrComptimeAllocator(Value dyn)
    {
        if (IsComptimeAllocator(dyn))
        {
            return true;
        }

        Value impl = dyn.Part(_target.PointerSize, _target.PointerSize);
        int index = (int)Scalars.Decode(impl, 0, impl.Size, false) - 1;
        return index < _module.Impls.Count && _module.Text(_module.Impls[index].Key) == StaticAllocator.Key;
    }

    private Value Allocator(AllocatorMethod method, IReadOnlyList<Value> arguments, TypeId result, SourceSpan span)
    {
        switch (method)
        {
            case AllocatorMethod.Alloc:
                return Allocated(result, Fresh(arguments[0], arguments[1], span));
            case AllocatorMethod.Resize:
                Allocation? old = Released(arguments[0], span);
                Allocation resized = Fresh(arguments[1], arguments[2], span);
                if (old is not null)
                {
                    int kept = Math.Min(old.Data.Length, resized.Data.Length);
                    Array.Copy(old.Data, resized.Data, kept);
                    Array.Copy(old.Defined, resized.Defined, kept);
                    old.Live = false;
                }

                return Allocated(result, resized);
            default:
                if (Released(arguments[0], span) is { } freed)
                {
                    freed.Live = false;
                }

                return Value.Zero(0);
        }
    }

    private Allocation Fresh(Value size, Value alignment, SourceSpan span)
    {
        RequireDefined(size, span);
        RequireDefined(alignment, span);
        BigInteger bytes = Scalars.Decode(size, 0, size.Size, false);
        return bytes <= AllocationLimit
            ? _memory.AllocateHeap((int)bytes, (int)Scalars.Decode(alignment, 0, alignment.Size, false))
            : throw new ComptimeError(DiagnosticCode.CD4007, TooLarge, span);
    }

    private Allocation? Released(Value slice, SourceSpan span)
    {
        if (_memory.Resolve(slice.Part(0, _target.PointerSize), 0, span) is not { } pointer)
        {
            return null;
        }

        Allocation allocation = _memory.Get(pointer.Allocation);
        return allocation is { Kind: AllocationKind.Heap, Live: true } && pointer.Offset == 0 && allocation.Global.IsNone
            ? allocation
            : throw new ComptimeError(DiagnosticCode.CD4007, NotAllocated, span);
    }

    private Value Allocated(TypeId result, Allocation allocation)
    {
        var value = Value.Zero(SizeOf(result));
        value.Put(0, _memory.Handle(new Pointer(allocation.Id, 0)));
        value.Put(_target.PointerSize, Scalars.Encode(allocation.Data.Length, SliceLengthSize));
        return value;
    }
}
