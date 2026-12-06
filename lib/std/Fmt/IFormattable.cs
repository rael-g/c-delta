namespace Std;

/// <summary>A type that formats itself in an interpolation hole.</summary>
public interface IFormattable
{
    /// <summary>Writes the text of the value to <c>writer</c> according to <c>format</c>, empty when the hole has none; it must write the same bytes every time it is called.</summary>
    Result Format(IWriter writer, ReadOnlySpan<byte> format);

    /// <summary>Returns whether <c>format</c> is a specifier the type accepts; a false one is a compile error at the hole.</summary>
    static abstract bool IsValidFormat(ReadOnlySpan<byte> format);
}
