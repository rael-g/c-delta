using CDelta.Ir;

namespace CDelta.Core.Comptime;

internal sealed class ComptimeResultCodec(Module module)
{
    private readonly ModuleBuilder _builder = new(module);
    private string _heapKeyPrefix = string.Empty;

    public byte[]? Encode(ConstId result, int firstNewGlobal, string heapKeyPrefix)
    {
        _heapKeyPrefix = heapKeyPrefix;
        var created = new List<GlobalId>();
        Number(result, firstNewGlobal, created);
        var body = new List<byte>();
        if (!WriteConstant(body, result, firstNewGlobal, created))
        {
            return null;
        }

        var initializers = new List<byte>();
        for (int i = 0; i < created.Count; i++)
        {
            GlobalDecl global = module.Globals[created[i].Index];
            if (!WriteConstant(initializers, global.Initializer, firstNewGlobal, created))
            {
                return null;
            }
        }

        var output = new List<byte>();
        IrBinaryWriter.Int(output, created.Count);
        foreach (GlobalId id in created)
        {
            GlobalDecl global = module.Globals[id.Index];
            if (!WriteType(output, global.Type))
            {
                return null;
            }

            IrBinaryWriter.Int(output, global.Alignment);
        }

        output.AddRange(initializers);
        output.AddRange(body);
        return [.. output];
    }

    public ConstId? Decode(byte[] payload, string heapKeyPrefix)
    {
        var cursor = new IrBinaryCursor(payload);
        var created = new GlobalId[cursor.Count()];
        for (int i = 0; i < created.Length; i++)
        {
            if (ReadType(ref cursor) is not { } type)
            {
                return null;
            }

            int alignment = cursor.Int();
            string key = heapKeyPrefix + module.Globals.Count;
            created[i] = _builder.DeclareGlobal(key, key, SourceSpan.None, Origin.Synthetic, type, true, false, _builder.UndefConstant(type), LinkageKind.Internal, null);
            module.Globals[created[i].Index] = module.Globals[created[i].Index] with { Alignment = alignment };
        }

        foreach (GlobalId id in created)
        {
            if (ReadConstant(ref cursor, created) is not { } initializer)
            {
                return null;
            }

            module.Globals[id.Index] = module.Globals[id.Index] with { Initializer = initializer };
        }

        ConstId? result = ReadConstant(ref cursor, created);
        return cursor.Complete ? result : null;
    }

    private void Number(ConstId id, int firstNewGlobal, List<GlobalId> created)
    {
        ConstNode node = module.Constants[id.Index];
        if (node.Kind == ConstKind.Aggregate)
        {
            foreach (int item in module.TypeLists[node.Items.Index])
            {
                Number(new ConstId(item), firstNewGlobal, created);
            }
        }
        else if (node.Kind == ConstKind.Address && (int)node.Value >= firstNewGlobal)
        {
            var global = new GlobalId((int)node.Value);
            if (!created.Contains(global))
            {
                created.Add(global);
                Number(module.Globals[global.Index].Initializer, firstNewGlobal, created);
            }
        }
    }

    private bool WriteConstant(List<byte> output, ConstId id, int firstNewGlobal, List<GlobalId> created)
    {
        ConstNode node = module.Constants[id.Index];
        IrBinaryWriter.Int(output, (int)node.Kind);
        if (!WriteType(output, node.Type))
        {
            return false;
        }

        switch (node.Kind)
        {
            case ConstKind.Int or ConstKind.Float or ConstKind.Bool:
                IrBinaryWriter.Wide(output, node.Value);
                return true;
            case ConstKind.Null or ConstKind.Undef:
                return true;
            case ConstKind.Bytes:
                byte[] data = module.Bytes[node.Bytes.Index];
                IrBinaryWriter.Int(output, data.Length);
                output.AddRange(data);
                return true;
            case ConstKind.Error:
                IrBinaryWriter.Text(output, module.Strings[(int)node.Value]);
                return true;
            case ConstKind.Function:
                IrBinaryWriter.Text(output, module.Text(module.Functions[(int)node.Value].Key));
                return true;
            case ConstKind.Address:
                var global = new GlobalId((int)node.Value);
                bool isNew = global.Index >= firstNewGlobal;
                IrBinaryWriter.Bool(output, isNew);
                IrBinaryWriter.Int(output, node.Offset);
                if (!isNew)
                {
                    string key = module.Text(module.Globals[global.Index].Key);
                    IrBinaryWriter.Text(output, key);
                    return !key.StartsWith(_heapKeyPrefix, StringComparison.Ordinal);
                }

                IrBinaryWriter.Int(output, created.IndexOf(global));
                return true;
            case ConstKind.Aggregate:
                int[] items = module.TypeLists[node.Items.Index];
                IrBinaryWriter.Int(output, items.Length);
                return items.All(item => WriteConstant(output, new ConstId(item), firstNewGlobal, created));
            default:
                return false;
        }
    }

    private ConstId? ReadConstant(ref IrBinaryCursor cursor, GlobalId[] created)
    {
        var kind = (ConstKind)cursor.Int();
        if (ReadType(ref cursor) is not { } type)
        {
            return null;
        }

        switch (kind)
        {
            case ConstKind.Int or ConstKind.Float or ConstKind.Bool:
                return module.Constant(new ConstNode(kind, type, cursor.Wide(), BytesId.None, TypeListId.None));
            case ConstKind.Null:
                return _builder.NullConstant(type);
            case ConstKind.Undef:
                return _builder.UndefConstant(type);
            case ConstKind.Bytes:
                return _builder.BytesConstant(type, cursor.Take(cursor.Count()).ToArray());
            case ConstKind.Error:
                return _builder.ErrorConstant(type, cursor.Text());
            case ConstKind.Function:
                return module.FunctionsByKey.TryGetValue(cursor.Text(), out FunctionId function) ? _builder.FunctionConstant(type, function) : null;
            case ConstKind.Address:
                bool isNew = cursor.Bool();
                int offset = cursor.Int();
                if (isNew)
                {
                    int position = cursor.Int();
                    return position >= 0 && position < created.Length ? _builder.AddressConstant(type, created[position], offset) : null;
                }

                return module.GlobalsByKey.TryGetValue(cursor.Text(), out GlobalId global) ? _builder.AddressConstant(type, global, offset) : null;
            case ConstKind.Aggregate:
                var items = new ConstId[cursor.Count()];
                for (int i = 0; i < items.Length; i++)
                {
                    if (ReadConstant(ref cursor, created) is not { } item)
                    {
                        return null;
                    }

                    items[i] = item;
                }

                return _builder.AggregateConstant(type, items);
            default:
                return null;
        }
    }

    private bool WriteType(List<byte> output, TypeId id)
    {
        TypeNode node = module.Types[id.Index];
        IrBinaryWriter.Int(output, (int)node.Kind);
        IrBinaryWriter.Int(output, (int)node.Flags);
        switch (node.Kind)
        {
            case TypeKind.Ptr or TypeKind.Slice or TypeKind.Optional:
                return WriteType(output, new TypeId(node.A));
            case TypeKind.Array:
                IrBinaryWriter.Int(output, node.B);
                return WriteType(output, new TypeId(node.A));
            case TypeKind.Result:
                return WriteType(output, new TypeId(node.A)) && WriteType(output, new TypeId(node.B));
            case TypeKind.ErrorSet:
                int[] names = module.TypeLists[node.A];
                IrBinaryWriter.Int(output, names.Length);
                foreach (int name in names)
                {
                    IrBinaryWriter.Text(output, module.Strings[name]);
                }

                return true;
            case TypeKind.Struct:
                IrBinaryWriter.Text(output, module.Text(module.Structs[node.A].Key));
                return IrTypes.StructTypeArgs(module, node).Length == 0;
            case TypeKind.Enum:
                IrBinaryWriter.Text(output, module.Text(module.Enums[node.A].Key));
                return true;
            case TypeKind.Fn or TypeKind.Closure:
                SigNode sig = module.Sigs[node.A];
                int[] parameters = module.TypeLists[sig.Params.Index];
                IrBinaryWriter.Int(output, (int)sig.Conv);
                IrBinaryWriter.Int(output, (int)sig.ReturnMode);
                IrBinaryWriter.Bool(output, sig.Variadic);
                IrBinaryWriter.Int(output, parameters.Length);
                foreach (SigParam parameter in parameters.Select(SigParam.Decode))
                {
                    IrBinaryWriter.Int(output, (int)parameter.Mode);
                    if (!WriteType(output, parameter.Type))
                    {
                        return false;
                    }
                }

                return WriteType(output, sig.Return);
            default:
                IrBinaryWriter.Int(output, node.A);
                IrBinaryWriter.Int(output, node.B);
                return node is { A: 0, B: 0 };
        }
    }

    private TypeId? ReadType(ref IrBinaryCursor cursor)
    {
        var kind = (TypeKind)cursor.Int();
        var flags = (TypeFlags)cursor.Int();
        switch (kind)
        {
            case TypeKind.Ptr or TypeKind.Slice or TypeKind.Optional:
                return ReadType(ref cursor) is { } element ? module.Type(new TypeNode(kind, flags, element.Index, 0)) : null;
            case TypeKind.Array:
                int length = cursor.Int();
                return ReadType(ref cursor) is { } item ? module.Type(new TypeNode(kind, flags, item.Index, length)) : null;
            case TypeKind.Result:
                return ReadType(ref cursor) is { } payload && ReadType(ref cursor) is { } errors ? module.Type(new TypeNode(kind, flags, payload.Index, errors.Index)) : null;
            case TypeKind.ErrorSet:
                int[] names = new int[cursor.Count()];
                for (int i = 0; i < names.Length; i++)
                {
                    names[i] = module.Intern(cursor.Text()).Index;
                }

                return module.Type(new TypeNode(kind, flags, module.TypeList(names).Index, 0));
            case TypeKind.Struct:
                return module.StructsByKey.TryGetValue(cursor.Text(), out StructId structure) ? module.Type(new TypeNode(kind, flags, structure.Index, 0)) : null;
            case TypeKind.Enum:
                return module.EnumsByKey.TryGetValue(cursor.Text(), out EnumId enumeration) ? module.Type(new TypeNode(kind, flags, enumeration.Index, 0)) : null;
            case TypeKind.Fn or TypeKind.Closure:
                var convention = (CallConv)cursor.Int();
                var returnMode = (ParamMode)cursor.Int();
                bool variadic = cursor.Bool();
                int[] parameters = new int[cursor.Count()];
                for (int i = 0; i < parameters.Length; i++)
                {
                    var mode = (ParamMode)cursor.Int();
                    if (ReadType(ref cursor) is not { } parameter)
                    {
                        return null;
                    }

                    parameters[i] = new SigParam(parameter, mode).Encode();
                }

                if (ReadType(ref cursor) is not { } returned)
                {
                    return null;
                }

                SigId sig = module.Sig(new SigNode(convention, module.TypeList(parameters), returned, returnMode, variadic));
                return module.Type(new TypeNode(kind, flags, sig.Index, 0));
            default:
                cursor.Int();
                cursor.Int();
                return module.Type(new TypeNode(kind, flags, 0, 0));
        }
    }
}
