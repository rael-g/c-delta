namespace Std;

internal unsafe struct CaseTable
{
    public CasePair* Pairs;
    public int Length;

    public int Map(int scalar)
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
