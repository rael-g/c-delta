namespace CDelta.Ir;

public readonly record struct AttributeNode(StringId Name, TypeId Type, IdRange Args);
