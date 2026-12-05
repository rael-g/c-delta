using System.Runtime.CompilerServices;
using System.Text;

namespace Std;

public unsafe struct StringBuilder : IWriter, IDisposable
{
    public IAllocator _allocator;
    public Span<byte> _bytes;
    public int _length;

    private const int LongestRune = 4;
    private const int ContinuationMask = 0xC0;
    private const int ContinuationTag = 0x80;

    public StringBuilder(IAllocator allocator)
    {
        _allocator = allocator;
        _bytes = default;
        _length = 0;
    }

    public readonly int Length() => _length;

    public readonly int Capacity() => _bytes.Length;

    public readonly string AsString() => Utf8.Trusted(_bytes.Slice(0, _length));

    public Result<int, AllocError> EnsureCapacity(int capacity)
    {
        if (capacity > _bytes.Length)
        {
            if (!Mem.AllocSpan<byte>(_allocator, capacity).TryGet(out Span<byte> grown, out AllocError error))
            {
                return error;
            }

            Mem.Copy<byte>(_bytes.Slice(0, _length), grown.Slice(0, _length));
            Mem.FreeSpan<byte>(_allocator, _bytes);
            _bytes = grown;
        }

        return _bytes.Length;
    }

    [AllocationPanic]
    public void Append(string value)
    {
        if (!Splice(_length, 0, value))
        {
            Storage.OutOfMemory();
        }
    }

    [AllocationPanic]
    public void Append(Rune value)
    {
        byte* encoded = stackalloc byte[LongestRune];
        int width = Utf8.Encode(value.Value, encoded);
        if (!Splice(_length, 0, new ReadOnlySpan<byte>(encoded, width)))
        {
            Storage.OutOfMemory();
        }
    }

    [AllocationPanic]
    public void Append([InterpolatedStringHandlerArgument("")] ref AppendInterpolatedStringHandler handler)
    {
        Result written = handler.Finish();
        if (written.IsError)
        {
            if (Mem.Eql<byte>(written.Error.Name, "OutOfMemory"u8))
            {
                Storage.OutOfMemory();
            }

            throw Panic(written.Error.Name);
        }
    }

    [AllocationPanic]
    public void AppendLine() => Append("\n");

    [AllocationPanic]
    public void AppendLine(string value)
    {
        Append(value);
        AppendLine();
    }

    [AllocationPanic]
    public void Insert(int index, string value)
    {
        RequireBoundary(index);
        if (!Splice(index, 0, value))
        {
            Storage.OutOfMemory();
        }
    }

    [AllocationPanic]
    public void Replace(string oldValue, string newValue)
    {
        ReadOnlySpan<byte> wanted = oldValue;
        ReadOnlySpan<byte> replacement = newValue;
        if (wanted.Length == 0)
        {
            Defect.Illegal("the replaced string is empty"u8);
        }

        ReadOnlySpan<byte> text = _bytes.Slice(0, _length);
        int found = 0;
        for (int at = text.IndexOf(wanted); at >= 0; found++)
        {
            int after = at + wanted.Length;
            int next = text.Slice(after).IndexOf(wanted);
            at = next < 0 ? -1 : after + next;
        }

        if (found == 0)
        {
            return;
        }

        int length = checked(_length + found * (replacement.Length - wanted.Length));
        int capacity = length > _bytes.Length ? Storage.Grown(_bytes.Length, length) : _bytes.Length;
        if (!Mem.AllocSpan<byte>(_allocator, capacity).TryGet(out Span<byte> result, out _))
        {
            Storage.OutOfMemory();
        }

        int read = 0;
        int written = 0;
        for (int i = 0; i < found; i++)
        {
            int skipped = text.Slice(read).IndexOf(wanted);
            Mem.Copy<byte>(text.Slice(read, skipped), result.Slice(written, skipped));
            written += skipped;
            Mem.Copy<byte>(replacement, result.Slice(written, replacement.Length));
            written += replacement.Length;
            read += skipped + wanted.Length;
        }

        Mem.Copy<byte>(text.Slice(read), result.Slice(written, _length - read));
        Mem.FreeSpan<byte>(_allocator, _bytes);
        _bytes = result;
        _length = length;
    }

    public void Remove(int startIndex, int length)
    {
        if (length < 0 || startIndex < 0 || length > _length - startIndex)
        {
            Defect.Illegal("index out of bounds"u8);
        }

        RequireBoundary(startIndex);
        RequireBoundary(startIndex + length);
        for (int i = startIndex; i < _length - length; i++)
        {
            _bytes[i] = _bytes[i + length];
        }

        _length -= length;
    }

    public void Clear()
    {
        _length = 0;
    }

    public Result Write(ReadOnlySpan<byte> buffer)
    {
        if (!Splice(_length, 0, buffer))
        {
            return Fail(AllocError.OutOfMemory);
        }

        return default;
    }

    public Result Flush() => default;

    public void Dispose()
    {
        Mem.FreeSpan<byte>(_allocator, _bytes);
        _bytes = default;
        _length = 0;
    }

    [InterpolatedStringHandler]
    public struct AppendInterpolatedStringHandler
    {
        public _FmtSink _sink;

        public AppendInterpolatedStringHandler(int literalLength, int formattedCount, in StringBuilder stringBuilder)
        {
            _sink = _FmtSink.ToWriter(Interface<IWriter>.Of(ref Unsafe.AsRef(in stringBuilder)));
        }

        public bool AppendLiteral(string value)
        {
            _sink.Append(value);
            return Written();
        }

        [CompileErrorAtCaller]
        public bool AppendFormatted<T>(T value)
        {
            Values.Append(ref _sink, value, 0, ""u8);
            return Written();
        }

        [CompileErrorAtCaller]
        public bool AppendFormatted<T>(T value, [Comptime] ReadOnlySpan<byte> format)
        {
            Values.Append(ref _sink, value, 0, format);
            return Written();
        }

        [CompileErrorAtCaller]
        public bool AppendFormatted<T>(T value, int alignment)
        {
            Values.Append(ref _sink, value, alignment, ""u8);
            return Written();
        }

        [CompileErrorAtCaller]
        public bool AppendFormatted<T>(T value, int alignment, [Comptime] ReadOnlySpan<byte> format)
        {
            Values.Append(ref _sink, value, alignment, format);
            return Written();
        }

        public Result Finish() => _sink.Finish();

        private bool Written()
        {
            return !_sink.Finish().IsError;
        }
    }

    private readonly void RequireBoundary(int index)
    {
        if (index < 0 || index > _length || (index < _length && (_bytes[index] & ContinuationMask) == ContinuationTag))
        {
            Defect.Illegal("index out of bounds"u8);
        }
    }

    private readonly bool Aliases(ReadOnlySpan<byte> added)
    {
        if (added.Length == 0)
        {
            return false;
        }

        fixed (byte* source = added)
        {
            fixed (byte* own = _bytes)
            {
                for (int i = 0; i < _bytes.Length; i++)
                {
                    if (own + i == source)
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    private bool Splice(int at, int removed, ReadOnlySpan<byte> added)
    {
        int length = checked(_length - removed + added.Length);
        if (length > _bytes.Length || (at < _length && Aliases(added)))
        {
            int capacity = length > _bytes.Length ? Storage.Grown(_bytes.Length, length) : _bytes.Length;
            if (!Mem.AllocSpan<byte>(_allocator, capacity).TryGet(out Span<byte> moved, out _))
            {
                return false;
            }

            Mem.Copy<byte>(_bytes.Slice(0, at), moved.Slice(0, at));
            Mem.Copy<byte>(added, moved.Slice(at, added.Length));
            Mem.Copy<byte>(_bytes.Slice(at + removed, _length - at - removed), moved.Slice(at + added.Length, _length - at - removed));
            Mem.FreeSpan<byte>(_allocator, _bytes);
            _bytes = moved;
        }
        else
        {
            for (int i = _length - 1; i >= at + removed; i--)
            {
                _bytes[i + added.Length - removed] = _bytes[i];
            }

            Mem.Copy<byte>(added, _bytes.Slice(at, added.Length));
        }

        _length = length;
        return true;
    }
}
