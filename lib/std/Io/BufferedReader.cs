namespace Std;

public struct BufferedReader<T> : IReader where T : IReader
{
    public T Inner;
    public Span<byte> _buffer;
    public int _start;
    public int _end;

    public BufferedReader(T inner, Span<byte> buffer)
    {
        Inner = inner;
        _buffer = buffer;
        _start = 0;
        _end = 0;
    }

    public Result<int> Read(Span<byte> buffer)
    {
        if (buffer.Length == 0)
        {
            return 0;
        }

        if (_start == _end)
        {
            if (buffer.Length >= _buffer.Length)
            {
                return Inner.Read(buffer);
            }

            _end = Inner.Read(_buffer).Try();
            _start = 0;
        }

        int count = _end - _start;
        if (count > buffer.Length)
        {
            count = buffer.Length;
        }

        Mem.Copy<byte>(_buffer.Slice(_start, count), buffer.Slice(0, count));
        _start += count;
        return count;
    }

    public Result ReadExactly(Span<byte> buffer)
    {
        int filled = 0;
        while (filled < buffer.Length)
        {
            int count = Read(buffer.Slice(filled)).Try();
            if (count == 0)
            {
                return Fail(IoError.EndOfStream);
            }

            filled += count;
        }

        return default;
    }
}
