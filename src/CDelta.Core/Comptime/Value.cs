namespace CDelta.Core.Comptime;

internal sealed class Value(byte[] bytes, bool[]? mask)
{
    private bool[]? _mask = mask;

    public byte[] Bytes { get; } = bytes;

    public bool[] Defined => _mask ??= AllDefined(Bytes.Length);

    public int Size => Bytes.Length;

    public static Value Of(byte[] bytes) => new(bytes, null);

    public static Value Zero(int size) => Of(new byte[size]);

    public static Value Undefined(int size) => new(new byte[size], new bool[size]);

    public bool IsFullyDefined() => _mask is null || Array.IndexOf(_mask, false) < 0;

    public Value Part(int offset, int size)
    {
        byte[] part = new byte[size];
        Array.Copy(Bytes, offset, part, 0, size);
        return new Value(part, _mask?.AsSpan(offset, size).ToArray());
    }

    public void Put(int offset, Value part)
    {
        Array.Copy(part.Bytes, 0, Bytes, offset, part.Size);
        if (part._mask is not null)
        {
            Array.Copy(part._mask, 0, Defined, offset, part.Size);
        }
        else
        {
            _mask?.AsSpan(offset, part.Size).Fill(true);
        }
    }

    public void CopyDefinitionTo(bool[] destination, int offset)
    {
        if (_mask is not null)
        {
            Array.Copy(_mask, 0, destination, offset, Size);
        }
        else
        {
            destination.AsSpan(offset, Size).Fill(true);
        }
    }

    private static bool[] AllDefined(int size)
    {
        bool[] all = new bool[size];
        Array.Fill(all, true);
        return all;
    }
}
