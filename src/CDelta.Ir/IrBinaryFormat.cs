namespace CDelta.Ir;

public static class IrBinaryFormat
{
    public const uint Version = 2;

    public static ReadOnlySpan<byte> Magic => "CDIR"u8;
}
