namespace Std;

/// <summary>A source of bytes.</summary>
public interface IReader
{
    /// <summary>Reads up to <c>buffer.Length</c> bytes and returns the count, 0 only at the end of the stream or for an empty buffer.</summary>
    Result<int> Read(Span<byte> buffer);

    /// <summary>Reads until <c>buffer</c> is full, or fails with <c>EndOfStream</c> before that.</summary>
    Result ReadExactly(Span<byte> buffer)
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
