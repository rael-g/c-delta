using CDelta;
using System;
using System.Runtime.CompilerServices;

[Union]
interface IShape;

[Flags]
enum Access { Read = 1, Write = 2 }

enum Plain { One }

[InlineArray(3)]
struct Triple
{
    public int _element;
}

unsafe struct Buffer
{
    public fixed byte Data[5];
}

static unsafe class P
{
    struct Circled : IShape
    {
        public int Radius;
    }

    struct Squared : IShape
    {
        public long Side;
    }

    static int Read([Comptime] TypeInfo type, byte* value)
    {
        if (type.Kind == TypeKind.Optional)
        {
            var present = Comptime(() => type.Fields[1].Offset);
            return *(bool*)(value + present) ? Read(type.Element(), value + Comptime(() => type.Fields[0].Offset)) : -1;
        }
        else if (type.Kind == TypeKind.Union)
        {
            int tag = *(byte*)(value + Comptime(() => type.Fields[0].Offset));
            int found = -2;
            foreach (var field in type.Fields)
            {
                if (field.Name[0] == (byte)'S' && tag == 1)
                {
                    found = (int)*(long*)(value + field.Offset);
                }
            }

            return found;
        }
        else if (type.Kind == TypeKind.Array)
        {
            int total = 0;
            for (int i = 0; i < type.Length; i++)
            {
                total += Read(type.Element(), value + i * Comptime(() => type.Element().Size));
            }

            return total;
        }
        else if (type.Kind == TypeKind.Int)
        {
            return type.Size == 1 ? *value : *(int*)value;
        }

        return -3;
    }

    static int Read<T>(T value)
    {
        fixed (byte* start = &Unsafe.As<T, byte>(ref value))
        {
            return Read(TypeInfo.Of<T>(), start);
        }
    }

    static bool Flagged<T>() => Comptime(() => TypeInfo.Of<T>().Flags);

    static int Main()
    {
        if (!Flagged<Access>() || Flagged<Plain>()) return 1;
        int? some = 7;
        int? none = null;
        if (Read(some) != 7 || Read(none) != -1) return 2;
        IShape shape = new Squared { Side = 9 };
        if (Read(shape) != 9) return 3;
        Triple triple = default;
        triple[0] = 1;
        triple[2] = 4;
        if (Read(triple) != 5) return 4;
        if (Comptime(() => TypeInfo.Of<Triple>().Fields.Length) != 0) return 5;
        if (Comptime(() => TypeInfo.Of<Buffer>().Fields[0].Type.Length) != 5) return 6;
        if (Comptime(() => TypeInfo.Of<IShape>().Members[1].Value) != 1) return 7;
        return 0;
    }
}
