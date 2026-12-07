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

static class TextErrorTests
{
    [Test]
    static Result TheSetNamesTheThreeFailures()
    {
        Assert.Equal("InvalidFormat", Utf8.Trusted(Fail(TextError.InvalidFormat).Name)).Try();
        Assert.Equal("Overflow", Utf8.Trusted(Fail(TextError.Overflow).Name)).Try();
        return Assert.Equal("InvalidUtf8", Utf8.Trusted(Fail(TextError.InvalidUtf8).Name));
    }
}
