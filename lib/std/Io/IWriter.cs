namespace Std;

/// <summary>A sink of bytes.</summary>
public interface IWriter
{
    /// <summary>Writes the whole buffer or fails.</summary>
    Result Write(ReadOnlySpan<byte> buffer);

    /// <summary>Writes out what the writer holds.</summary>
    Result Flush();
}
