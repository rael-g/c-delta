struct Record
{
    public int Id;
    public long Total;
    public byte Flag;
}

enum Color
{
    Red = 3,
    Green = 5,
}

static class Program
{
    public static readonly int Offsets = SumOffsets<Record>();
    public static readonly int Letters = FirstLetters<Record>();
    public static readonly long Values = SumMembers<Color>();
    public static readonly int Count = CountFields<Record>();

    static int SumOffsets<T>()
    {
        int total = 0;
        foreach (var field in TypeInfo.Of<T>().Fields)
            total += field.Offset + field.Type.Size;
        return total;
    }

    static int FirstLetters<T>()
    {
        int total = 0;
        foreach (var field in TypeInfo.Of<T>().Fields)
            total += field.Name[0] == (byte)'T' ? 100 : field.Name.Length;
        return total;
    }

    static long SumMembers<T>()
    {
        long total = 0;
        foreach (var member in TypeInfo.Of<T>().Members)
            total += member.Value * member.Name.Length;
        return total;
    }

    static int CountFields<T>() => TypeInfo.Of<T>().Fields.Length;

    static int Main() => Offsets == 37 && Letters == 106 && Values == 34 && Count == 3 ? 42 : 1;
}
