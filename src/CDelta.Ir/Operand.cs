namespace CDelta.Ir;

public readonly record struct Operand(OperandKind Kind, int A, int B = 0);
