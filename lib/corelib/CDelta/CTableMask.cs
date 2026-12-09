namespace CDelta;

/// <summary>Answers, for a struct, which methods of a C table interface it implements itself.</summary>
public static class CTableMask
{
    /// <summary>Returns a bit for each method of the interface <c>TInterface</c>, in declaration order, set when <c>T</c> implements it itself rather than by the default body.</summary>
    public static ulong Of<T, TInterface>() where T : struct => throw null;
}
