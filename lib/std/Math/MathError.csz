namespace Std;

/// <summary>The error set of checked arithmetic.</summary>
public enum MathError
{
    /// <summary>The result does not fit the type.</summary>
    Overflow,
}

static class MathErrorTests
{
    [Test]
    static Result TheSetHasOverflow()
    {
        Assert.Equal("Overflow", Utf8.Trusted(Fail(MathError.Overflow).Name)).Try();
        return Assert.Equal(0, (int)MathError.Overflow);
    }
}
