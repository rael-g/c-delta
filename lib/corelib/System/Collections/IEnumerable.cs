namespace System.Collections;

/// <summary>The C# contract for types that <c>foreach</c> enumerates.</summary>
public interface IEnumerable
{
    /// <summary>Returns an enumerator over the collection.</summary>
    IEnumerator GetEnumerator();
}
