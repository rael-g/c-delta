namespace Std;

public static class Mem
{
    public static bool Eql(ReadOnlySpan<byte> a, ReadOnlySpan<byte> b)
    {
        if (a.Length != b.Length)
        {
            return false;
        }

        for (int i = 0; i < a.Length; i++)
        {
            if (a[i] != b[i])
            {
                return false;
            }
        }

        return true;
    }

    public static void Copy<T>(ReadOnlySpan<T> source, Span<T> destination)
    {
        Span<T> target = destination.Slice(0, source.Length);
        for (int i = 0; i < source.Length; i++)
        {
            target[i] = source[i];
        }
    }

    public static void Set<T>(Span<T> destination, T value)
    {
        for (int i = 0; i < destination.Length; i++)
        {
            destination[i] = value;
        }
    }

    public static void Swap<T>(ref T a, ref T b)
    {
        T held = a;
        a = b;
        b = held;
    }

    public static unsafe Result<CDelta.Void, AllocError> Create<T>(IAllocator allocator, out T* value) where T : unmanaged
    {
        value = null;
        if (!allocator.Alloc(SizeOf<T>(), AlignmentOf<T>()).TryGet(out Span<byte> bytes, out _))
        {
            return AllocError.OutOfMemory;
        }

        fixed (byte* start = bytes)
        {
            value = (T*)start;
        }

        return default;
    }

    public static unsafe void Destroy<T>(IAllocator allocator, T* value) where T : unmanaged
    {
        allocator.Free(new Span<byte>((byte*)value, (int)SizeOf<T>()));
    }

    public static Result<Span<T>, AllocError> AllocSpan<T>(IAllocator allocator, int length)
    {
        if (length < 0)
        {
            throw Panic("a negative length"u8);
        }

        if (length == 0)
        {
            return default(Span<T>);
        }

        if (!allocator.Alloc((nuint)length * SizeOf<T>(), AlignmentOf<T>()).TryGet(out Span<byte> bytes, out _))
        {
            return AllocError.OutOfMemory;
        }

        return MemoryMarshal.CreateSpan(ref Unsafe.As<byte, T>(ref bytes[0]), length);
    }

    public static void FreeSpan<T>(IAllocator allocator, Span<T> span)
    {
        if (span.Length > 0)
        {
            allocator.Free(MemoryMarshal.CreateSpan(ref Unsafe.As<T, byte>(ref span[0]), span.Length * (int)SizeOf<T>()));
        }
    }

    public static Result<Span<T>, AllocError> Dupe<T>(IAllocator allocator, ReadOnlySpan<T> source)
    {
        if (!AllocSpan<T>(allocator, source.Length).TryGet(out Span<T> copy, out AllocError error))
        {
            return error;
        }

        Copy(source, copy);
        return copy;
    }

    private static nuint SizeOf<T>() => (nuint)Unsafe.SizeOf<T>();

    private static nuint AlignmentOf<T>() => (nuint)TypeInfo.Of<T>().Alignment;
}
