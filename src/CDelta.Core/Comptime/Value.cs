namespace CDelta.Core.Comptime;

internal sealed class Value(byte[] bytes, bool[] defined)
{
    public byte[] Bytes { get; } = bytes;

    public bool[] Defined { get; } = defined;

    public int Size => Bytes.Length;

    public static Value Of(byte[] bytes)
    {
        bool[] defined = new bool[bytes.Length];
        Array.Fill(defined, true);
        return new Value(bytes, defined);
    }

    public static Value Zero(int size) => Of(new byte[size]);

    public static Value Undefined(int size) => new(new byte[size], new bool[size]);

    public bool IsFullyDefined()
    {
        foreach (bool item in Defined)
        {
            if (!item)
            {
                return false;
            }
        }

        return true;
    }

    public Value Part(int offset, int size)
    {
        byte[] bytes = new byte[size];
        bool[] defined = new bool[size];
        Array.Copy(Bytes, offset, bytes, 0, size);
        Array.Copy(Defined, offset, defined, 0, size);
        return new Value(bytes, defined);
    }

    public void Put(int offset, Value part)
    {
        Array.Copy(part.Bytes, 0, Bytes, offset, part.Size);
        Array.Copy(part.Defined, 0, Defined, offset, part.Size);
    }
}
