namespace Std;

/// <summary>The status of a file system entry.</summary>
public struct FileStatus
{
    /// <summary>The kind of the entry.</summary>
    public FileKind Kind;
    /// <summary>The length in bytes.</summary>
    public long Length;
    /// <summary>The time of the last write, in nanoseconds since 1970-01-01 UTC.</summary>
    public long LastWriteTimeUnixNanoseconds;
}
