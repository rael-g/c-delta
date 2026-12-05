using System;
using System.Numerics;

namespace Std;

public static partial class Text
{
    extension<T>(T) where T : INumber<T>
    {
        [CompileErrorAtCaller]
        public static Result<T, TextError> Parse(string s)
        {
            if (TypeInfo.Of<T>().Kind == TypeKind.Int)
            {
                if (TypeInfo.Of<T>().Signed)
                {
                    if (TypeInfo.Of<T>().Size == 1) return Numbers.IntegerAs<sbyte, T>(s);
                    if (TypeInfo.Of<T>().Size == 2) return Numbers.IntegerAs<short, T>(s);
                    if (TypeInfo.Of<T>().Size == 4) return Numbers.IntegerAs<int, T>(s);
                    if (TypeInfo.Of<T>().Size == 8) return Numbers.IntegerAs<long, T>(s);
                    return Numbers.IntegerAs<Int128, T>(s);
                }

                if (TypeInfo.Of<T>().Size == 1) return Numbers.IntegerAs<byte, T>(s);
                if (TypeInfo.Of<T>().Size == 2) return Numbers.IntegerAs<ushort, T>(s);
                if (TypeInfo.Of<T>().Size == 4) return Numbers.IntegerAs<uint, T>(s);
                if (TypeInfo.Of<T>().Size == 8) return Numbers.IntegerAs<ulong, T>(s);
                return Numbers.IntegerAs<UInt128, T>(s);
            }
            else if (TypeInfo.Of<T>() == TypeInfo.Of<float>())
            {
                return Numbers.Single<T>(s);
            }
            else if (TypeInfo.Of<T>() == TypeInfo.Of<double>())
            {
                return Numbers.Double<T>(s);
            }
            else
            {
                Intrinsics.CompileError("Parse takes an integer or float type"u8);
                return default;
            }
        }
    }

    extension(bool)
    {
        public static Result<bool, TextError> Parse(string value) => Numbers.Boolean(value);
    }
}
