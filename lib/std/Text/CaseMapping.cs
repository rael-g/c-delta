using System.Text;

namespace Std;

internal static unsafe class CaseMapping
{
    private const int LongestEncoding = 4;

    public static bool EqualsUpper(string left, string right)
    {
        var others = right.EnumerateRunes();
        foreach (Rune rune in left.EnumerateRunes())
        {
            if (!others.MoveNext() || CaseTables.Mappings.Upper.Map(rune.Value) != CaseTables.Mappings.Upper.Map(others.Current.Value))
            {
                return false;
            }
        }

        return !others.MoveNext();
    }

    public static Result<string, AllocError> Map(IAllocator allocator, string value, CaseTable table)
    {
        byte* encoded = stackalloc byte[LongestEncoding];
        int length = 0;
        foreach (Rune rune in value.EnumerateRunes())
        {
            length = checked(length + Utf8.Encode(table.Map(rune.Value), encoded));
        }

        if (!Mem.AllocSpan<byte>(allocator, length).TryGet(out Span<byte> text, out AllocError error))
        {
            return error;
        }

        int at = 0;
        foreach (Rune rune in value.EnumerateRunes())
        {
            int count = Utf8.Encode(table.Map(rune.Value), encoded);
            Mem.Copy(new ReadOnlySpan<byte>(encoded, count), text.Slice(at, count));
            at += count;
        }

        return Utf8.Trusted(text);
    }
}
