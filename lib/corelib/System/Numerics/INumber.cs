namespace System.Numerics;

/// <summary>A number of generic math, ordered and with the arithmetic operators.</summary>
public interface INumber<TSelf> : INumberBase<TSelf>, IComparisonOperators<TSelf, TSelf, bool>
    where TSelf : INumber<TSelf>
{
}
