namespace Std;

/// <summary>The kind of a file system entry.</summary>
public enum FileKind
{
    /// <summary>A regular file.</summary>
    File,
    /// <summary>A directory.</summary>
    Directory,
    /// <summary>A symbolic link.</summary>
    SymbolicLink,
    /// <summary>Any other kind.</summary>
    Other,
}

static class FileKindTests
{
    [Test]
    static Result MembersAreDistinct()
    {
        Assert.Equal(0, (int)FileKind.File).Try();
        Assert.NotEqual(FileKind.File, FileKind.Directory).Try();
        Assert.NotEqual(FileKind.SymbolicLink, FileKind.Other).Try();
        var status = new FileStatus { Kind = FileKind.Directory, Length = 3, LastWriteTimeUnixNanoseconds = 4 };
        Assert.Equal(FileKind.Directory, status.Kind).Try();
        Assert.Equal(3L, status.Length).Try();
        return Assert.Equal(4L, status.LastWriteTimeUnixNanoseconds);
    }
}
