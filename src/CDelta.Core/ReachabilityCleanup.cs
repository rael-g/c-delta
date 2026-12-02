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

        for (int i = 0; i < module.Globals.Count; i++)
        {
            if (module.Globals[i].Linkage == LinkageKind.Export)
            {
                globals.Add(i);
            }
        }

        while (pending.Count > 0)
        {
            Body? body = module.Bodies[pending.Pop()];
            if (body is null)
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
            }

            foreach (int index in used.Rvalues.Keys)
            {
                Rvalue rvalue = body.Rvalues[index];
                if (rvalue.Kind == RvalueKind.ClosureMake || rvalue is { Kind: RvalueKind.Call, Callee: CalleeKind.Direct })
                {
                    Function(rvalue.CalleeId);
                }

                if (rvalue.Kind == RvalueKind.DynMake && impls.Add(rvalue.Aux))
                {
                    ImplDecl impl = module.Impls[rvalue.Aux];
                    for (int i = 0; i < impl.Methods.Count; i++)
                    {
                        Function(module.ImplMethods[impl.Methods.Start + i].Function.Index);
                    }
                }
            }

            foreach (int index in used.Places)
            {
                if (body.Places[index] is { Base: PlaceBase.Global } place)
                {
                    globals.Add(place.Id);
                }
            }
        }

        var constants = new HashSet<int>();
        foreach (int index in functions)
        {
            if (module.Bodies[index] is not { } body)
            {
                continue;
            }

            foreach (int used in new UsedParts(body).Operands)
            {
                if (body.Operands[used] is { Kind: OperandKind.Const } operand)
                {
                    Collect(module, new ConstId(operand.A), constants, globals);
                }
            }
        }

        var initialized = new HashSet<int>();
        while (globals.Except(initialized).ToList() is { Count: > 0 } added)
        {
            foreach (int index in added)
            {
                initialized.Add(index);
                ConstId initializer = module.Globals[index].Initializer;
                if (!initializer.IsNone)
                {
                    Collect(module, initializer, constants, globals);
                }
            }
        }

        Compact(module, functions, globals, impls);
        Dictionary<int, int> moved = Renumber(globalCount, globals);
        foreach (int index in constants)
        {
            ConstNode node = module.Constants[index];
            module.Constants[index] = node with { Value = moved[(int)node.Value] };
        }
    }

    private static void Collect(Module module, ConstId id, HashSet<int> addresses, HashSet<int> globals)
    {
        ConstNode node = module.Constants[id.Index];
        if (node.Kind == ConstKind.Address)
        {
            addresses.Add(id.Index);
            globals.Add((int)node.Value);
        }
        else if (node.Kind == ConstKind.Aggregate)
        {
            foreach (int item in module.TypeLists[node.Items.Index])
            {
                Collect(module, new ConstId(item), addresses, globals);
            }
        }
    }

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
