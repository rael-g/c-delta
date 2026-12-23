using CDelta.Ir;

namespace CDelta.Projection.Zig;

internal static class ZigPrimitives
{
    private const int ByteBits = 8;
    private const int ShortBits = 16;
    private const int IntBits = 32;
    private const int LongBits = 64;
    private const int PointerBits = -1;

    public static string Name(TypeKind kind) => kind switch
    {
        TypeKind.Void => "void",
        TypeKind.NoReturn => "noreturn",
        TypeKind.Bool => "bool",
        TypeKind.I8 or TypeKind.CSChar => "i8",
        TypeKind.U8 or TypeKind.CChar or TypeKind.CUChar => "u8",
        TypeKind.I16 => "i16",
        TypeKind.U16 => "u16",
        TypeKind.I32 => "i32",
        TypeKind.U32 => "u32",
        TypeKind.I64 => "i64",
        TypeKind.U64 => "u64",
        TypeKind.I128 => "i128",
        TypeKind.U128 => "u128",
        TypeKind.ISize => "isize",
        TypeKind.USize => "usize",
        TypeKind.CShort => "c_short",
        TypeKind.CUShort => "c_ushort",
        TypeKind.CInt => "c_int",
        TypeKind.CUInt => "c_uint",
        TypeKind.CLong => "c_long",
        TypeKind.CULong => "c_ulong",
        TypeKind.CLongLong => "c_longlong",
        TypeKind.CULongLong => "c_ulonglong",
        TypeKind.F16 => "f16",
        TypeKind.F32 => "f32",
        TypeKind.F64 => "f64",
        _ => throw new NotSupportedException("the type " + kind + " has no Zig spelling"),
    };

    public static bool IsSigned(TypeKind kind) => kind is TypeKind.I8 or TypeKind.CSChar or TypeKind.I16 or TypeKind.CShort or TypeKind.I32 or TypeKind.CInt
        or TypeKind.I64 or TypeKind.CLongLong or TypeKind.CLong or TypeKind.ISize or TypeKind.I128;

    public static int Bits(TypeKind kind) => kind switch
    {
        TypeKind.I8 or TypeKind.U8 or TypeKind.CChar or TypeKind.CSChar or TypeKind.CUChar or TypeKind.Bool => ByteBits,
        TypeKind.I16 or TypeKind.U16 or TypeKind.CShort or TypeKind.CUShort => ShortBits,
        TypeKind.I32 or TypeKind.U32 or TypeKind.CInt or TypeKind.CUInt => IntBits,
        TypeKind.I64 or TypeKind.U64 or TypeKind.CLongLong or TypeKind.CULongLong => LongBits,
        _ => PointerBits,
    };
}
