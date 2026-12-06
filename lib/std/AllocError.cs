namespace Std;

/// <summary>The error of an operation whose only failure is running out of memory.</summary>
public enum AllocError
{
    /// <summary>The allocator has no memory left to give.</summary>
    OutOfMemory,
}
