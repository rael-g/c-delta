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
