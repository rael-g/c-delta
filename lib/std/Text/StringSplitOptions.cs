using System;

namespace Std;

/// <summary>Options of <c>Split</c>.</summary>
[Flags]
public enum StringSplitOptions
{
    /// <summary>No option.</summary>
    None = 0,
    /// <summary>Leaves out empty parts.</summary>
    RemoveEmptyEntries = 1,
    /// <summary>Trims white space from each part.</summary>
    TrimEntries = 2,
}
