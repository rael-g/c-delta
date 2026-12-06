namespace Std;

/// <summary>How a file is opened.</summary>
public enum FileMode
{
    /// <summary>Creates a new file, failing when it exists.</summary>
    CreateNew = 1,
    /// <summary>Creates a file, truncating it when it exists.</summary>
    Create,
    /// <summary>Opens an existing file, failing when it is missing.</summary>
    Open,
    /// <summary>Opens a file, creating it when it is missing.</summary>
    OpenOrCreate,
    /// <summary>Opens an existing file and truncates it.</summary>
    Truncate,
    /// <summary>Opens or creates a file and writes every <c>Write</c> at its end.</summary>
    Append,
}
