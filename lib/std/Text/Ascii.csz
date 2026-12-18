namespace Std;

/// <summary>ASCII text operations.</summary>
public static class Ascii
{
    private const byte FirstUpper = (byte)'A';
    private const byte LastUpper = (byte)'Z';
    private const int CaseDistance = 'a' - 'A';

    /// <summary>Returns whether the bytes are equal with ASCII letters compared case-insensitively.</summary>
    public static bool EqualsIgnoreCase(ReadOnlySpan<byte> left, ReadOnlySpan<byte> right)
    {
        if (left.Length != right.Length)
        {
            return false;
        }

        for (int i = 0; i < left.Length; i++)
        {
            if (Folded(left[i]) != Folded(right[i]))
            {
                return false;
            }
        }

        return true;
    }

    private static int Folded(byte value) => value >= FirstUpper && value <= LastUpper ? value + CaseDistance : value;
}

static class AsciiTests
{
    [Test]
    static Result EqualsIgnoreCaseFoldsOnlyAsciiLetters()
    {
        Assert.True(Ascii.EqualsIgnoreCase("Hello"u8, "hELLO"u8)).Try();
        Assert.False(Ascii.EqualsIgnoreCase("Hello"u8, "Hell"u8)).Try();
        Assert.False(Ascii.EqualsIgnoreCase("abc"u8, "abd"u8)).Try();
        Assert.True(Ascii.EqualsIgnoreCase(""u8, ""u8)).Try();
        Assert.True(Ascii.EqualsIgnoreCase("a1-_"u8, "A1-_"u8)).Try();
        Assert.False(Ascii.EqualsIgnoreCase("@"u8, "`"u8)).Try();
        Assert.False(Ascii.EqualsIgnoreCase("["u8, "{"u8)).Try();
        return Assert.False(Ascii.EqualsIgnoreCase("é"u8, "É"u8));
    }
}
