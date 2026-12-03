using System;
using CDelta;

static class Program
{
    class WeightAttribute : Attribute
    {
        public WeightAttribute(int weight) => Weight = weight;

        public int Weight;

        public string Label;
    }

    class OnAttribute<T> : Attribute
    {
    }

    class ListAttribute : Attribute
    {
        public ListAttribute(int[] items) => Items = items;

        public int[] Items;

        public Type Kind;
    }

    struct Hit
    {
        public int Damage;
        public int Source;
    }

    [Weight(7, Label = "box")]
    [On<Hit>]
        [List(new[] { 1, 2, 3 }, Kind = typeof(Hit))]
    struct Box
    {
        [Weight(2)]
        public int Left;

        public int Middle;

        [Weight(3)]
        [Mark]
        public int Right;
    }

    class MarkAttribute : Attribute
    {
    }

    static int Summary()
    {
        var type = TypeInfo.Of<Box>();
        int total = type.Attributes.Length * 10000;
        foreach (var attribute in type.Attributes)
        {
            if (attribute.Type.Name[0] == (byte)'W')
            {
                total += attribute.Arguments[0].Value<int>() * 1000;
                total += attribute.NamedArguments[0].Value<ReadOnlySpan<byte>>().Length * 100;
                total += attribute.NamedArguments[0].Name.Length;
            }
            else if (attribute.Type.Name[0] == (byte)'O')
            {
                total += attribute.Type.TypeArguments[0].Fields.Length * 10;
            }
            else
            {
                foreach (int item in attribute.Arguments[0].Value<ReadOnlySpan<int>>())
                {
                    total += item;
                }

                total += attribute.NamedArguments[0].Value<TypeInfo>() == TypeInfo.Of<Hit>() ? 1 : 0;
            }
        }

        foreach (var field in type.Fields)
        {
            total += field.Attributes.Length * 100000;
        }

        return total;
    }

    static int Walk<T>()
    {
        int total = 0;
        foreach (var field in TypeInfo.Of<T>().Fields)
        {
            foreach (var attribute in field.Attributes)
            {
                if (attribute.Type.Name[0] == (byte)'W')
                    total = total * 10 + attribute.Arguments[0].Value<int>();
            }
        }

        return total;
    }

    public static readonly int Computed = Summary();

    public static readonly int Walked = Walk<Box>();

    static int Main() => Computed == 337332 && Walked == 23 && Walk<Box>() == 23 ? 42 : Computed % 251;
}
