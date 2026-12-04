namespace Std;

public interface IWriter
{
    Result Write(ReadOnlySpan<byte> buffer);

    Result Flush();
}
