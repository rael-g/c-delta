using System.Text;
using CDelta.Diagnostics;
using CDelta.Ir;

namespace CDelta.Core;

public static class ErrorCodesPass
{
    private const int MaxErrorNames = 65535;
    public const string NameTableKey = "synthetic:error_names";

    public static void Run(Module module, DiagnosticBag diagnostics)
    {
        SortedSet<string> names = new NameWalk(module).Run();

        if (names.Count > MaxErrorNames)
        {
            diagnostics.Add(
                DiagnosticCode.CD3010,
                new Location(module.Name, 1, 1),
                new Note(null, "the program has " + names.Count + " error names"));
            return;
        }

        int code = 1;
        foreach (string name in names)
        {
            module.ErrorNames[name] = code++;
        }

        GlobalId? table = null;
        if (EntryReturnsResult(module))
        {
            table = DeclareTable(module, new ModuleBuilder(module));
        }

        for (int i = 0; i < module.Bodies.Count; i++)
        {
            if (module.Bodies[i] is { } body)
            {
                table = ReplaceNames(module, body, table);
            }
        }
    }

    private static bool EntryReturnsResult(Module module)
    {
        for (int i = 0; i < module.Functions.Count; i++)
        {
            if ((RootsPass.HasAttribute(module, module.Functions[i], RootsPass.EntryPointAttribute) || RootsPass.HasAttribute(module, module.Functions[i], RootsPass.TestAttribute))
                && module.Types[module.Functions[i].Return.Index].Kind == TypeKind.Result)
            {
                return true;
            }
        }

        return false;
    }

    private static GlobalId? ReplaceNames(Module module, Body body, GlobalId? table)
    {
        var f = new FunctionBuilder(module, body);
        var builder = new ModuleBuilder(module);
        TypeId u16 = builder.Primitive(TypeKind.U16);
        for (int b = 0; b < body.Blocks.Count; b++)
        {
            Block block = body.Blocks[b];
            var rewritten = new List<StatementId>();
            foreach (StatementId id in block.Statements)
            {
                Statement statement = body.Statements[id.Index];
                if (statement.Kind != StatementKind.Assign || !IsNameLookup(module, body, statement))
                {
                    rewritten.Add(id);
                    continue;
                }

                table ??= DeclareTable(module, builder);
                Rvalue lookup = body.Rvalues[statement.Rvalue.Index];
                f.RedirectStatements(rewritten);
                try
                {
                    LocalId code = f.NewLocal(null, u16, LocalKind.Temp, SourceSpan.None);
                    f.Assign(f.LocalPlace(code), f.Errcode(body.Args[lookup.Args.Start]), statement.Span);
                    OperandId index = f.Copy(f.LocalPlace(code));
                    PlaceId entry = f.Project(f.GlobalPlace(table.Value), ProjectionKind.Index, index.Index);
                    f.Assign(statement.Place, f.Use(f.Copy(entry)), statement.Span);
                }
                finally
                {
                    f.RedirectStatements(null);
                }
            }

            block.Statements.Clear();
            block.Statements.AddRange(rewritten);
        }

        return table;
    }

    private static bool IsNameLookup(Module module, Body body, Statement statement)
    {
        Rvalue rvalue = body.Rvalues[statement.Rvalue.Index];
        return rvalue.Kind == RvalueKind.Intrinsic && module.Strings[rvalue.Aux] == IrTyper.ErrorNameIntrinsic;
    }

    private static GlobalId DeclareTable(Module module, ModuleBuilder builder)
    {
        TypeId bytes = builder.SliceOf(builder.Primitive(TypeKind.U8), true);
        var items = new List<ConstId> { builder.BytesConstant(bytes, []) };
        foreach ((string name, int _) in module.ErrorNames)
        {
            items.Add(builder.BytesConstant(bytes, new UTF8Encoding(false).GetBytes(name)));
        }

        TypeId type = builder.ArrayOf(bytes, items.Count);
        return builder.DeclareGlobal(
            NameTableKey,
            NameTableKey,
            SourceSpan.None,
            Origin.Synthetic,
            type,
            false,
            false,
            builder.AggregateConstant(type, items),
            LinkageKind.Internal,
            null);
    }

    private sealed class NameWalk(Module module)
    {
        private readonly SortedSet<string> _names = new(StringComparer.Ordinal);
        private readonly HashSet<int> _types = [];
        private readonly HashSet<int> _constants = [];

        public SortedSet<string> Run()
        {
            for (int i = 0; i < module.Functions.Count; i++)
            {
                FunctionDecl function = module.Functions[i];
                Type(function.Return);
                Parameters(function.Params);
                Attributes(function.Attributes);
                if (module.Bodies[i] is { } body)
                {
                    Body(body);
                }
            }

            foreach (StructDecl declaration in module.Structs)
            {
                Attributes(declaration.Attributes);
                for (int i = 0; i < declaration.Fields.Count; i++)
                {
                    FieldDecl field = module.Fields[declaration.Fields.Start + i];
                    Type(field.Type);
                    Attributes(field.Attributes);
                }
            }

            foreach (EnumDecl declaration in module.Enums)
            {
                Attributes(declaration.Attributes);
            }

            foreach (UnionDecl declaration in module.Unions)
            {
                Type(declaration.Interface);
                for (int i = 0; i < declaration.Members.Count; i++)
                {
                    Type(module.UnionMembers[declaration.Members.Start + i]);
                }
            }

            foreach (InterfaceDecl declaration in module.Interfaces)
            {
                for (int i = 0; i < declaration.Methods.Count; i++)
                {
                    Signature(module.InterfaceMethods[declaration.Methods.Start + i].Sig);
                }

                for (int i = 0; i < declaration.Bases.Count; i++)
                {
                    Type(module.InterfaceBases[declaration.Bases.Start + i]);
                }
            }

            foreach (ImplDecl impl in module.Impls)
            {
                Type(impl.Type);
                Type(impl.Interface);
                for (int i = 0; i < impl.Methods.Count; i++)
                {
                    TypeList(module.ImplMethods[impl.Methods.Start + i].TypeArgs);
                }
            }

            foreach (GlobalDecl global in module.Globals)
            {
                Type(global.Type);
                Attributes(global.Attributes);
                Constant(global.Initializer);
            }

            return _names;
        }

        private void Body(Body body)
        {
            foreach (LocalDecl local in body.Locals)
            {
                Type(local.Type);
            }

            var used = new UsedParts(body);
            foreach (int index in used.Operands)
            {
                Operand operand = body.Operands[index];
                if (operand.Kind == OperandKind.Const)
                {
                    Constant(new ConstId(operand.A));
                }
                else if (operand.Kind == OperandKind.Undef)
                {
                    Type(new TypeId(operand.A));
                }
                else if (operand.Kind == OperandKind.FnRef && operand.B > 0)
                {
                    TypeList(new TypeListId(operand.B - 1));
                }
            }

            foreach (int index in used.Rvalues.Keys)
            {
                Rvalue rvalue = body.Rvalues[index];
                Type(rvalue.Type);
                if (rvalue.Kind is RvalueKind.ClosureMake or RvalueKind.Comptime
                    || rvalue is { Kind: RvalueKind.Call, Callee: CalleeKind.Direct or CalleeKind.Constrained })
                {
                    foreach (int argument in IrTypes.CallTypeArgs(module, rvalue))
                    {
                        Type(new TypeId(argument));
                    }
                }
            }

            foreach (int index in used.Places)
            {
                Place place = body.Places[index];
                if (place.Base == PlaceBase.Global)
                {
                    foreach (int argument in IrTyper.PlaceTypeArgs(module, place))
                    {
                        Type(new TypeId(argument));
                    }
                }
            }

            foreach (Block block in body.Blocks)
            {
                if (block.Terminator is { Kind: TermKind.Switch } terminator)
                {
                    for (int i = 0; i < terminator.Cases.Count; i++)
                    {
                        Constant(body.SwitchCases[terminator.Cases.Start + i].Value);
                    }
                }
            }
        }

        private void Parameters(IdRange parameters)
        {
            for (int i = 0; i < parameters.Count; i++)
            {
                Type(module.Params[parameters.Start + i].Type);
            }
        }

        private void Attributes(IdRange attributes)
        {
            for (int i = 0; i < attributes.Count; i++)
            {
                AttributeNode attribute = module.Attributes[attributes.Start + i];
                Type(attribute.Type);
                for (int a = 0; a < attribute.Args.Count; a++)
                {
                    Constant(module.AttributeArgs[attribute.Args.Start + a].Value);
                }
            }
        }

        private void TypeList(TypeListId list)
        {
            if (list.IsNone)
            {
                return;
            }

            foreach (int item in module.TypeLists[list.Index])
            {
                Type(new TypeId(item));
            }
        }

        private void Signature(SigId id)
        {
            SigNode sig = module.Sigs[id.Index];
            foreach (int item in module.TypeLists[sig.Params.Index])
            {
                Type(SigParam.Decode(item).Type);
            }

            Type(sig.Return);
        }

        private void Type(TypeId id)
        {
            if (id.IsNone || !_types.Add(id.Index))
            {
                return;
            }

            TypeNode node = module.Types[id.Index];
            switch (node.Kind)
            {
                case TypeKind.ErrorSet:
                    _names.UnionWith(module.TypeLists[node.A].Select(index => module.Strings[index]));
                    break;
                case TypeKind.Ptr or TypeKind.Slice or TypeKind.Optional or TypeKind.Array or TypeKind.ErrorParam or TypeKind.Dyn:
                    Type(new TypeId(node.A));
                    break;
                case TypeKind.Result:
                    Type(new TypeId(node.A));
                    Type(new TypeId(node.B));
                    break;
                case TypeKind.Fn or TypeKind.Closure:
                    Signature(new SigId(node.A));
                    break;
                case TypeKind.Struct or TypeKind.Interface:
                    foreach (int argument in IrTypes.StructTypeArgs(module, node))
                    {
                        Type(new TypeId(argument));
                    }

                    break;
            }
        }

        private void Constant(ConstId id)
        {
            if (id.IsNone || !_constants.Add(id.Index))
            {
                return;
            }

            ConstNode node = module.Constants[id.Index];
            Type(node.Type);
            if (node.Kind == ConstKind.Error)
            {
                _names.Add(module.Strings[(int)node.Value]);
            }
            else if (node.Kind == ConstKind.Type)
            {
                Type(new TypeId((int)node.Value));
            }
            else if (node.Kind is ConstKind.Aggregate or ConstKind.Dyn)
            {
                foreach (int item in module.TypeLists[node.Items.Index])
                {
                    Constant(new ConstId(item));
                }
            }
        }
    }
}
