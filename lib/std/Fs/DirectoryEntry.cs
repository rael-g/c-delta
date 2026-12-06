namespace Std;

/// <summary>An entry of a directory.</summary>
public struct DirectoryEntry
{
    /// <summary>The bare name of the entry, valid until the next call of <c>Next</c>.</summary>
    public string Name;
    /// <summary>The kind of the entry; a link is not followed.</summary>
    public FileKind Kind;
}
