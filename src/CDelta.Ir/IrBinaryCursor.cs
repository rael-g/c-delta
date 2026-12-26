using System.Buffers.Binary;
using System.Text;
using System.Text.Unicode;

namespace CDelta.Ir;

internal ref struct IrBinaryCursor(ReadOnlySpan<byte> data)
{
    private const int Int32Size = 4;
    private const int Int128Size = 16;

    private readonly ReadOnlySpan<byte> _data = data;
    private int _position;

    public bool Failed { get; private set; }

    public readonly bool Complete => !Failed && _position == _data.Length;

    public void Fail() => Failed = true;

    public ReadOnlySpan<byte> Take(int length)
    {
        if (Failed || length < 0 || length > _data.Length - _position)
        {
            Fail();
            return [];
        }

        ReadOnlySpan<byte> taken = _data.Slice(_position, length);
        _position += length;
        return taken;
    }

    public int Int()
    {
        ReadOnlySpan<byte> bytes = Take(Int32Size);
        return Failed ? 0 : BinaryPrimitives.ReadInt32LittleEndian(bytes);
    }

    public Int128 Wide()
    {
        ReadOnlySpan<byte> bytes = Take(Int128Size);
        return Failed ? 0 : BinaryPrimitives.ReadInt128LittleEndian(bytes);
    }

    public byte Byte()
    {
        ReadOnlySpan<byte> bytes = Take(1);
        return Failed ? (byte)0 : bytes[0];
    }

    public bool Bool()
    {
        ReadOnlySpan<byte> bytes = Take(1);
        if (!Failed && bytes[0] > 1)
        {
            Fail();
        }

        return !Failed && bytes[0] == 1;
    }

    public int Count()
    {
        int count = Int();
        if (count < 0 || count > _data.Length - _position)
        {
            Fail();
        }

        return Failed ? 0 : count;
    }

    public string Text()
    {
        ReadOnlySpan<byte> bytes = Take(Int());
        if (!Utf8.IsValid(bytes))
        {
            Fail();
        }

        return Failed ? string.Empty : Encoding.UTF8.GetString(bytes);
    }

    public string[] Texts()
    {
        string[] values = new string[Count()];
        for (int i = 0; i < values.Length; i++)
        {
            values[i] = Text();
        }

        return values;
    }

    public StringId StringId() => new(Int());

    public TypeId TypeId() => new(Int());

    public IdRange Range() => new(Int(), Int());

    public SourceSpan Span() => new(new SourceId(Int()), Int(), Int());

    public Origin Origin() => new((OriginKind)Int(), StringId(), Int(), StringId(), StringId());

    public StringId? OptionalStringId() => Bool() ? StringId() : null;

    public TypeId? OptionalTypeId() => Bool() ? TypeId() : null;

    public FunctionId? OptionalFunctionId() => Bool() ? new FunctionId(Int()) : null;
}
