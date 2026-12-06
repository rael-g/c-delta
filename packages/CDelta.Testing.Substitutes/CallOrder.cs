namespace CDelta.Testing.Substitutes;

/// <summary>The calls of one slot in the order of the numbers all substitutes share, as <c>InOrder</c> reads them.</summary>
public struct CallOrder
{
    /// <summary>The name of the slot.</summary>
    public ReadOnlySpan<byte> Name;

    /// <summary>How many calls the slot received.</summary>
    public int Count;

    /// <summary>The number of the first call.</summary>
    public long First;

    /// <summary>The number of the latest call.</summary>
    public long Last;

    /// <summary>Describes the calls of the slot <c>name</c>.</summary>
    public CallOrder(ReadOnlySpan<byte> name, int count, long first, long last)
    {
        Name = name;
        Count = count;
        First = first;
        Last = last;
    }
}
