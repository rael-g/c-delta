namespace Std;

internal static unsafe class CaseTables
{
    private const int UppercaseField = 12;
    private const int LowercaseField = 13;
    private const int CapitalDottedI = 0x130;
    private const int SmallDotlessI = 0x131;
    private const int BuildQuota = 20_000_000;
    private const int HexBase = 16;
    private const int LetterDigitValue = 10;

    public static readonly CasePairs Mappings = Build();

    [ComptimeQuota(BuildQuota)]
    private static CasePairs Build()
    {
        ReadOnlySpan<byte> data = Embed("../Unicode/UnicodeData.txt");
        var upper = new List<CasePair>(Builtin.ComptimeAllocator);
        var lower = new List<CasePair>(Builtin.ComptimeAllocator);
        int field = 0;
        int code = 0;
        int toUpper = 0;
        int toLower = 0;
        for (int i = 0; i < data.Length; i++)
        {
            byte next = data[i];
            if (next == (byte)';')
            {
                field++;
            }
            else if (next == (byte)'\n')
            {
                if (code != CapitalDottedI && code != SmallDotlessI)
                {
                    if (toUpper != 0) upper.Add(new CasePair { From = code, To = toUpper });
                    if (toLower != 0) lower.Add(new CasePair { From = code, To = toLower });
                }

                field = 0;
                code = 0;
                toUpper = 0;
                toLower = 0;
            }
            else if (field == 0)
            {
                code = code * HexBase + Digit(next);
            }
            else if (field == UppercaseField)
            {
                toUpper = toUpper * HexBase + Digit(next);
            }
            else if (field == LowercaseField)
            {
                toLower = toLower * HexBase + Digit(next);
            }
        }

        return new CasePairs { Upper = Table(upper.AsSpan()), Lower = Table(lower.AsSpan()) };
    }

    private static CaseTable Table(ReadOnlySpan<CasePair> found)
    {
        Mem.Dupe<CasePair>(Builtin.ComptimeAllocator, found).TryGet(out Span<CasePair> exact, out _);
        fixed (CasePair* start = exact)
        {
            return new CaseTable { Pairs = start, Length = exact.Length };
        }
    }

    private static int Digit(byte value) => value <= (byte)'9' ? value - '0' : value - 'A' + LetterDigitValue;
}
