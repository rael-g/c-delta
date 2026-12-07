namespace Std;

/// <summary>The access a file is opened with.</summary>
public enum FileAccess
{
    /// <summary>Read access.</summary>
    Read = 1,
    /// <summary>Write access.</summary>
    Write,
    /// <summary>Read and write access.</summary>
    ReadWrite,
}

static class FileAccessTests
{
    [Test]
    static Result MembersHaveTheDocumentedValues()
    {
        Assert.Equal(1, (int)FileAccess.Read).Try();
        Assert.Equal(2, (int)FileAccess.Write).Try();
        return Assert.Equal(3, (int)FileAccess.ReadWrite);
    }
}
