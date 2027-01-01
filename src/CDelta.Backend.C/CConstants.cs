using System.Text;
using CDelta.Ir;

namespace CDelta.Backend.C;

internal static class CConstants
{
    private const string EscapedAt = "\\100";
    private const int HalfBits = 64;

    public static string Spell(Module module, CNames names, CEmitState state, ConstId id)
    {
        ConstNode constant = module.Constants[id.Index];
        string type = CTypes.Spell(module, names, constant.Type);
        switch (constant.Kind)
        {
            case ConstKind.Int:
                return Integer(module, constant, type);
            case ConstKind.Float when module.Types[constant.Type.Index].Kind == TypeKind.F16:
                return HalfLiteral(constant, "CD_F16");
            case ConstKind.Float:
                return FloatLiteral(module, constant, type);
            case ConstKind.Bool:
                return constant.Value != 0 ? "true" : "false";
            case ConstKind.Error:
                return "((uint16_t)" + module.ErrorNames[module.Strings[(int)constant.Value]] + ")";
            case ConstKind.Null:
                return module.Types[constant.Type.Index].Kind is TypeKind.Closure or TypeKind.Dyn && !IrTypes.IsThinDyn(module, module.Types[constant.Type.Index])
                    ? "((" + type + "){ 0 })"
                    : "((" + type + ")0)";
            case ConstKind.Bytes:
                if (module.Types[constant.Type.Index].Kind is TypeKind.Slice or TypeKind.Array)
                {
                    return "(" + type + ")" + Initializer(module, names, state, id);
                }

                return "((" + type + ")" + StringLiteral(module.Bytes[constant.Bytes.Index]) + ")";
            case ConstKind.Aggregate:
            case ConstKind.Dyn:
                return "(" + type + ")" + Initializer(module, names, state, id);
            case ConstKind.Function:
                return module.Types[constant.Type.Index].Kind == TypeKind.Closure
                    ? "((" + type + ")" + Initializer(module, names, state, id) + ")"
                    : "((" + type + ")" + FunctionText(module, names, state, new FunctionId((int)constant.Value), constant.Type) + ")";
            case ConstKind.Address:
                return "((" + type + ")((const char*)&" + names.Global(new GlobalId((int)constant.Value)) + " + " + constant.Offset + "))";
            default:
                throw new NotSupportedException("the constant kind " + constant.Kind + " is not supported at this stage");
        }
    }

    private static string FunctionText(Module module, CNames names, CEmitState state, FunctionId function, TypeId target) =>
        module.Types[target.Index].Kind == TypeKind.Fn && CAdapters.Reach(module, names, state, function, target) is { } adapter
            ? adapter
            : names.Function(function);

    public static string Slot(Module module, CNames names, CEmitState state, ConstId id, TypeId target)
    {
        ConstNode constant = module.Constants[id.Index];
        return constant.Kind == ConstKind.Function && module.Types[constant.Type.Index].Kind == TypeKind.Fn
            && module.Types[target.Index].Kind == TypeKind.Fn && CAdapters.Reach(module, names, state, new FunctionId((int)constant.Value), target) is { } adapter
            ? adapter
            : Initializer(module, names, state, id);
    }

    private static bool ImportedArrayField(Module module, StructDecl declaration, int field) =>
        declaration.Origin.Kind == OriginKind.CHeader && module.Types[module.Fields[declaration.Fields.Start + field].Type.Index].Kind == TypeKind.Array;

    private static string FlatArray(Module module, CNames names, CEmitState state, ConstId id)
    {
        ConstNode constant = module.Constants[id.Index];
        if (constant.Kind == ConstKind.Bytes)
        {
            return "{ " + string.Join(", ", module.Bytes[constant.Bytes.Index]) + " }";
        }

        return "{ " + string.Join(", ", module.TypeLists[constant.Items.Index].Select(item => Initializer(module, names, state, new ConstId(item)))) + " }";
    }

    public static string Initializer(Module module, CNames names, CEmitState state, ConstId id)
    {
        ConstNode constant = module.Constants[id.Index];
        TypeNode node = module.Types[constant.Type.Index];
        switch (constant.Kind)
        {
            case ConstKind.Bytes when node.Kind == TypeKind.Array:
                return "{ { " + string.Join(", ", module.Bytes[constant.Bytes.Index]) + " } }";
            case ConstKind.Bytes when node.Kind == TypeKind.Slice:
                byte[] data = module.Bytes[constant.Bytes.Index];
                string element = CTypes.Spell(module, names, new TypeId(node.A));
                return "{ (const " + element + "*)" + StringLiteral(data) + ", " + data.Length + " }";
            case ConstKind.Aggregate:
                int[] items = module.TypeLists[constant.Items.Index];
                var text = new StringBuilder("{ ");
                if (node.Kind == TypeKind.Slice)
                {
                    return "{ .ptr = " + Initializer(module, names, state, new ConstId(items[0])) + ", .len = "
                        + Initializer(module, names, state, new ConstId(items[1])) + " }";
                }

                if (node.Kind == TypeKind.Dyn)
                {
                    return IrTypes.IsThinDyn(module, node) ? "0" : "{ .self = 0, .table = 0 }";
                }

                if (node.Kind == TypeKind.Closure)
                {
                    return "{ .fn = 0, .ctx = 0, .word = 0 }";
                }

                if (node.Kind == TypeKind.Union)
                {
                    return "{ 0 }";
                }

                if (node.Kind == TypeKind.Result)
                {
                    return items.Length == 1
                        ? "0"
                        : "{ .value = " + Initializer(module, names, state, new ConstId(items[0])) + ", .err = "
                            + Initializer(module, names, state, new ConstId(items[1])) + " }";
                }

                if (node.Kind == TypeKind.Optional)
                {
                    return "{ .value = " + Initializer(module, names, state, new ConstId(items[0])) + ", .has = "
                        + Initializer(module, names, state, new ConstId(items[1])) + " }";
                }

                if (node.Kind == TypeKind.Array)
                {
                    text.Append("{ ");
                    for (int i = 0; i < items.Length; i++)
                    {
                        text.Append(i > 0 ? ", " : string.Empty).Append(Slot(module, names, state, new ConstId(items[i]), new TypeId(node.A)));
                    }

                    text.Append(" }");
                }
                else
                {
                    StructDecl declaration = module.Structs[node.A];
                    string[] fieldNames = CStructWriter.FieldNames(module, declaration);
                    bool first = true;
                    for (int i = 0; i < items.Length; i++)
                    {
                        if (module.Types[module.Fields[declaration.Fields.Start + i].Type.Index].Kind == TypeKind.Void)
                        {
                            continue;
                        }

                        string value = ImportedArrayField(module, declaration, i) ? FlatArray(module, names, state, new ConstId(items[i]))
                            : Slot(module, names, state, new ConstId(items[i]), module.Fields[declaration.Fields.Start + i].Type);
                        text.Append(first ? string.Empty : ", ").Append('.').Append(fieldNames[i]).Append(" = ")
                            .Append(value);
                        first = false;
                    }

                    if (first)
                    {
                        text.Append('0');
                    }
                }

                return text.Append(" }").ToString();
            case ConstKind.Float when node.Kind == TypeKind.F16:
                return HalfLiteral(constant, "CD_F16_INIT");
            case ConstKind.Int when IsEmulatedWide(module, constant):
                return "{ " + Low(constant.Value) + "ULL, " + High(constant.Value) + "ULL }";
            case ConstKind.Dyn:
                var self = new ConstId(module.TypeLists[constant.Items.Index][0]);
                return "{ .self = (void*)" + Spell(module, names, state, self) + ", .table = " + CBackend.TableName((int)constant.Value) + " }";
            case ConstKind.Function when node.Kind == TypeKind.Closure:
                return "{ .fn = (cd_fn)" + names.Function(new FunctionId((int)constant.Value)) + ", .ctx = 0, .word = 0 }";
            case ConstKind.Null:
                return node.Kind is TypeKind.Slice or TypeKind.Closure or TypeKind.Dyn && !IrTypes.IsThinDyn(module, node) ? "{ 0 }" : "0";
            default:
                return Spell(module, names, state, id);
        }
    }

    public static string Quote(string text) => StringLiteral(System.Text.Encoding.UTF8.GetBytes(text));

    public static string StringLiteral(byte[] data)
    {
        var text = new StringBuilder("\"");
        for (int i = 0; i < data.Length; i++)
        {
            byte b = data[i];
            switch (b)
            {
                case (byte)'@' when i + 1 < data.Length && data[i + 1] == (byte)'@':
                    text.Append(EscapedAt);
                    break;
                case (byte)'"':
                    text.Append("\\\"");
                    break;
                case (byte)'\\':
                    text.Append("\\\\");
                    break;
                case (byte)'?':
                    text.Append("\\?");
                    break;
                case >= 0x20 and < 0x7F:
                    text.Append((char)b);
                    break;
                default:
                    text.Append('\\').Append(Convert.ToString(b, 8).PadLeft(3, '0'));
                    break;
            }
        }

        return text.Append('"').ToString();
    }

    private static string FloatLiteral(Module module, ConstNode constant, string type)
    {
        bool single = module.Types[constant.Type.Index].Kind == TypeKind.F32;
        double value = single ? BitConverter.UInt32BitsToSingle((uint)constant.Value) : BitConverter.UInt64BitsToDouble((ulong)constant.Value);
        string suffix = single ? "f" : string.Empty;
        if (double.IsNaN(value))
        {
            return "((" + type + ")__builtin_nan" + suffix + "(\"\"))";
        }

        if (double.IsInfinity(value))
        {
            return "((" + type + ")" + (value < 0 ? "-" : string.Empty) + "__builtin_inf" + suffix + "())";
        }

        string text = single
            ? ((float)value).ToString("R", System.Globalization.CultureInfo.InvariantCulture)
            : value.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
        if (!text.Contains('.') && !text.Contains('E') && !text.Contains('e'))
        {
            text += ".0";
        }

        return "((" + type + ")(" + text + suffix + "))";
    }

    private static string HalfLiteral(ConstNode constant, string macro)
    {
        ushort bits = (ushort)constant.Value;
        float value = (float)BitConverter.UInt16BitsToHalf(bits);
        string text;
        if (float.IsNaN(value) || float.IsInfinity(value))
        {
            string sign = float.IsNegative(value) ? "-" : string.Empty;
            text = sign + (float.IsNaN(value) ? "__builtin_nanf(\"\")" : "__builtin_inff()");
        }
        else
        {
            text = value.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
            text += text.Contains('.') || text.Contains('E') ? "f" : ".0f";
        }

        return macro + "(" + text + ", " + bits + "u)";
    }

    public static string EnumLiteral(Module module, EnumDecl declaration, Int128 value, string type) =>
        Integer(module, new ConstNode(ConstKind.Int, declaration.Underlying, value, BytesId.None, TypeListId.None), type);

    private static bool IsEmulatedWide(Module module, ConstNode constant) =>
        module.Target is { NativeInt128: false } && IrTypes.ScalarKind(module, constant.Type) is TypeKind.I128 or TypeKind.U128;

    private static ulong Low(Int128 value) => (ulong)(value & ulong.MaxValue);

    private static ulong High(Int128 value) => (ulong)((value >> HalfBits) & ulong.MaxValue);

    private static string Integer(Module module, ConstNode constant, string type)
    {
        TypeKind kind = IrTypes.ScalarKind(module, constant.Type);
        Int128 value = constant.Value;
        if (kind is TypeKind.I128 or TypeKind.U128)
        {
            if (IsEmulatedWide(module, constant))
            {
                return "((" + type + "){ " + Low(value) + "ULL, " + High(value) + "ULL })";
            }

            ulong low = Low(value);
            ulong high = High(value);
            string unsignedType = CTypes.Unsigned(kind);
            return "((" + type + ")(((" + unsignedType + ")" + high + "ULL << " + HalfBits + ") | " + low + "ULL))";
        }

        bool signed = IrTypes.IsSigned(kind, null);
        if (signed && value < 0)
        {
            Int128 magnitude = -value;
            if (magnitude <= int.MaxValue)
            {
                return "((" + type + ")(-" + Literal(magnitude, true) + "))";
            }

            return "((" + type + ")(-" + Literal(magnitude - 1, true) + " - 1))";
        }

        return "((" + type + ")" + Literal(value, signed) + ")";
    }

    private static string Literal(Int128 value, bool signed)
    {
        if (signed)
        {
            return value + (value > int.MaxValue ? "LL" : string.Empty);
        }

        return value + (value > uint.MaxValue ? "ULL" : "u");
    }
}
