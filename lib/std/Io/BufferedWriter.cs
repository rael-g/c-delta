namespace Std;

public struct BufferedWriter<T> : IWriter where T : IWriter
{
    public T Inner;
    public Span<byte> _buffer;
    public int _used;

    public BufferedWriter(T inner, Span<byte> buffer)
    {
        Inner = inner;
        _buffer = buffer;
        _used = 0;
    }

    public Result Write(ReadOnlySpan<byte> buffer)
    {
        if (_buffer.Length == 0)
        {
            return Inner.Write(buffer);
        }

        ReadOnlySpan<byte> rest = buffer;
        while (rest.Length > 0)
        {
            if (_used == _buffer.Length)
            {
                Drain().Try();
            }

            int count = _buffer.Length - _used;
            if (count > rest.Length)
            {
                count = rest.Length;
            }

            Mem.Copy(rest.Slice(0, count), _buffer.Slice(_used, count));
            _used += count;
            rest = rest.Slice(count);
        }

        if (_used == _buffer.Length)
        {
            Drain().Try();
        }

        return default;
    }

    public Result Flush()
    {
        Drain().Try();
        return Inner.Flush();
    }

    private Result Drain()
    {
        if (_used > 0)
        {
            Inner.Write(_buffer.Slice(0, _used)).Try();
            _used = 0;
        }

        return default;
    }
}
