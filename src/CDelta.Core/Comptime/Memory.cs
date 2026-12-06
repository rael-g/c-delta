using CDelta.Diagnostics;
using CDelta.Ir;

namespace CDelta.Core.Comptime;

internal readonly record struct Pointer(int Allocation, int Offset);

internal enum AllocationKind
{
    Frame,
    Global,
    Heap,
    Constant,
}

internal sealed class Allocation(int id, int size, AllocationKind kind, byte[]? shared = null)
{
    public int Id { get; } = id;

    public byte[] Data { get; private set; } = shared ?? new byte[size];

    public bool[] Defined { get; private set; } = new bool[size];

    public AllocationKind Kind { get; } = kind;

    public bool IsWritable => Kind is AllocationKind.Frame or AllocationKind.Heap;

    public bool Live { get; set; } = true;

    public int Alignment { get; init; }

    public GlobalId Global { get; set; } = GlobalId.None;

    public void Release()
    {
        Live = false;
        Data = [];
        Defined = [];
    }
}

internal sealed class Memory(int pointerSize)
{
    private const string OutOfBounds = "access outside the memory of an allocation";
    private const string DeadAllocation = "access to memory that was released";
    private const string BadPointer = "use of a pointer that points to nothing";

    private static readonly Allocation _released = new(-1, 0, AllocationKind.Frame) { Live = false };

    private readonly List<Allocation> _allocations = [];
    private readonly List<Pointer> _pointers = [];
    private readonly Dictionary<Pointer, int> _handles = [];
    private readonly List<int> _types = [];
    private readonly Dictionary<int, int> _typeHandles = [];

    public int PointerSize { get; } = pointerSize;

    public Allocation Allocate(int size, AllocationKind kind)
    {
        var allocation = new Allocation(_allocations.Count, size, kind);
        _allocations.Add(allocation);
        return allocation;
    }

    /// <summary>An allocation over bytes that are never written, all of them defined.</summary>
    public Allocation AllocateOver(byte[] data, AllocationKind kind)
    {
        var allocation = new Allocation(_allocations.Count, data.Length, kind, data);
        Array.Fill(allocation.Defined, true);
        _allocations.Add(allocation);
        return allocation;
    }

    public Allocation AllocateHeap(int size, int alignment)
    {
        var allocation = new Allocation(_allocations.Count, size, AllocationKind.Heap) { Alignment = alignment };
        _allocations.Add(allocation);
        return allocation;
    }

    public void Release(Allocation local)
    {
        local.Release();
        _allocations[local.Id] = _released;
    }

    public Allocation Get(int id) => _allocations[id];

    public Value Handle(Pointer? pointer)
    {
        if (pointer is not { } value)
        {
            return Value.Zero(PointerSize);
        }

        if (!_handles.TryGetValue(value, out int handle))
        {
            _pointers.Add(value);
            handle = _pointers.Count;
            _handles.Add(value, handle);
        }

        return Scalars.Encode(handle, PointerSize);
    }

    public Pointer? Resolve(Value handle, int offset, SourceSpan span)
    {
        if (!handle.IsFullyDefined())
        {
            throw new ComptimeError(DiagnosticCode.CD4007, "use of an undefined pointer", span);
        }

        int index = (int)Scalars.Decode(handle, offset, PointerSize, false);
        if (index == 0)
        {
            return null;
        }

        if (index > _pointers.Count)
        {
            throw new ComptimeError(DiagnosticCode.CD4007, BadPointer, span);
        }

        return _pointers[index - 1];
    }

    public Value TypeHandle(int type)
    {
        if (!_typeHandles.TryGetValue(type, out int handle))
        {
            _types.Add(type);
            handle = _types.Count;
            _typeHandles.Add(type, handle);
        }

        return Scalars.Encode(handle, PointerSize);
    }

    public int ResolveType(Value handle, SourceSpan span)
    {
        int index = handle.IsFullyDefined() ? (int)Scalars.Decode(handle, 0, PointerSize, false) : 0;
        return index > 0 && index <= _types.Count
            ? _types[index - 1]
            : throw new ComptimeError(DiagnosticCode.CD4007, "use of a value that is not a type", span);
    }

    public Allocation? ConstantAt(Pointer pointer) =>
        _allocations[pointer.Allocation] is { Kind: AllocationKind.Constant } found ? found : null;

    public bool IsConstantPointer(Value handle)
    {
        if (handle.Bytes.Length != PointerSize || !handle.IsFullyDefined())
        {
            return false;
        }

        int index = (int)Scalars.Decode(handle, 0, PointerSize, false);
        return index > 0 && index <= _pointers.Count && ConstantAt(_pointers[index - 1]) is not null;
    }

    /// <summary>The target of a pointer held in an allocation, <c>false</c> unless it is written and points into live memory.</summary>
    public bool TryFollow(Allocation holder, int at, out Allocation allocation, out int offset)
    {
        allocation = holder;
        offset = 0;
        if (!holder.Live || at < 0 || at > holder.Data.Length - PointerSize || holder.Defined.AsSpan(at, PointerSize).Contains(false))
        {
            return false;
        }

        ulong index = 0;
        for (int i = PointerSize - 1; i >= 0; i--)
        {
            index = index << 8 | holder.Data[at + i];
        }

        if (index == 0 || index > (ulong)_pointers.Count)
        {
            return false;
        }

        Pointer pointer = _pointers[(int)index - 1];
        allocation = _allocations[pointer.Allocation];
        offset = pointer.Offset;
        return allocation.Live;
    }

    public Value Read(Pointer pointer, int size, SourceSpan span)
    {
        Allocation allocation = Check(pointer, size, span);
        byte[] bytes = new byte[size];
        Array.Copy(allocation.Data, pointer.Offset, bytes, 0, size);
        ReadOnlySpan<bool> held = allocation.Defined.AsSpan(pointer.Offset, size);
        bool[]? defined = held.Contains(false) ? held.ToArray() : null;
        return new Value(bytes, defined);
    }

    public void Write(Pointer pointer, Value value, SourceSpan span)
    {
        Allocation allocation = Check(pointer, value.Size, span);
        if (allocation.Kind == AllocationKind.Constant)
        {
            throw new ComptimeError(DiagnosticCode.CD4007, "write to constant data", span);
        }

        if (allocation.Kind == AllocationKind.Global)
        {
            throw new ComptimeError(DiagnosticCode.CD4010, "comptime code cannot write a static field", span);
        }

        Array.Copy(value.Bytes, 0, allocation.Data, pointer.Offset, value.Size);
        value.CopyDefinitionTo(allocation.Defined, pointer.Offset);
    }

    private Allocation Check(Pointer pointer, int size, SourceSpan span)
    {
        Allocation allocation = _allocations[pointer.Allocation];
        if (!allocation.Live)
        {
            throw new ComptimeError(DiagnosticCode.CD4007, DeadAllocation, span);
        }

        if (pointer.Offset < 0 || pointer.Offset + size > allocation.Data.Length)
        {
            throw new ComptimeError(DiagnosticCode.CD4007, OutOfBounds, span);
        }

        return allocation;
    }
}
