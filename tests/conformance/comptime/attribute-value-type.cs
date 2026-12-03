using System;
using CDelta;

class WeightAttribute : Attribute
{
    public WeightAttribute(int weight) => Weight = weight;

    public int Weight;
}

[Weight(1)]
struct Box
{
    public int Left;
}

static class Program
{
    static long Read() => TypeInfo.Of<Box>().Attributes[0].Arguments[0].Value<long>();

    public static readonly long Wrong = Read();

    static int Main() => (int)Wrong;
}
