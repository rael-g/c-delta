using System.Collections.Generic;

namespace Std;

/// <summary>Operations on memory and spans.</summary>
public static class Mem
{
    private const int Absent = -1;

    /// <summary>Returns whether the spans have the same length and equal elements by the std's equality.</summary>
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

    /// <summary>Returns the index of the first <c>value</c>, or -1.</summary>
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

    /// <summary>Returns the index of the first occurrence of <c>value</c>, or -1.</summary>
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

    /// <summary>Returns the index of the last <c>value</c>, or -1.</summary>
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

    /// <summary>Returns the index of the last occurrence of <c>value</c>, or -1.</summary>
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

    /// <summary>Returns whether <c>span</c> begins with <c>value</c>.</summary>
    public static bool StartsWith<T>(this ReadOnlySpan<T> span, ReadOnlySpan<T> value) =>
        value.Length <= span.Length && Eql(span.Slice(0, value.Length), value);

    /// <summary>Returns whether <c>span</c> ends with <c>value</c>.</summary>
    public static bool EndsWith<T>(this ReadOnlySpan<T> span, ReadOnlySpan<T> value) =>
        value.Length <= span.Length && Eql(span.Slice(span.Length - value.Length), value);

    /// <summary>Returns the index of the first <c>value</c>, or -1.</summary>
    public static int IndexOf<T>(this Span<T> span, T value) => IndexOf((ReadOnlySpan<T>)span, value);

    /// <summary>Returns the index of the first occurrence of <c>value</c>, or -1.</summary>
    public static int IndexOf<T>(this Span<T> span, ReadOnlySpan<T> value) => IndexOf((ReadOnlySpan<T>)span, value);

    /// <summary>Returns the index of the last <c>value</c>, or -1.</summary>
    public static int LastIndexOf<T>(this Span<T> span, T value) => LastIndexOf((ReadOnlySpan<T>)span, value);

    /// <summary>Returns the index of the last occurrence of <c>value</c>, or -1.</summary>
    public static int LastIndexOf<T>(this Span<T> span, ReadOnlySpan<T> value) => LastIndexOf((ReadOnlySpan<T>)span, value);

    /// <summary>Returns whether <c>span</c> begins with <c>value</c>.</summary>
    public static bool StartsWith<T>(this Span<T> span, ReadOnlySpan<T> value) => StartsWith((ReadOnlySpan<T>)span, value);

    /// <summary>Returns whether <c>span</c> ends with <c>value</c>.</summary>
    public static bool EndsWith<T>(this Span<T> span, ReadOnlySpan<T> value) => EndsWith((ReadOnlySpan<T>)span, value);

    /// <summary>Copies <c>source</c> into <c>destination</c>; a destination shorter than the source is illegal behavior.</summary>
    public static void Copy<T>(ReadOnlySpan<T> source, Span<T> destination)
    {
        Span<T> target = destination.Slice(0, source.Length);
        for (int i = 0; i < source.Length; i++)
        {
            target[i] = source[i];
        }
    }

    /// <summary>Sets every element of <c>destination</c> to <c>value</c>.</summary>
    public static void Set<T>(Span<T> destination, T value)
    {
        for (int i = 0; i < destination.Length; i++)
        {
            destination[i] = value;
        }
    }

    /// <summary>Exchanges the values <c>a</c> and <c>b</c> refer to.</summary>
    public static void Swap<T>(ref T a, ref T b)
    {
        T held = a;
        a = b;
        b = held;
    }

    /// <summary>Allocates one <c>T</c> from <c>allocator</c> and gives its address in <c>value</c>.</summary>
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

    /// <summary>Gives <c>value</c>, made by <c>Create</c>, back to <c>allocator</c>.</summary>
    public static unsafe void Destroy<T>(IAllocator allocator, T* value) where T : unmanaged
    {
        allocator.Free(new Span<byte>((byte*)value, (int)SizeOf<T>()));
    }

    /// <summary>Allocates <c>length</c> elements from <c>allocator</c>.</summary>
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

    /// <summary>Gives <c>span</c>, made by <c>AllocSpan</c>, back to <c>allocator</c>.</summary>
    public static void FreeSpan<T>(IAllocator allocator, ReadOnlySpan<T> span)
    {
        if (span.Length > 0)
        {
            allocator.Free(MemoryMarshal.CreateReadOnlySpan(ref Unsafe.As<T, byte>(ref Unsafe.AsRef(in span[0])), span.Length * (int)SizeOf<T>()));
        }
    }

    /// <summary>Copies <c>source</c> into memory from <c>allocator</c>.</summary>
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

static class MemTests
{
    [Test]
    static Result EqlComparesLengthThenElements()
    {
        ReadOnlySpan<int> a = [1, 2, 3];
        Assert.True(Mem.Eql(a, [1, 2, 3])).Try();
        Assert.False(Mem.Eql(a, [1, 2])).Try();
        return Assert.False(Mem.Eql(a, [1, 2, 4]));
    }
}
