namespace Std;

public enum _SinkKind
{
    Count,
    Writer,
    Stream,
    Buffer,
    Allocator,
}

public unsafe struct _FmtSink : IWriter
{
    private const int PendingCapacity = 512;
    private const int BytesPerHole = 16;
    private const int ContinuationMask = 0xC0;
    private const int ContinuationTag = 0x80;

    public fixed byte _pending[PendingCapacity];
    public int _used;
    public _SinkKind _kind;
    public IWriter _writer;
    public File _stream;
    public Span<byte> _target;
    public IAllocator _allocator;
    public Result _state;

    public int ByteCount;
    public int CharacterCount;

    public static _FmtSink Counter() => default;

    public static _FmtSink ToWriter(IWriter writer)
    {
        _FmtSink sink = default;
        sink._kind = _SinkKind.Writer;
        sink._writer = writer;
        return sink;
    }

    public static _FmtSink ToStream(File stream)
    {
        _FmtSink sink = default;
        sink._kind = _SinkKind.Stream;
        sink._stream = stream;
        return sink;
    }

    public static _FmtSink ToBuffer(Span<byte> buffer)
    {
        _FmtSink sink = default;
        sink._kind = _SinkKind.Buffer;
        sink._target = buffer;
        return sink;
    }

    public static _FmtSink ToAllocator(IAllocator allocator, int literalLength, int formattedCount)
    {
        _FmtSink sink = default;
        sink._kind = _SinkKind.Allocator;
        sink._allocator = allocator;
        if (!allocator.Alloc((nuint)(literalLength + formattedCount * BytesPerHole), 1).TryGet(out Span<byte> memory, out _))
        {
            sink._state = Fail(AllocError.OutOfMemory);
            return sink;
        }

        sink._target = memory;
        return sink;
    }

    public bool Succeeding() => !_state.IsError;

    public Result Write(ReadOnlySpan<byte> buffer)
    {
        Append(buffer);
        return _state;
    }

    public Result Flush() => _state;

    public void Reject(Result failure)
    {
        if (!_state.IsError)
        {
            _state = failure;
        }
    }

    public void Append(ReadOnlySpan<byte> bytes)
    {
        if (_state.IsError || bytes.Length == 0)
        {
            return;
        }

        if (_kind == _SinkKind.Count)
        {
            Count(bytes);
        }
        else if (_kind == _SinkKind.Buffer)
        {
            if (bytes.Length > _target.Length - _used)
            {
                _state = Fail(IoError.NoSpaceLeft);
                return;
            }

            Store(bytes);
        }
        else if (_kind == _SinkKind.Allocator)
        {
            if (bytes.Length > _target.Length - _used && !Grow(_used + bytes.Length))
            {
                return;
            }

            Store(bytes);
        }
        else
        {
            Pend(bytes);
        }
    }

    public void Repeat(byte value, int count)
    {
        byte* one = stackalloc byte[1];
        *one = value;
        for (int i = 0; i < count; i++)
        {
            Append(new ReadOnlySpan<byte>(one, 1));
        }
    }

    public Result Finish()
    {
        if (_kind is _SinkKind.Writer or _SinkKind.Stream)
        {
            Drain();
        }

        return _state;
    }

    public Result<string> Text()
    {
        if (_state.IsError)
        {
            return _state.Error;
        }

        return Utf8.Trusted(_target.Slice(0, _used));
    }

    public Result<string> AllocatedText()
    {
        if (_state.IsError)
        {
            return _state.Error;
        }

        if (!_allocator.Resize(_target, (nuint)_used, 1).TryGet(out Span<byte> exact, out _))
        {
            _allocator.Free(_target);
            return Fail(AllocError.OutOfMemory);
        }

        return Utf8.Trusted(exact);
    }

    private void Count(ReadOnlySpan<byte> bytes)
    {
        ByteCount += bytes.Length;
        for (int i = 0; i < bytes.Length; i++)
        {
            if ((bytes[i] & ContinuationMask) != ContinuationTag)
            {
                CharacterCount++;
            }
        }
    }

    private void Store(ReadOnlySpan<byte> bytes)
    {
        Mem.Copy<byte>(bytes, _target.Slice(_used, bytes.Length));
        _used += bytes.Length;
    }

    private bool Grow(int needed)
    {
        int length = Storage.Grown(_target.Length, needed);
        if (!_allocator.Resize(_target, (nuint)length, 1).TryGet(out Span<byte> grown, out _))
        {
            _allocator.Free(_target);
            _state = Fail(AllocError.OutOfMemory);
            return false;
        }

        _target = grown;
        return true;
    }

    private void Pend(ReadOnlySpan<byte> bytes)
    {
        for (int i = 0; i < bytes.Length; i++)
        {
            if (_used == PendingCapacity)
            {
                Drain();
                if (_state.IsError)
                {
                    return;
                }
            }

            _pending[_used] = bytes[i];
            _used++;
        }
    }

    private void Drain()
    {
        if (_state.IsError || _used == 0)
        {
            return;
        }

        fixed (byte* pending = _pending)
        {
            var bytes = new ReadOnlySpan<byte>(pending, _used);
            _state = _kind == _SinkKind.Writer ? _writer.Write(bytes) : _stream.Write(bytes);
        }

        _used = 0;
    }
}
