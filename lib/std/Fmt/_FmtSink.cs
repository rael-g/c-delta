namespace Std;

/// <summary>Implementation detail of the formatting handlers; not part of the contract.</summary>
public enum _SinkKind
{
    /// <summary>Implementation detail of the formatting handlers; not part of the contract.</summary>
    Count,
    /// <summary>Implementation detail of the formatting handlers; not part of the contract.</summary>
    Writer,
    /// <summary>Implementation detail of the formatting handlers; not part of the contract.</summary>
    Stream,
    /// <summary>Implementation detail of the formatting handlers; not part of the contract.</summary>
    Buffer,
    /// <summary>Implementation detail of the formatting handlers; not part of the contract.</summary>
    Allocator,
}

/// <summary>Implementation detail of the formatting handlers; not part of the contract.</summary>
public unsafe struct _FmtSink : IWriter
{
    private const int PendingCapacity = 512;
    private const int BytesPerHole = 16;
    private const int ContinuationMask = 0xC0;
    private const int ContinuationTag = 0x80;

    /// <summary>State of the implementation; not part of the contract.</summary>
    private byte[] _pending = new byte[PendingCapacity];
    /// <summary>State of the implementation; not part of the contract.</summary>
    private int _used;
    /// <summary>State of the implementation; not part of the contract.</summary>
    private _SinkKind _kind;
    /// <summary>State of the implementation; not part of the contract.</summary>
    private IWriter _writer;
    /// <summary>State of the implementation; not part of the contract.</summary>
    private File _stream;
    /// <summary>State of the implementation; not part of the contract.</summary>
    private Span<byte> _target;
    /// <summary>State of the implementation; not part of the contract.</summary>
    private IAllocator _allocator;
    /// <summary>State of the implementation; not part of the contract.</summary>
    private Result _state;

    /// <summary>Implementation detail of the formatting handlers; not part of the contract.</summary>
    public _FmtSink()
    {
    }

    /// <summary>Implementation detail of the formatting handlers; not part of the contract.</summary>
    public int ByteCount;
    /// <summary>Implementation detail of the formatting handlers; not part of the contract.</summary>
    public int CharacterCount;

    /// <summary>Implementation detail of the formatting handlers; not part of the contract.</summary>
    public static _FmtSink Counter() => default;

    /// <summary>Implementation detail of the formatting handlers; not part of the contract.</summary>
    public static _FmtSink ToWriter(IWriter writer)
    {
        _FmtSink sink = default;
        sink._kind = _SinkKind.Writer;
        sink._writer = writer;
        return sink;
    }

    /// <summary>Implementation detail of the formatting handlers; not part of the contract.</summary>
    public static _FmtSink ToStream(File stream)
    {
        _FmtSink sink = default;
        sink._kind = _SinkKind.Stream;
        sink._stream = stream;
        return sink;
    }

    /// <summary>Implementation detail of the formatting handlers; not part of the contract.</summary>
    public static _FmtSink ToBuffer(Span<byte> buffer)
    {
        _FmtSink sink = default;
        sink._kind = _SinkKind.Buffer;
        sink._target = buffer;
        return sink;
    }

    /// <summary>Implementation detail of the formatting handlers; not part of the contract.</summary>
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

    /// <summary>Implementation detail of the formatting handlers; not part of the contract.</summary>
    public bool Succeeding() => !_state.IsError;

    /// <summary>Implementation detail of the formatting handlers; not part of the contract.</summary>
    public Result Write(ReadOnlySpan<byte> buffer)
    {
        Append(buffer);
        return _state;
    }

    /// <summary>Implementation detail of the formatting handlers; not part of the contract.</summary>
    public Result Flush() => _state;

    /// <summary>Implementation detail of the formatting handlers; not part of the contract.</summary>
    public void Reject(Result failure)
    {
        if (!_state.IsError)
        {
            _state = failure;
        }
    }

    /// <summary>Implementation detail of the formatting handlers; not part of the contract.</summary>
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

    /// <summary>Implementation detail of the formatting handlers; not part of the contract.</summary>
    public void Repeat(byte value, int count)
    {
        byte* one = stackalloc byte[1];
        *one = value;
        for (int i = 0; i < count; i++)
        {
            Append(new ReadOnlySpan<byte>(one, 1));
        }
    }

    /// <summary>Implementation detail of the formatting handlers; not part of the contract.</summary>
    public Result Finish()
    {
        if (_kind is _SinkKind.Writer or _SinkKind.Stream)
        {
            Drain();
        }

        return _state;
    }

    /// <summary>Implementation detail of the formatting handlers; not part of the contract.</summary>
    public Result<string> Text()
    {
        if (_state.IsError)
        {
            return _state.Error;
        }

        return Utf8.Trusted(_target.Slice(0, _used));
    }

    /// <summary>Implementation detail of the formatting handlers; not part of the contract.</summary>
    public string AllocatedText()
    {
        if (_state.IsError)
        {
            Storage.OutOfMemory();
        }

        if (!_allocator.Resize(_target, (nuint)_used, 1).TryGet(out Span<byte> exact, out _))
        {
            _allocator.Free(_target);
            Storage.OutOfMemory();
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
