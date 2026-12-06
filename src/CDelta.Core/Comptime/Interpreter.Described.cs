using CDelta.Ir;

namespace CDelta.Core.Comptime;

internal sealed partial class Interpreter
{
    private Value DescribedHandle(int type) => _memory.TypeHandle(Described(new TypeId(type)).Index);

    private TypeId Described(TypeId type)
    {
        if (type.IsNone)
        {
            return type;
        }

        TypeNode node = _module.Types[type.Index];
        var builder = new ModuleBuilder(_module);
        switch (node.Kind)
        {
            case TypeKind.Ptr:
                return builder.Pointer(Described(new TypeId(node.A)), node.Flags.HasFlag(TypeFlags.Many) ? TypeFlags.Nullable | TypeFlags.Many : node.Flags);
            case TypeKind.Array:
                return builder.ArrayOf(Described(new TypeId(node.A)), node.B);
            case TypeKind.Fn:
                SigNode sig = _module.Sigs[node.A];
                var parameters = _module.TypeLists[sig.Params.Index]
                    .Select(encoded => SigParam.Decode(encoded))
                    .Select(parameter => new SigParam(Described(parameter.Type), parameter.Mode))
                    .ToList();
                return builder.FunctionPointer(builder.Signature(sig.Conv, parameters, Described(sig.Return), sig.Variadic, sig.ReturnMode));
            default:
                return StubKind(node.Kind) is { } stub ? builder.Primitive(stub) : type;
        }
    }

    private static TypeKind? StubKind(TypeKind kind) => kind switch
    {
        TypeKind.CSChar => TypeKind.I8,
        TypeKind.CChar or TypeKind.CUChar => TypeKind.U8,
        TypeKind.CShort => TypeKind.I16,
        TypeKind.CUShort => TypeKind.U16,
        TypeKind.CInt => TypeKind.I32,
        TypeKind.CUInt => TypeKind.U32,
        TypeKind.CLongLong => TypeKind.I64,
        TypeKind.CULongLong => TypeKind.U64,
        _ => null,
    };
}
