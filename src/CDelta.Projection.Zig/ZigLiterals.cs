using System.Globalization;
using System.Text;

namespace CDelta.Projection.Zig;

internal static class ZigLiterals
{
    private const char FirstPrintable = ' ';
    private const char Delete = '\u007f';

    public static string IntegerType(string cType, Int128 value) => cType switch
    {
        "int" => "c_int",
        "unsigned int" => "c_uint",
        "long" => "c_long",
        "unsigned long" => "c_ulong",
        "long long" => "c_longlong",
        "unsigned long long" => "c_ulonglong",
        "short" => "c_short",
        "unsigned short" => "c_ushort",
        "unsigned char" => "u8",
        "signed char" => "i8",
        _ => value > int.MaxValue || value < int.MinValue ? (value < 0 ? "i64" : "u64") : "c_int",
    };

    public static string Float(double value, string type)
    {
        if (double.IsNaN(value))
        {
            return "@as(" + type + ", @import(\"std\").math.nan(" + type + "))";
        }

        if (double.IsInfinity(value))
        {
            return (value < 0 ? "-" : string.Empty) + "@import(\"std\").math.inf(" + type + ")";
        }

        string text = (type == "f32" ? ((float)value).ToString("R", CultureInfo.InvariantCulture) : value.ToString("R", CultureInfo.InvariantCulture))
            .Replace('E', 'e');
        return text.Contains('.', StringComparison.Ordinal) || text.Contains('e', StringComparison.Ordinal) ? text : text + ".0";
    }

    public static string Text(string value)
    {
        var quoted = new StringBuilder("\"");
        foreach (char c in value)
        {
            quoted.Append(c switch
            {
                '"' => "\\\"",
                '\\' => "\\\\",
                '\n' => "\\n",
                '\r' => "\\r",
                '\t' => "\\t",
                _ when c < FirstPrintable || c == Delete => "\\x" + ((int)c).ToString("x2", CultureInfo.InvariantCulture),
                _ => c.ToString(),
            });
        }

        return quoted.Append('"').ToString();
    }
}
