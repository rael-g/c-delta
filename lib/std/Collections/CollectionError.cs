namespace Std;

/// <summary>The error set of the collections.</summary>
public enum CollectionError
{
    /// <summary>The key is already present.</summary>
    DuplicateKey,
    /// <summary>The collection is full and the operation does not grow it.</summary>
    CapacityExceeded,
}

static class CollectionErrorTests
{
    [Test]
    static Result TheSetNamesBothFailures()
    {
        Assert.Equal("DuplicateKey", Utf8.Trusted(Fail(CollectionError.DuplicateKey).Name)).Try();
        return Assert.Equal("CapacityExceeded", Utf8.Trusted(Fail(CollectionError.CapacityExceeded).Name));
    }
}
