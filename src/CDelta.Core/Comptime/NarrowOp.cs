using CDelta.Ir;

namespace CDelta.Core.Comptime;

internal readonly record struct NarrowOp(BinOp Op, int Width, bool Signed);
