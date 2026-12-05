using CDelta.Ir;

namespace CDelta.Core.Comptime;

internal sealed class ComptimeResultCodec(Module module)
{
    private readonly ModuleBuilder _builder = new(module);
    private string _heapKeyPrefix = string.Empty;

    public byte[]? Encode(ConstId result, int firstNewGlobal, string heapKeyPrefix)
    {
        _heapKeyPrefix = heapKeyPrefix;
        var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        var created = new List<GlobalId>();
        var body = new MemoryStream();
        using var constants = new BinaryWriter(body);
        if (!WriteConstant(constants, result, firstNewGlobal, created))
        {
            return null;
        }

        var initializers = new MemoryStream();
        using var globals = new BinaryWriter(initializers);
        for (int i = 0; i < created.Count; i++)
        {
            GlobalDecl global = module.Globals[created[i].Index];
            if (!WriteConstant(globals, global.Initializer, firstNewGlobal, created))
            {
                return null;
            }
        }

        writer.Write(created.Count);
        foreach (GlobalId id in created)
        {
            GlobalDecl global = module.Globals[id.Index];
            if (!WriteType(writer, global.Type))
            {
                return null;
            }

            writer.Write(global.Alignment);
        }

        writer.Write(initializers.ToArray());
        writer.Write(body.ToArray());
        writer.Flush();
        return stream.ToArray();
    }

    public ConstId? Decode(byte[] payload, string heapKeyPrefix)
    {
        using var reader = new BinaryReader(new MemoryStream(payload));
        var created = new GlobalId[reader.ReadInt32()];
        for (int i = 0; i < created.Length; i++)
        {
            if (ReadType(reader) is not { } type)
            {
                return null;
            }

            int alignment = reader.ReadInt32();
            string key = heapKeyPrefix + module.Globals.Count;
            created[i] = _builder.DeclareGlobal(key, key, SourceSpan.None, Origin.Synthetic, type, true, false, _builder.UndefConstant(type), LinkageKind.Internal, null);
            module.Globals[created[i].Index] = module.Globals[created[i].Index] with { Alignment = alignment };
        }

        foreach (GlobalId id in created)
        {
            if (ReadConstant(reader, created) is not { } initializer)
            {
                return null;
            }

            module.Globals[id.Index] = module.Globals[id.Index] with { Initializer = initializer };
        }

        return ReadConstant(reader, created);
    }

    private bool WriteConstant(BinaryWriter writer, ConstId id, int firstNewGlobal, List<GlobalId> created)
    {
        ConstNode node = module.Constants[id.Index];
        writer.Write((byte)node.Kind);
        if (!WriteType(writer, node.Type))
        {
            return false;
        }

        switch (node.Kind)
        {
            case ConstKind.Int or ConstKind.Float or ConstKind.Bool:
                writer.Write((ulong)(node.Value >> 64));
                writer.Write(unchecked((ulong)node.Value));
                return true;
            case ConstKind.Null or ConstKind.Undef:
                return true;
            case ConstKind.Bytes:
                byte[] data = module.Bytes[node.Bytes.Index];
                writer.Write(data.Length);
                writer.Write(data);
                return true;
            case ConstKind.Error:
                writer.Write(module.Strings[(int)node.Value]);
                return true;
            case ConstKind.Function:
                writer.Write(module.Text(module.Functions[(int)node.Value].Key));
                return true;
            case ConstKind.Address:
                var global = new GlobalId((int)node.Value);
                bool isNew = global.Index >= firstNewGlobal;
                writer.Write(isNew);
                writer.Write(node.Offset);
                if (!isNew)
                {
                    string key = module.Text(module.Globals[global.Index].Key);
                    writer.Write(key);
                    return !key.StartsWith(_heapKeyPrefix, StringComparison.Ordinal);
                }

                int position = created.IndexOf(global);
                if (position < 0)
                {
                    position = created.Count;
                    created.Add(global);
                }

                writer.Write(position);
                return true;
            case ConstKind.Aggregate:
                int[] items = module.TypeLists[node.Items.Index];
                writer.Write(items.Length);
                return items.All(item => WriteConstant(writer, new ConstId(item), firstNewGlobal, created));
            default:
                return false;
        }
    }

    private ConstId? ReadConstant(BinaryReader reader, GlobalId[] created)
    {
        var kind = (ConstKind)reader.ReadByte();
        if (ReadType(reader) is not { } type)
        {
            return null;
        }

        switch (kind)
        {
            case ConstKind.Int or ConstKind.Float or ConstKind.Bool:
                ulong high = reader.ReadUInt64();
                ulong low = reader.ReadUInt64();
                var value = new Int128(high, low);
                return module.Constant(new ConstNode(kind, type, value, BytesId.None, TypeListId.None));
            case ConstKind.Null:
                return _builder.NullConstant(type);
            case ConstKind.Undef:
                return _builder.UndefConstant(type);
            case ConstKind.Bytes:
                return _builder.BytesConstant(type, reader.ReadBytes(reader.ReadInt32()));
            case ConstKind.Error:
                return _builder.ErrorConstant(type, reader.ReadString());
            case ConstKind.Function:
                return module.FunctionsByKey.TryGetValue(reader.ReadString(), out FunctionId function) ? _builder.FunctionConstant(type, function) : null;
            case ConstKind.Address:
                bool isNew = reader.ReadBoolean();
                int offset = reader.ReadInt32();
                if (isNew)
                {
                    return _builder.AddressConstant(type, created[reader.ReadInt32()], offset);
                }

                return module.GlobalsByKey.TryGetValue(reader.ReadString(), out GlobalId global) ? _builder.AddressConstant(type, global, offset) : null;
            case ConstKind.Aggregate:
                var items = new ConstId[reader.ReadInt32()];
                for (int i = 0; i < items.Length; i++)
                {
                    if (ReadConstant(reader, created) is not { } item)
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

    private bool WriteType(BinaryWriter writer, TypeId id)
    {
        TypeNode node = module.Types[id.Index];
        writer.Write((byte)node.Kind);
        writer.Write((int)node.Flags);
        switch (node.Kind)
        {
            case TypeKind.Ptr or TypeKind.Slice or TypeKind.Optional:
                return WriteType(writer, new TypeId(node.A));
            case TypeKind.Array:
                writer.Write(node.B);
                return WriteType(writer, new TypeId(node.A));
            case TypeKind.Result:
                return WriteType(writer, new TypeId(node.A)) && WriteType(writer, new TypeId(node.B));
            case TypeKind.ErrorSet:
                int[] names = module.TypeLists[node.A];
                writer.Write(names.Length);
                foreach (int name in names)
                {
                    writer.Write(module.Strings[name]);
                }

                return true;
            case TypeKind.Struct:
                writer.Write(module.Text(module.Structs[node.A].Key));
                return IrTypes.StructTypeArgs(module, node).Length == 0;
            case TypeKind.Enum:
                writer.Write(module.Text(module.Enums[node.A].Key));
                return true;
            case TypeKind.Fn or TypeKind.Closure:
                SigNode sig = module.Sigs[node.A];
                int[] parameters = module.TypeLists[sig.Params.Index];
                writer.Write((int)sig.Conv);
                writer.Write((int)sig.ReturnMode);
                writer.Write(sig.Variadic);
                writer.Write(parameters.Length);
                foreach (SigParam parameter in parameters.Select(SigParam.Decode))
                {
                    writer.Write((int)parameter.Mode);
                    if (!WriteType(writer, parameter.Type))
                    {
                        return false;
                    }
                }

                return WriteType(writer, sig.Return);
            default:
                writer.Write(node.A);
                writer.Write(node.B);
                return node is { A: 0, B: 0 };
        }
    }

    private TypeId? ReadType(BinaryReader reader)
    {
        var kind = (TypeKind)reader.ReadByte();
        var flags = (TypeFlags)reader.ReadInt32();
        switch (kind)
        {
            case TypeKind.Ptr or TypeKind.Slice or TypeKind.Optional:
                return ReadType(reader) is { } element ? module.Type(new TypeNode(kind, flags, element.Index, 0)) : null;
            case TypeKind.Array:
                int length = reader.ReadInt32();
                return ReadType(reader) is { } item ? module.Type(new TypeNode(kind, flags, item.Index, length)) : null;
            case TypeKind.Result:
                return ReadType(reader) is { } payload && ReadType(reader) is { } errors ? module.Type(new TypeNode(kind, flags, payload.Index, errors.Index)) : null;
            case TypeKind.ErrorSet:
                int[] names = new int[reader.ReadInt32()];
                for (int i = 0; i < names.Length; i++)
                {
                    names[i] = module.Intern(reader.ReadString()).Index;
                }

                return module.Type(new TypeNode(kind, flags, module.TypeList(names).Index, 0));
            case TypeKind.Struct:
                return module.StructsByKey.TryGetValue(reader.ReadString(), out StructId structure) ? module.Type(new TypeNode(kind, flags, structure.Index, 0)) : null;
            case TypeKind.Enum:
                return module.EnumsByKey.TryGetValue(reader.ReadString(), out EnumId enumeration) ? module.Type(new TypeNode(kind, flags, enumeration.Index, 0)) : null;
            case TypeKind.Fn or TypeKind.Closure:
                var convention = (CallConv)reader.ReadInt32();
                var returnMode = (ParamMode)reader.ReadInt32();
                bool variadic = reader.ReadBoolean();
                int[] parameters = new int[reader.ReadInt32()];
                for (int i = 0; i < parameters.Length; i++)
                {
                    var mode = (ParamMode)reader.ReadInt32();
                    if (ReadType(reader) is not { } parameter)
                    {
                        return null;
                    }

                    parameters[i] = new SigParam(parameter, mode).Encode();
                }

                if (ReadType(reader) is not { } returned)
                {
                    return null;
                }

                SigId sig = module.Sig(new SigNode(convention, module.TypeList(parameters), returned, returnMode, variadic));
                return module.Type(new TypeNode(kind, flags, sig.Index, 0));
            default:
                reader.ReadInt32();
                reader.ReadInt32();
                return module.Type(new TypeNode(kind, flags, 0, 0));
        }
    }
}
