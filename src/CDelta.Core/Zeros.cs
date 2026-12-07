using CDelta.Ir;

namespace CDelta.Core;

internal static class Zeros
{
    public static ConstId Of(Module module, TypeId type)
    {
        var builder = new ModuleBuilder(module);
        TypeNode node = module.Types[type.Index];
        switch (node.Kind)
        {
            case TypeKind.Bool:
                return builder.BoolConstant(type, false);
            case TypeKind.F16 or TypeKind.F32 or TypeKind.F64:
                return builder.FloatConstant(type, 0);
            case TypeKind.Ptr:
                return builder.NullConstant(type);
            case TypeKind.Slice:
                TypeId elementPointer = builder.Pointer(new TypeId(node.A), TypeFlags.Nullable | TypeFlags.Many | (node.Flags & TypeFlags.Const));
                return builder.AggregateConstant(type, [builder.NullConstant(elementPointer), builder.IntConstant(builder.Primitive(TypeKind.I32), 0)]);
            case TypeKind.Array:
                var elements = new List<ConstId>();
                for (int i = 0; i < node.B; i++)
                {
                    elements.Add(Of(module, new TypeId(node.A)));
                }

                return builder.AggregateConstant(type, elements);
            case TypeKind.Struct:
                StructDecl declaration = module.Structs[node.A];
                var fields = new List<ConstId>();
                for (int i = 0; i < declaration.Fields.Count; i++)
                {
                    fields.Add(Of(module, IrSubstitution.FieldType(module, node, i)));
                }

                return builder.AggregateConstant(type, fields);
            case TypeKind.Optional:
                return builder.AggregateConstant(type, [Of(module, new TypeId(node.A)), builder.BoolConstant(builder.Primitive(TypeKind.Bool), false)]);
            case TypeKind.Result:
                return module.Types[node.A].Kind == TypeKind.Void
                    ? builder.AggregateConstant(type, [builder.IntConstant(new TypeId(node.B), 0)])
                    : builder.AggregateConstant(type, [Of(module, new TypeId(node.A)), builder.IntConstant(new TypeId(node.B), 0)]);
            case TypeKind.Dyn when IrTypes.IsThinDyn(module, node):
                return builder.NullConstant(type);
            case TypeKind.Closure or TypeKind.Dyn:
                TypeId word = builder.Pointer(builder.Primitive(TypeKind.Void), TypeFlags.Nullable | TypeFlags.Many);
                return builder.AggregateConstant(type, [builder.NullConstant(word), builder.NullConstant(word)]);
            case TypeKind.Union:
                return builder.AggregateConstant(type, []);
            case TypeKind.Void or TypeKind.NoReturn:
                return builder.UndefConstant(type);
            default:
                return builder.IntConstant(type, 0);
        }
    }
}
