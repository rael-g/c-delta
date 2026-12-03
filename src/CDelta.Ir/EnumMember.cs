namespace CDelta.Ir;

public readonly record struct EnumMember(StringId Name, Int128 Value, IdRange Attributes = default);
