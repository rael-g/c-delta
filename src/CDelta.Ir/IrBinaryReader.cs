namespace CDelta.Ir;

public static class IrBinaryReader
{
    public static Module? Read(ReadOnlySpan<byte> message)
    {
        var cursor = new IrBinaryCursor(message);
        if (!cursor.Take(IrBinaryFormat.Magic.Length).SequenceEqual(IrBinaryFormat.Magic)
            || unchecked((uint)cursor.Int()) != IrBinaryFormat.Version)
        {
            return null;
        }

        var module = new Module(cursor.Text());
        ReadHeader(ref cursor, module);
        ReadInterned(ref cursor, module);
        ReadSideTables(ref cursor, module);
        ReadDeclarations(ref cursor, module);
        return cursor.Complete && TryIndex(module) ? module : null;
    }

    public static Body? ReadBody(ReadOnlySpan<byte> tables)
    {
        var cursor = new IrBinaryCursor(tables);
        Body body = ReadBody(ref cursor);
        return cursor.Complete ? body : null;
    }

    private static void ReadHeader(ref IrBinaryCursor cursor, Module module)
    {
        module.Stage = (ModuleStage)cursor.Int();
        if (cursor.Bool())
        {
            module.Target = new Target(
                cursor.Text(),
                cursor.Int(),
                cursor.Int(),
                (TypeKind)cursor.Int(),
                cursor.Bool(),
                cursor.Bool(),
                cursor.Bool(),
                (BitFieldRules)cursor.Int());
        }

        module.Packages.Clear();
        module.Packages.AddRange(cursor.Texts());
        for (int i = cursor.Count(); i > 0; i--)
        {
            module.Sources.Add(new SourceFile(cursor.Text(), cursor.Text()));
        }
    }

    private static void ReadInterned(ref IrBinaryCursor cursor, Module module)
    {
        foreach (string value in cursor.Texts())
        {
            if (module.Intern(value).Index != module.Strings.Count - 1)
            {
                module.Strings.Add(value);
            }
        }

        for (int i = cursor.Count(); i > 0; i--)
        {
            var node = new TypeNode((TypeKind)cursor.Int(), (TypeFlags)cursor.Int(), cursor.Int(), cursor.Int());
            if (module.Type(node).Index != module.Types.Count - 1)
            {
                module.Types.Add(node);
            }
        }

        for (int i = cursor.Count(); i > 0; i--)
        {
            var node = new SigNode((CallConv)cursor.Int(), new TypeListId(cursor.Int()), cursor.TypeId(), (ParamMode)cursor.Int(), cursor.Bool());
            if (module.Sig(node).Index != module.Sigs.Count - 1)
            {
                module.Sigs.Add(node);
            }
        }

        for (int i = cursor.Count(); i > 0; i--)
        {
            int[] list = new int[cursor.Count()];
            for (int item = 0; item < list.Length; item++)
            {
                list[item] = cursor.Int();
            }

            if (module.TypeList(list).Index != module.TypeLists.Count - 1)
            {
                module.TypeLists.Add(list);
            }
        }

        ReadValues(ref cursor, module);
    }

    private static void ReadValues(ref IrBinaryCursor cursor, Module module)
    {
        for (int i = cursor.Count(); i > 0; i--)
        {
            var node = new ConstNode(
                (ConstKind)cursor.Int(),
                cursor.TypeId(),
                cursor.Wide(),
                new BytesId(cursor.Int()),
                new TypeListId(cursor.Int()),
                cursor.Int());
            if (module.Constant(node).Index != module.Constants.Count - 1)
            {
                module.Constants.Add(node);
            }
        }

        for (int i = cursor.Count(); i > 0; i--)
        {
            byte[] data = cursor.Take(cursor.Int()).ToArray();
            if (module.InternBytes(data).Index != module.Bytes.Count - 1)
            {
                module.Bytes.Add(data);
            }
        }

        for (int i = cursor.Count(); i > 0; i--)
        {
            string name = cursor.Text();
            module.ErrorNames[name] = cursor.Int();
        }
    }

    private static void ReadSideTables(ref IrBinaryCursor cursor, Module module)
    {
        for (int i = cursor.Count(); i > 0; i--)
        {
            module.Attributes.Add(new AttributeNode(cursor.StringId(), cursor.TypeId(), cursor.Range()));
        }

        for (int i = cursor.Count(); i > 0; i--)
        {
            module.AttributeArgs.Add(new AttributeArg(cursor.StringId(), new ConstId(cursor.Int())));
        }

        for (int i = cursor.Count(); i > 0; i--)
        {
            module.Params.Add(new ParamDecl(cursor.StringId(), cursor.TypeId(), (ParamMode)cursor.Int(), cursor.Bool(), cursor.Bool(), cursor.Range()));
        }

        for (int i = cursor.Count(); i > 0; i--)
        {
            module.TypeParams.Add(cursor.StringId());
        }

        for (int i = cursor.Count(); i > 0; i--)
        {
            module.Fields.Add(new FieldDecl(
                cursor.StringId(),
                cursor.TypeId(),
                cursor.Range(),
                cursor.Int(),
                cursor.Int(),
                cursor.Int(),
                cursor.Int(),
                cursor.Bool() ? cursor.Span() : null));
        }

        for (int i = cursor.Count(); i > 0; i--)
        {
            module.EnumMembers.Add(new EnumMember(cursor.StringId(), cursor.Wide(), cursor.Range()));
        }
    }

    private static void ReadDeclarations(ref IrBinaryCursor cursor, Module module)
    {
        ReadEnumsAndOpaques(ref cursor, module);
        ReadUnionsAndImports(ref cursor, module);
        ReadInterfaces(ref cursor, module);
        ReadImpls(ref cursor, module);
        ReadStructs(ref cursor, module);
        ReadGlobals(ref cursor, module);
        ReadFunctions(ref cursor, module);
        for (int i = cursor.Count(); i > 0; i--)
        {
            module.Bodies.Add(cursor.Bool() ? ReadBody(ref cursor) : null);
        }
    }

    private static void ReadEnumsAndOpaques(ref IrBinaryCursor cursor, Module module)
    {
        for (int i = cursor.Count(); i > 0; i--)
        {
            module.Enums.Add(new EnumDecl(
                cursor.StringId(),
                cursor.StringId(),
                cursor.Span(),
                cursor.Origin(),
                cursor.Range(),
                cursor.TypeId(),
                cursor.Bool(),
                cursor.Range(),
                cursor.StringId(),
                cursor.OptionalStringId(),
                cursor.Bool(),
                cursor.OptionalTypeId()));
        }

        for (int i = cursor.Count(); i > 0; i--)
        {
            module.Opaques.Add(new OpaqueDecl(
                cursor.StringId(),
                cursor.StringId(),
                cursor.Span(),
                cursor.Origin(),
                cursor.Range(),
                cursor.OptionalStringId(),
                cursor.OptionalTypeId()));
        }
    }

    private static void ReadUnionsAndImports(ref IrBinaryCursor cursor, Module module)
    {
        for (int i = cursor.Count(); i > 0; i--)
        {
            module.Unions.Add(new UnionDecl(
                cursor.StringId(),
                cursor.StringId(),
                cursor.Span(),
                cursor.TypeId(),
                cursor.Range(),
                cursor.TypeId(),
                cursor.Int(),
                cursor.Int(),
                cursor.OptionalStringId(),
                cursor.OptionalTypeId()));
        }

        for (int i = cursor.Count(); i > 0; i--)
        {
            module.UnionMembers.Add(cursor.TypeId());
        }

        for (int i = cursor.Count(); i > 0; i--)
        {
            module.CImports.Add(new CImportDecl(cursor.Texts(), cursor.Texts(), cursor.Texts()));
        }
    }

    private static void ReadInterfaces(ref IrBinaryCursor cursor, Module module)
    {
        for (int i = cursor.Count(); i > 0; i--)
        {
            module.Interfaces.Add(new InterfaceDecl(
                cursor.StringId(),
                cursor.StringId(),
                cursor.Span(),
                cursor.Range(),
                cursor.Range(),
                cursor.Range(),
                cursor.OptionalStringId(),
                cursor.Bool(),
                cursor.OptionalTypeId(),
                cursor.Bool()));
        }

        for (int i = cursor.Count(); i > 0; i--)
        {
            module.InterfaceMethods.Add(new InterfaceMethod(cursor.StringId(), cursor.Bool(), new SigId(cursor.Int()), new FunctionId(cursor.Int())));
        }

        for (int i = cursor.Count(); i > 0; i--)
        {
            module.InterfaceBases.Add(cursor.TypeId());
        }
    }

    private static void ReadImpls(ref IrBinaryCursor cursor, Module module)
    {
        for (int i = cursor.Count(); i > 0; i--)
        {
            module.Impls.Add(new ImplDecl(cursor.StringId(), cursor.TypeId(), cursor.TypeId(), cursor.Range()));
        }

        for (int i = cursor.Count(); i > 0; i--)
        {
            module.ImplMethods.Add(new ImplMethod(cursor.StringId(), new FunctionId(cursor.Int()), new TypeListId(cursor.Int())));
        }

        for (int i = cursor.Count(); i > 0; i--)
        {
            module.ConstrainedRefs.Add(new ConstrainedRef(cursor.StringId(), cursor.TypeId(), cursor.StringId()));
        }
    }

    private static void ReadStructs(ref IrBinaryCursor cursor, Module module)
    {
        for (int i = cursor.Count(); i > 0; i--)
        {
            module.Structs.Add(new StructDecl(
                cursor.StringId(),
                cursor.StringId(),
                cursor.Span(),
                cursor.Origin(),
                cursor.Range(),
                cursor.Range(),
                (StructLayoutKind)cursor.Int(),
                cursor.Int(),
                cursor.Int(),
                cursor.Int(),
                cursor.Int(),
                cursor.Range(),
                cursor.Int(),
                cursor.StringId(),
                cursor.OptionalStringId(),
                cursor.Bool(),
                cursor.OptionalTypeId()));
        }
    }

    private static void ReadGlobals(ref IrBinaryCursor cursor, Module module)
    {
        for (int i = cursor.Count(); i > 0; i--)
        {
            module.Globals.Add(new GlobalDecl(
                cursor.StringId(),
                cursor.StringId(),
                cursor.Span(),
                cursor.Origin(),
                cursor.Range(),
                cursor.TypeId(),
                cursor.Bool(),
                cursor.Bool(),
                new ConstId(cursor.Int()),
                (LinkageKind)cursor.Int(),
                cursor.StringId(),
                cursor.StringId(),
                cursor.Int(),
                cursor.Bool(),
                cursor.OptionalFunctionId(),
                cursor.Range()));
        }
    }

    private static void ReadFunctions(ref IrBinaryCursor cursor, Module module)
    {
        for (int i = cursor.Count(); i > 0; i--)
        {
            module.Functions.Add(new FunctionDecl(
                cursor.StringId(),
                cursor.StringId(),
                cursor.Span(),
                cursor.Origin(),
                cursor.Range(),
                cursor.Range(),
                cursor.Bool(),
                cursor.TypeId(),
                (ParamMode)cursor.Int(),
                (CallConv)cursor.Int(),
                (LinkageKind)cursor.Int(),
                cursor.StringId(),
                cursor.Bool(),
                cursor.StringId(),
                (InlineKind)cursor.Int(),
                (SafetyOverride)cursor.Int(),
                cursor.Range(),
                cursor.Bool()));
        }
    }

    private static Body ReadBody(ref IrBinaryCursor cursor)
    {
        var body = new Body();
        for (int i = cursor.Count(); i > 0; i--)
        {
            body.Locals.Add(new LocalDecl(cursor.StringId(), cursor.TypeId(), (LocalKind)cursor.Int(), cursor.Span()));
        }

        for (int i = cursor.Count(); i > 0; i--)
        {
            body.Blocks.Add(ReadBlock(ref cursor));
        }

        for (int i = cursor.Count(); i > 0; i--)
        {
            body.Statements.Add(new Statement(
                (StatementKind)cursor.Int(),
                new PlaceId(cursor.Int()),
                new RvalueId(cursor.Int()),
                new OperandId(cursor.Int()),
                cursor.Int(),
                cursor.StringId(),
                cursor.Span()));
        }

        for (int i = cursor.Count(); i > 0; i--)
        {
            body.Places.Add(new Place((PlaceBase)cursor.Int(), cursor.Int(), cursor.Range(), cursor.Int()));
        }

        for (int i = cursor.Count(); i > 0; i--)
        {
            body.Projections.Add(new Projection((ProjectionKind)cursor.Int(), cursor.Int()));
        }

        ReadOperandsAndRvalues(ref cursor, body);
        return body;
    }

    private static Block ReadBlock(ref IrBinaryCursor cursor)
    {
        var statements = new List<StatementId>();
        for (int i = cursor.Count(); i > 0; i--)
        {
            statements.Add(new StatementId(cursor.Int()));
        }

        Terminator? terminator = null;
        if (cursor.Bool())
        {
            terminator = new Terminator(
                (TermKind)cursor.Int(),
                new OperandId(cursor.Int()),
                new BlockId(cursor.Int()),
                new BlockId(cursor.Int()),
                cursor.Range(),
                (UnreachableMode)cursor.Int(),
                cursor.Span());
        }

        return new Block(statements, terminator);
    }

    private static void ReadOperandsAndRvalues(ref IrBinaryCursor cursor, Body body)
    {
        for (int i = cursor.Count(); i > 0; i--)
        {
            body.Operands.Add(new Operand((OperandKind)cursor.Int(), cursor.Int(), cursor.Int()));
        }

        for (int i = cursor.Count(); i > 0; i--)
        {
            body.Rvalues.Add(new Rvalue(
                (RvalueKind)cursor.Int(),
                cursor.Int(),
                (ArithMode)cursor.Int(),
                new OperandId(cursor.Int()),
                new OperandId(cursor.Int()),
                cursor.TypeId(),
                (CalleeKind)cursor.Int(),
                cursor.Int(),
                cursor.Range(),
                new PlaceId(cursor.Int()),
                cursor.Int()));
        }

        for (int i = cursor.Count(); i > 0; i--)
        {
            body.Args.Add(new OperandId(cursor.Int()));
        }

        for (int i = cursor.Count(); i > 0; i--)
        {
            body.SwitchCases.Add(new SwitchCase(new ConstId(cursor.Int()), new BlockId(cursor.Int())));
        }
    }

    private static bool TryIndex(Module module)
    {
        bool indexed = true;
        for (int i = 0; i < module.Enums.Count; i++)
        {
            indexed &= TryAdd(module, module.EnumsByKey, module.Enums[i].Key, new EnumId(i));
        }

        for (int i = 0; i < module.Opaques.Count; i++)
        {
            indexed &= TryAdd(module, module.OpaquesByKey, module.Opaques[i].Key, new OpaqueId(i));
        }

        for (int i = 0; i < module.Unions.Count; i++)
        {
            indexed &= TryAdd(module, module.UnionsByKey, module.Unions[i].Key, new UnionId(i));
        }

        for (int i = 0; i < module.Interfaces.Count; i++)
        {
            indexed &= TryAdd(module, module.InterfacesByKey, module.Interfaces[i].Key, new InterfaceId(i));
        }

        for (int i = 0; i < module.Structs.Count; i++)
        {
            indexed &= TryAdd(module, module.StructsByKey, module.Structs[i].Key, new StructId(i));
        }

        for (int i = 0; i < module.Globals.Count; i++)
        {
            indexed &= TryAdd(module, module.GlobalsByKey, module.Globals[i].Key, new GlobalId(i));
        }

        for (int i = 0; i < module.Functions.Count; i++)
        {
            indexed &= TryAdd(module, module.FunctionsByKey, module.Functions[i].Key, new FunctionId(i));
        }

        return indexed;
    }

    private static bool TryAdd<T>(Module module, Dictionary<string, T> ids, StringId key, T id)
    {
        if (key.Index < 0 || key.Index >= module.Strings.Count)
        {
            return false;
        }

        ids.TryAdd(module.Strings[key.Index], id);
        return true;
    }
}
