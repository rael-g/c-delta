namespace CDelta.Ir;

public static class IrBinaryFormat
{
    public const uint Version = 1;

    public static ReadOnlySpan<byte> Magic => "CDIR"u8;
}
