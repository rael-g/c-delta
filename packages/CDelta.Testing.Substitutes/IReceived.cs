namespace CDelta.Testing.Substitutes;

/// <summary>What <c>SameAs</c> reads of the checks of another slot.</summary>
public interface IReceived
{
    /// <summary>The name of the slot.</summary>
    ReadOnlySpan<byte> Slot();

    /// <summary>The counters of the slot.</summary>
    CallLog Counts();
}
