namespace Std;

public interface IFormattable
{
    Result Format(IWriter writer, ReadOnlySpan<byte> format);

    static abstract bool IsValidFormat(ReadOnlySpan<byte> format);
}
