[Import("descriptors.h", IncludeDirs = ["headers"], Only = ["ds_", "DS_"])]
static unsafe partial class D { }

static unsafe class Program
{
    static int Main()
    {
        ReadOnlySpan<D.ds_entry> entries = D.ds_entries;
        int total = 0;
        foreach (D.ds_entry entry in entries)
        {
            total += entry.id;
        }

        int primes = 0;
        for (int i = 0; i < D.ds_primes.Length; i++)
        {
            primes += D.ds_primes[i];
        }

        return (ulong)entries.Length == D.DS_ENTRY_COUNT && total == 21 && primes == 17 && D.ds_entries[1].weight == 1.5f ? 0 : 1;
    }
}
