namespace Std;

/// <summary>The error set of text conversion.</summary>
public enum TextError
{
    /// <summary>The text is not in the expected format.</summary>
    InvalidFormat,
    /// <summary>The number does not fit its type.</summary>
    Overflow,
    /// <summary>The bytes are not UTF-8.</summary>
    InvalidUtf8,
}
