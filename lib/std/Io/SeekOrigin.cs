namespace Std;

/// <summary>The point a seek counts from.</summary>
public enum SeekOrigin
{
    /// <summary>The start of the file.</summary>
    Begin,
    /// <summary>The current position.</summary>
    Current,
    /// <summary>The end of the file.</summary>
    End,
}

static class SeekOriginTests
{
    [Test]
    static Result MembersAreOrderedAsInDotNet()
    {
        Assert.Equal(0, (int)SeekOrigin.Begin).Try();
        Assert.Equal(1, (int)SeekOrigin.Current).Try();
        return Assert.Equal(2, (int)SeekOrigin.End);
    }
}
