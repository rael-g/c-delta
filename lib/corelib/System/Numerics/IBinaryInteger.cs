namespace System.Numerics;

/// <summary>An integer type of generic math.</summary>
public interface IBinaryInteger<TSelf> : INumber<TSelf>
    where TSelf : IBinaryInteger<TSelf>
{
}
