namespace Std;

internal struct Specifier
{
    private const int DecimalBase = 10;
    private const int MostDigits = 999;

    public byte Letter;
    public int Precision;
    public bool Precise;

    [CompileErrorAtCaller]
    public static Specifier ForInteger(ReadOnlySpan<byte> format)
    {
        Specifier parsed = Parse(format);
        if (parsed.Letter != 0 && parsed.Letter != (byte)'D' && parsed.Letter != (byte)'X' && parsed.Letter != (byte)'x' && parsed.Letter != (byte)'B')
        {
            Refuse();
        }

        return parsed;
    }

    [CompileErrorAtCaller]
    public static Specifier ForFloat(ReadOnlySpan<byte> format)
    {
        Specifier parsed = Parse(format);
        if (parsed.Letter != 0 && parsed.Letter != (byte)'F' && parsed.Letter != (byte)'E' && parsed.Letter != (byte)'e')
        {
            Refuse();
        }

        return parsed;
    }

    [CompileErrorAtCaller]
    public static bool ForEnum(ReadOnlySpan<byte> format)
    {
        if (format.Length == 0)
        {
            return false;
        }

        if (format.Length != 1 || format[0] != (byte)'D')
        {
            Refuse();
        }

        return true;
    }

    [CompileErrorAtCaller]
    public static bool Absent(ReadOnlySpan<byte> format)
    {
        if (format.Length != 0)
        {
            Refuse();
        }

        return true;
    }

    [CompileErrorAtCaller]
    public static void Refuse() => CompileError("the format specifier does not apply to this value"u8);

    [CompileErrorAtCaller]
    private static Specifier Parse(ReadOnlySpan<byte> format)
    {
        Specifier parsed = default;
        if (format.Length == 0)
        {
            return parsed;
        }

        parsed.Letter = format[0];
        parsed.Precise = format.Length > 1;
        for (int i = 1; i < format.Length; i++)
        {
            if (format[i] < (byte)'0' || format[i] > (byte)'9' || parsed.Precision > MostDigits)
            {
                Refuse();
            }

            parsed.Precision = parsed.Precision * DecimalBase + (format[i] - (byte)'0');
        }

        return parsed;
    }
}
