namespace CDelta.Projection;

public sealed class TableShape
{
    public required string Key { get; init; }

    public required TableForm Form { get; init; }

    public required string SizeField { get; init; }

    public string ContextField { get; init; } = string.Empty;

    public List<SlotShape> Slots { get; } = [];

    /// <summary>The context of a struct of callbacks is kept past the call that hands it to C.</summary>
    public bool KeptPastCall { get; init; }

    /// <summary>The sequences of a struct of callbacks whose elements receive its context.</summary>
    public List<ElementList> Elements { get; } = [];

    public List<Refusal> Refused { get; } = [];

    public bool Implementable => Refused.Count == 0 && Slots.TrueForAll(slot => slot.ReverseRefusal.Length == 0 || slot.LeftNull);

    public required string Name { get; init; }

    public string InterfaceName => "I" + Name;

    public string BridgeName => Name + "Bridge";

    public string SlotsName => Name + "Slots";

    public string TablesName => Name + "Tables";
}
