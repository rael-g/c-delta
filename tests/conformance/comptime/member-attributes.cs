using System;
using CDelta;

static class Program
{
    class TagAttribute : Attribute
    {
        public TagAttribute(int value) => Value = value;

        public int Value;
    }

    enum Color
    {
        [Tag(3)]
        Red,
        Green,
        [Tag(4)]
        [Tag2]
        Blue,
    }

    class Tag2Attribute : Attribute
    {
    }

    struct Node
    {
        public int Weight;

        public void Visit([Tag(5)] int plain, ref int shared, in int input, ref readonly int view, out int result, [Comptime] int fixedCount)
        {
            result = plain + shared + input + view + fixedCount;
        }
    }

    static int Colors()
    {
        int total = 0;
        foreach (var member in TypeInfo.Of<Color>().Members)
        {
            total = total * 10 + member.Attributes.Length;
            foreach (var attribute in member.Attributes)
            {
                if (attribute.Arguments.Length == 1)
                    total = total * 10 + attribute.Arguments[0].Value<int>();
            }
        }

        return total;
    }

    static int Parameters()
    {
        int total = 0;
        int listed = 0;
        foreach (var method in TypeInfo.Of<Node>().Methods)
        {
            foreach (var parameter in method.Parameters)
            {
                total = total * 4 + (int)parameter.Passing;
                listed += parameter.Attributes.Length * 100000;
                foreach (var attribute in parameter.Attributes)
                    listed += attribute.Arguments[0].Value<int>() * 10000;
            }
        }

        return listed + total;
    }

    public static readonly int Colored = Colors();

    public static readonly int Passed = Parameters();

    static int Main() => Colored == 13024 && Passed == 150000 + 428 ? 42 : 1;
}
