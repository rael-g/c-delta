namespace CDelta.Projection;

public readonly record struct OwnerInfo(string Key, bool Opaque, string Release, bool ValueOwner, string ValueField, string SlotTable = "");
