using System.Collections.Generic;

namespace Std;

public static class Mem
{
    private const int Absent = -1;

    public static bool Eql<T>(ReadOnlySpan<T> a, ReadOnlySpan<T> b)
    {
        if (a.Length != b.Length)
        {
            return false;
        }

        for (int i = 0; i < a.Length; i++)
        {
            if (!EqualityComparer<T>.Default.Equals(a[i], b[i]))
            {
                return false;
            }
        }

        return true;
    }

    public static int IndexOf<T>(this ReadOnlySpan<T> span, T value)
    {
        for (int i = 0; i < span.Length; i++)
        {
            if (EqualityComparer<T>.Default.Equals(span[i], value))
            {
                return i;
            }
        }

        return Absent;
    }

    public static int IndexOf<T>(this ReadOnlySpan<T> span, ReadOnlySpan<T> value)
    {
        for (int i = 0; i <= span.Length - value.Length; i++)
        {
            if (Eql(span.Slice(i, value.Length), value))
            {
                return i;
            }
        }

        return Absent;
    }

    public static int LastIndexOf<T>(this ReadOnlySpan<T> span, T value)
    {
        for (int i = span.Length - 1; i >= 0; i--)
        {
            if (EqualityComparer<T>.Default.Equals(span[i], value))
            {
                return i;
            }
        }

        return Absent;
    }

    public static int LastIndexOf<T>(this ReadOnlySpan<T> span, ReadOnlySpan<T> value)
    {
        for (int i = span.Length - value.Length; i >= 0; i--)
        {
            if (Eql(span.Slice(i, value.Length), value))
            {
                return i;
            }
        }

        return Absent;
    }

    public static bool StartsWith<T>(this ReadOnlySpan<T> span, ReadOnlySpan<T> value) =>
        value.Length <= span.Length && Eql(span.Slice(0, value.Length), value);

    public static bool EndsWith<T>(this ReadOnlySpan<T> span, ReadOnlySpan<T> value) =>
        value.Length <= span.Length && Eql(span.Slice(span.Length - value.Length), value);

    public static int IndexOf<T>(this Span<T> span, T value) => IndexOf((ReadOnlySpan<T>)span, value);

    public static int IndexOf<T>(this Span<T> span, ReadOnlySpan<T> value) => IndexOf((ReadOnlySpan<T>)span, value);

    public static int LastIndexOf<T>(this Span<T> span, T value) => LastIndexOf((ReadOnlySpan<T>)span, value);

    public static int LastIndexOf<T>(this Span<T> span, ReadOnlySpan<T> value) => LastIndexOf((ReadOnlySpan<T>)span, value);

    public static bool StartsWith<T>(this Span<T> span, ReadOnlySpan<T> value) => StartsWith((ReadOnlySpan<T>)span, value);

    public static bool EndsWith<T>(this Span<T> span, ReadOnlySpan<T> value) => EndsWith((ReadOnlySpan<T>)span, value);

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

    public static void FreeSpan<T>(IAllocator allocator, ReadOnlySpan<T> span)
    {
        if (span.Length > 0)
        {
            allocator.Free(MemoryMarshal.CreateReadOnlySpan(ref Unsafe.As<T, byte>(ref Unsafe.AsRef(in span[0])), span.Length * (int)SizeOf<T>()));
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
