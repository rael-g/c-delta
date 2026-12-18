namespace Std;

/// <summary>The error set of input, output and the operating system, mapped from <c>errno</c> and Win32 codes; any code not named is <c>Unexpected</c>.</summary>
public enum IoError
{
    /// <summary>The file or directory does not exist.</summary>
    NotFound,
    /// <summary>The file or directory already exists.</summary>
    AlreadyExists,
    /// <summary>The operation is not permitted.</summary>
    AccessDenied,
    /// <summary>The path is a directory where a file was needed.</summary>
    IsDirectory,
    /// <summary>The path is not a directory where one was needed.</summary>
    NotDirectory,
    /// <summary>The directory has entries.</summary>
    DirectoryNotEmpty,
    /// <summary>The path is longer than the platform allows.</summary>
    NameTooLong,
    /// <summary>The path holds a NUL byte or a character the platform rejects.</summary>
    InvalidName,
    /// <summary>The device has no space left.</summary>
    NoSpaceLeft,
    /// <summary>The file system is read-only.</summary>
    ReadOnlyFileSystem,
    /// <summary>The file is in use.</summary>
    FileBusy,
    /// <summary>The other end of the pipe is closed.</summary>
    BrokenPipe,
    /// <summary>The process or the system has too many open files.</summary>
    TooManyOpenFiles,
    /// <summary>The system lacks a resource the call needs.</summary>
    SystemResources,
    /// <summary>The device reported an input or output error.</summary>
    InputOutput,
    /// <summary>The position is before the start of the file.</summary>
    InvalidSeek,
    /// <summary>The file is a pipe or a terminal and has no position.</summary>
    Unseekable,
    /// <summary>Any other error the operating system reports.</summary>
    Unexpected,
    /// <summary>A read needed more bytes than the stream has.</summary>
    EndOfStream,
    /// <summary>A line does not fit the buffer that reads it.</summary>
    StreamTooLong,
    /// <summary>Text read from outside is not UTF-8.</summary>
    InvalidUtf8,
    /// <summary>An allocator the call was given has no memory left.</summary>
    OutOfMemory,
}

static class IoErrorTests
{
    [Test]
    static Result TheSetNamesTheErrorsOfTheStd()
    {
        Assert.Equal("NotFound", Utf8.Trusted(Fail(IoError.NotFound).Name)).Try();
        Assert.Equal("EndOfStream", Utf8.Trusted(Fail(IoError.EndOfStream).Name)).Try();
        Assert.Equal("StreamTooLong", Utf8.Trusted(Fail(IoError.StreamTooLong).Name)).Try();
        Assert.Equal("InvalidUtf8", Utf8.Trusted(Fail(IoError.InvalidUtf8).Name)).Try();
        return Assert.Equal("OutOfMemory", Utf8.Trusted(Fail(IoError.OutOfMemory).Name));
    }
}
