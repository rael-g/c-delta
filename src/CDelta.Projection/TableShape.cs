namespace CDelta.Projection;

public sealed class TableShape
{
    public required string Key { get; init; }

    public required TableForm Form { get; init; }

    public required string SizeField { get; init; }

    public string ContextField { get; init; } = string.Empty;

    public List<SlotShape> Slots { get; } = [];

    public List<SlotShape> Releases { get; } = [];

    public List<Refusal> Refused { get; } = [];

    public bool Implementable => Refused.Count == 0 && Releases.Count == 0 && Slots.TrueForAll(slot => slot.ReverseRefusal.Length == 0);

    public required string Name { get; init; }

    public string InterfaceName => "I" + Name;

    public string BridgeName => Name + "Bridge";

    public string SlotsName => Name + "Slots";

    public string TablesName => Name + "Tables";
}
