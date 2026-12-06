namespace Std;

/// <summary>The error set of the collections.</summary>
public enum CollectionError
{
    /// <summary>The key is already present.</summary>
    DuplicateKey,
    /// <summary>The collection is full and the operation does not grow it.</summary>
    CapacityExceeded,
}
