namespace Std;

internal unsafe struct CaseTable
{
    public CasePair* Pairs;
    public int Length;

    public readonly int Map(int scalar)
    {
        int low = 0;
        int high = Length - 1;
        while (low <= high)
        {
            int middle = (low + high) >> 1;
            int from = Pairs[middle].From;
            if (from == scalar)
            {
                return Pairs[middle].To;
            }

            if (from < scalar)
            {
                low = middle + 1;
            }
            else
            {
                high = middle - 1;
            }
        }

        return scalar;
    }
}

static unsafe class CaseTableTests
{
    [Test]
    static Result MapFindsPairsByBinarySearchAndLeavesOtherScalarsAlone()
    {
        CasePair* pairs = stackalloc CasePair[] { new CasePair { From = 10, To = 110 }, new CasePair { From = 20, To = 120 }, new CasePair { From = 30, To = 130 } };
        var table = new CaseTable { Pairs = pairs, Length = 3 };
        Assert.Equal(110, table.Map(10)).Try();
        Assert.Equal(120, table.Map(20)).Try();
        Assert.Equal(130, table.Map(30)).Try();
        Assert.Equal(5, table.Map(5)).Try();
        Assert.Equal(25, table.Map(25)).Try();
        Assert.Equal(99, table.Map(99)).Try();
        var empty = new CaseTable { Pairs = pairs, Length = 0 };
        return Assert.Equal(10, empty.Map(10));
    }

    [Test]
    static Result TheUnicodeTablesMapLettersAndSkipTheTurkishI()
    {
        CasePairs mappings = CaseTables.Mappings;
        Assert.Equal('A', mappings.Upper.Map('a')).Try();
        Assert.Equal('a', mappings.Lower.Map('A')).Try();
        Assert.Equal(0xC9, mappings.Upper.Map(0xE9)).Try();
        Assert.Equal(0x411, mappings.Upper.Map(0x431)).Try();
        Assert.Equal('1', mappings.Upper.Map('1')).Try();
        Assert.Equal(0x131, mappings.Upper.Map(0x131)).Try();
        return Assert.Equal(0x130, mappings.Lower.Map(0x130));
    }
}
