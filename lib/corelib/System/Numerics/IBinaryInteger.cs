namespace System.Numerics;

public interface IBinaryInteger<TSelf> : INumber<TSelf>
    where TSelf : IBinaryInteger<TSelf>
{
}
