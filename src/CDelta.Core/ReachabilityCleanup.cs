using CDelta.Ir;

namespace CDelta.Core;

internal static class ReachabilityCleanup
{
    public static void Run(Module module, IReadOnlyList<FunctionId> roots)
    {
        int globalCount = module.Globals.Count;
        var functions = new HashSet<int>();
        var globals = new HashSet<int>();
        var impls = new HashSet<int>();
        var pending = new Stack<int>();

        void Function(int index)
        {
            if (functions.Add(index))
            {
                pending.Push(index);
            }
        }

        foreach (FunctionId root in roots)
        {
            Function(root.Index);
        }

        for (int i = 0; i < module.Functions.Count; i++)
        {
            if (module.Functions[i].Linkage == LinkageKind.Export)
            {
                Function(i);
            }
        }

        var constants = new HashSet<int>();
        var initializers = new Stack<int>();

        void Global(int index)
        {
            if (globals.Add(index))
            {
                initializers.Push(index);
            }
        }

        void Impl(int index)
        {
            if (impls.Add(index))
            {
                ImplDecl impl = module.Impls[index];
                for (int i = 0; i < impl.Methods.Count; i++)
                {
                    Function(module.ImplMethods[impl.Methods.Start + i].Function.Index);
                }

                List<TypeId> extended = IrTypes.ExtendedInterfaces(module, impl.Interface);
                for (int other = 0; other < module.Impls.Count; other++)
                {
                    if (module.Impls[other].Type == impl.Type && extended.Contains(module.Impls[other].Interface))
                    {
                        Impl(other);
                    }
                }
            }
        }

        void Constant(int index)
        {
            ConstNode node = module.Constants[index];
            if (node.Kind == ConstKind.Address)
            {
                constants.Add(index);
                Global((int)node.Value);
            }
            else if (node.Kind == ConstKind.Function)
            {
                constants.Add(index);
                Function((int)node.Value);
            }
            else if (node.Kind is ConstKind.Aggregate or ConstKind.Dyn)
            {
                if (node.Kind == ConstKind.Dyn)
                {
                    constants.Add(index);
                    Impl((int)node.Value);
                }

                foreach (int item in module.TypeLists[node.Items.Index])
                {
                    Constant(item);
                }
            }
        }

        void Annotations(IdRange attributes)
        {
            for (int i = 0; i < attributes.Count; i++)
            {
                IdRange arguments = module.Attributes[attributes.Start + i].Args;
                for (int j = 0; j < arguments.Count; j++)
                {
                    Constant(module.AttributeArgs[arguments.Start + j].Value.Index);
                }
            }
        }

        foreach (IdRange attributes in DeclarationAttributes(module))
        {
            Annotations(attributes);
        }

        for (int i = 0; i < module.Globals.Count; i++)
        {
            if (module.Globals[i].Linkage == LinkageKind.Export)
            {
                Global(i);
            }
        }

        while (pending.Count > 0 || initializers.Count > 0)
        {
            if (initializers.Count > 0)
            {
                ConstId initializer = module.Globals[initializers.Pop()].Initializer;
                if (!initializer.IsNone)
                {
                    Constant(initializer.Index);
                }

                continue;
            }

            int reached = pending.Pop();
            FunctionDecl declaration = module.Functions[reached];
            Annotations(declaration.Attributes);
            for (int i = 0; i < declaration.Params.Count; i++)
            {
                Annotations(module.Params[declaration.Params.Start + i].Attributes);
            }

            if (module.Bodies[reached] is not { } body)
            {
                continue;
            }

            var used = new UsedParts(body);
            foreach (int index in used.Operands)
            {
                if (body.Operands[index] is { Kind: OperandKind.FnRef } reference)
                {
                    Function(reference.A);
                }
                else if (body.Operands[index] is { Kind: OperandKind.Const } operand)
                {
                    Constant(operand.A);
                }
            }

            foreach (int index in used.Rvalues.Keys)
            {
                Rvalue rvalue = body.Rvalues[index];
                if (rvalue.Kind == RvalueKind.ClosureMake || rvalue is { Kind: RvalueKind.Call, Callee: CalleeKind.Direct })
                {
                    Function(rvalue.CalleeId);
                }

                if (rvalue.Kind == RvalueKind.DynMake)
                {
                    Impl(rvalue.Aux);
                }
            }

            foreach (int index in used.Places)
            {
                if (body.Places[index] is { Base: PlaceBase.Global } place)
                {
                    Global(place.Id);
                }
            }
        }

        int functionCount = module.Functions.Count;
        Dictionary<int, int> movedImpls = Renumber(module.Impls.Count, impls);
        Compact(module, functions, globals, impls);
        Dictionary<int, int> movedGlobals = Renumber(globalCount, globals);
        Dictionary<int, int> movedFunctions = Renumber(functionCount, functions);
        foreach (int index in constants)
        {
            ConstNode node = module.Constants[index];
            Dictionary<int, int> moved = node.Kind switch
            {
                ConstKind.Address => movedGlobals,
                ConstKind.Dyn => movedImpls,
                _ => movedFunctions,
            };
            module.Constants[index] = node with { Value = moved[(int)node.Value] };
        }
    }

    private static IEnumerable<IdRange> DeclarationAttributes(Module module) =>
        module.Fields.Select(field => field.Attributes)
            .Concat(module.EnumMembers.Select(member => member.Attributes))
            .Concat(module.Structs.Select(declaration => declaration.Attributes))
            .Concat(module.Enums.Select(declaration => declaration.Attributes))
            .Concat(module.Opaques.Select(declaration => declaration.Attributes));

    private static Dictionary<int, int> Renumber(int count, HashSet<int> kept)
    {
        var map = new Dictionary<int, int>();
        for (int i = 0; i < count; i++)
        {
            if (kept.Contains(i))
            {
                map.Add(i, map.Count);
            }
        }

        return map;
    }

    private static void Compact(Module module, HashSet<int> functions, HashSet<int> globals, HashSet<int> impls)
    {
        Dictionary<int, int> functionMap = Renumber(module.Functions.Count, functions);
        Dictionary<int, int> globalMap = Renumber(module.Globals.Count, globals);
        Dictionary<int, int> implMap = Renumber(module.Impls.Count, impls);
        foreach (int index in functionMap.Keys)
        {
            if (module.Bodies[index] is { } body)
            {
                Rewrite(body, functionMap, globalMap, implMap);
            }
        }

        FunctionDecl[] keptFunctions = [.. functionMap.Keys.Order().Select(index => module.Functions[index])];
        Body?[] keptBodies = [.. functionMap.Keys.Order().Select(index => module.Bodies[index])];
        module.Functions.Clear();
        module.Functions.AddRange(keptFunctions);
        module.Bodies.Clear();
        module.Bodies.AddRange(keptBodies);
        module.FunctionsByKey.Clear();
        for (int i = 0; i < module.Functions.Count; i++)
        {
            module.FunctionsByKey.Add(module.Text(module.Functions[i].Key), new FunctionId(i));
        }

        GlobalDecl[] keptGlobals = [.. globalMap.Keys.Order().Select(index => module.Globals[index])];
        module.Globals.Clear();
        module.Globals.AddRange(keptGlobals);
        module.GlobalsByKey.Clear();
        for (int i = 0; i < module.Globals.Count; i++)
        {
            module.GlobalsByKey.Add(module.Text(module.Globals[i].Key), new GlobalId(i));
        }

        ImplDecl[] keptImpls = [.. implMap.Keys.Order().Select(index => module.Impls[index])];
        module.Impls.Clear();
        module.Impls.AddRange(keptImpls);
        foreach (ImplDecl impl in keptImpls)
        {
            for (int i = 0; i < impl.Methods.Count; i++)
            {
                ImplMethod method = module.ImplMethods[impl.Methods.Start + i];
                module.ImplMethods[impl.Methods.Start + i] = method with { Function = new FunctionId(functionMap[method.Function.Index]) };
            }
        }
    }

    private static void Rewrite(Body body, Dictionary<int, int> functions, Dictionary<int, int> globals, Dictionary<int, int> impls)
    {
        var used = new UsedParts(body);
        foreach (int index in used.Operands)
        {
            if (body.Operands[index] is { Kind: OperandKind.FnRef } reference)
            {
                body.Operands[index] = reference with { A = functions[reference.A] };
            }
        }

        foreach (int index in used.Rvalues.Keys)
        {
            Rvalue rvalue = body.Rvalues[index];
            if (rvalue.Kind == RvalueKind.ClosureMake || rvalue is { Kind: RvalueKind.Call, Callee: CalleeKind.Direct })
            {
                body.Rvalues[index] = rvalue with { CalleeId = functions[rvalue.CalleeId] };
            }
            else if (rvalue.Kind == RvalueKind.DynMake)
            {
                body.Rvalues[index] = rvalue with { Aux = impls[rvalue.Aux] };
            }
        }

        for (int i = 0; i < body.Places.Count; i++)
        {
            if (body.Places[i].Base == PlaceBase.Global)
            {
                body.Places[i] = body.Places[i] with { Id = globals.GetValueOrDefault(body.Places[i].Id) };
            }
        }
    }
}
