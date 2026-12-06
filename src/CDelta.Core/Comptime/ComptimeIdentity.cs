using System.Security.Cryptography;
using System.Text;
using CDelta.Diagnostics;
using CDelta.Ir;

namespace CDelta.Core.Comptime;

internal sealed class ComptimeIdentity(Module module, BuildFacts facts, IComptimeHost host, Func<GlobalId, FunctionId?> pending, IReadOnlyDictionary<int, string> computed)
{
    private readonly StringBuilder _text = new();
    private readonly Queue<FunctionId> _functions = new();
    private readonly HashSet<int> _seenFunctions = [];
    private readonly HashSet<int> _seenGlobals = [];
    private readonly HashSet<int> _seenImpls = [];
    private readonly HashSet<int> _seenTypes = [];
    private readonly HashSet<int> _seenConstants = [];
    private bool _usesBuild;
    private bool _unknown;

    public string? Of(FunctionId entry)
    {
        Function(entry.Index);
        while (_functions.Count > 0 && !_unknown)
        {
            Visit(_functions.Dequeue());
        }

        if (_unknown)
        {
            return null;
        }

        Line(Compiler());
        Line(facts.Target.Triple);
        if (_usesBuild)
        {
            Line($"{facts.Mode} {facts.LinkLibC} {facts.IsTest}");
            foreach ((string name, BuildOption option) in facts.Options.OrderBy(item => item.Key, StringComparer.Ordinal))
            {
                Line($"{name}\0{option.Type}\0{option.Value}");
            }
        }

        return Hash(Encoding.UTF8.GetBytes(_text.ToString()));
    }

    private static string Compiler() =>
        $"{typeof(ComptimeIdentity).Assembly.ManifestModule.ModuleVersionId} {typeof(Module).Assembly.ManifestModule.ModuleVersionId}";

    private static string Hash(byte[] data) => Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();

    private void Line(string line) => _text.Append(line).Append('\n');

    private void Function(int index)
    {
        if (_seenFunctions.Add(index))
        {
            _functions.Enqueue(new FunctionId(index));
        }
    }

    private void Visit(FunctionId id)
    {
        Line(IrPrinter.FunctionIdentity(module, id));
        FunctionDecl declaration = module.Functions[id.Index];
        Type(declaration.Return);
        for (int i = 0; i < declaration.Params.Count; i++)
        {
            Type(module.Params[declaration.Params.Start + i].Type);
        }

        if (module.Bodies[id.Index] is not { } body)
        {
            return;
        }

        foreach (LocalDecl local in body.Locals)
        {
            Type(local.Type);
        }

        var used = new UsedParts(body);
        foreach (int index in used.Places)
        {
            if (body.Places[index] is { Base: PlaceBase.Global } place)
            {
                Global(new GlobalId(place.Id));
            }
        }

        foreach (Operand operand in used.Operands.Select(index => body.Operands[index]))
        {
            switch (operand.Kind)
            {
                case OperandKind.Const:
                    Constant(new ConstId(operand.A));
                    break;
                case OperandKind.FnRef:
                    Function(operand.A);
                    break;
                case OperandKind.Undef:
                    Type(new TypeId(operand.A));
                    break;
            }
        }

        foreach (SwitchCase item in body.SwitchCases)
        {
            Constant(item.Value);
        }

        foreach ((int index, SourceSpan span) in used.Rvalues)
        {
            Rvalue(body, body.Rvalues[index], span);
        }
    }

    private void Rvalue(Body body, Rvalue rvalue, SourceSpan span)
    {
        if (!rvalue.Type.IsNone)
        {
            Type(rvalue.Type);
        }

        switch (rvalue.Kind)
        {
            case RvalueKind.DynMake when rvalue.Callee != CalleeKind.Constrained:
                Implementation(rvalue.Aux);
                break;
            case RvalueKind.DynMake or RvalueKind.UnionMake:
                _unknown = true;
                break;
            case RvalueKind.ClosureMake or RvalueKind.Comptime:
                Function(rvalue.CalleeId);
                break;
            case RvalueKind.Call when rvalue.Callee == CalleeKind.Direct:
                Function(rvalue.CalleeId);
                break;
            case RvalueKind.Call when rvalue.Callee is CalleeKind.Union or CalleeKind.Constrained:
                _unknown = true;
                break;
            case RvalueKind.Intrinsic:
                Intrinsic(body, rvalue, span);
                break;
        }
    }

    private void Implementation(int index)
    {
        if (!_seenImpls.Add(index))
        {
            return;
        }

        ImplDecl impl = module.Impls[index];
        Line(IrPrinter.ImplIdentity(module, index));
        Type(impl.Type);
        Type(impl.Interface);
        for (int i = 0; i < impl.Methods.Count; i++)
        {
            ImplMethod method = module.ImplMethods[impl.Methods.Start + i];
            _unknown |= !method.TypeArgs.IsNone;
            Function(method.Function.Index);
        }
    }

    private void Intrinsic(Body body, Rvalue rvalue, SourceSpan span)
    {
        string name = module.Strings[rvalue.Aux];
        _usesBuild |= name.StartsWith(IrTyper.BuiltinPrefix, StringComparison.Ordinal) && name != IrTyper.BuiltinComptimeAllocatorIntrinsic;
        _unknown |= name == IrTyper.TypeInfoLocationIntrinsic;
        if (name != IrTyper.EmbedIntrinsic)
        {
            return;
        }

        Operand path = body.Operands[body.Args[rvalue.Args.Start].Index];
        if (path.Kind != OperandKind.Const || module.Constants[path.A] is not { Kind: ConstKind.Bytes } text)
        {
            _unknown = true;
            return;
        }

        try
        {
            GlobalId embedded = host.EmbeddedFile(Encoding.UTF8.GetString(module.Bytes[text.Bytes.Index]), span);
            if (!embedded.IsNone)
            {
                Global(embedded);
            }
        }
        catch (ComptimeError)
        {
            _unknown = true;
        }
    }

    private void Global(GlobalId id)
    {
        if (!_seenGlobals.Add(id.Index))
        {
            return;
        }

        GlobalDecl global = module.Globals[id.Index];
        Line($"global {module.Text(global.Key)} {IrPrinter.TypeText(module, global.Type)} {global.Mutable} {global.ThreadLocal} {global.Alignment} {global.Linkage}");
        Type(global.Type);
        if (computed.TryGetValue(id.Index, out string? identity))
        {
            Line(identity);
        }
        else if (pending(id) is { } initializer)
        {
            Function(initializer.Index);
        }
        else if (global.ComptimeInitializer is not null)
        {
            _unknown = true;
        }
        else if (!global.Initializer.IsNone)
        {
            ConstNode initial = module.Constants[global.Initializer.Index];
            Line(initial.Kind == ConstKind.Bytes
                ? "bytes " + Hash(module.Bytes[initial.Bytes.Index])
                : IrPrinter.ConstantText(module, global.Initializer));
            Constant(global.Initializer);
        }
    }

    private void Constant(ConstId id)
    {
        if (id.IsNone || !_seenConstants.Add(id.Index))
        {
            return;
        }

        ConstNode node = module.Constants[id.Index];
        Type(node.Type);
        switch (node.Kind)
        {
            case ConstKind.Type or ConstKind.Dyn:
                _unknown = true;
                break;
            case ConstKind.Function:
                Function((int)node.Value);
                break;
            case ConstKind.Address:
                Global(new GlobalId((int)node.Value));
                break;
            case ConstKind.Aggregate:
                foreach (int item in module.TypeLists[node.Items.Index])
                {
                    Constant(new ConstId(item));
                }

                break;
        }
    }

    private void Type(TypeId id)
    {
        if (id.IsNone || !_seenTypes.Add(id.Index))
        {
            return;
        }

        TypeNode node = module.Types[id.Index];
        switch (node.Kind)
        {
            case TypeKind.Ptr or TypeKind.Slice or TypeKind.Optional or TypeKind.Array:
                Type(new TypeId(node.A));
                break;
            case TypeKind.Result:
                Type(new TypeId(node.A));
                Type(new TypeId(node.B));
                break;
            case TypeKind.Fn or TypeKind.Closure:
                SigNode sig = module.Sigs[node.A];
                Type(sig.Return);
                foreach (int item in module.TypeLists[sig.Params.Index])
                {
                    Type(SigParam.Decode(item).Type);
                }

                break;
            case TypeKind.Struct:
                StructDecl structure = module.Structs[node.A];
                Line(IrPrinter.StructIdentity(module, new StructId(node.A)));
                for (int i = 0; i < structure.Fields.Count; i++)
                {
                    Type(module.Fields[structure.Fields.Start + i].Type);
                }

                break;
            case TypeKind.Enum:
                Line(IrPrinter.EnumIdentity(module, new EnumId(node.A)));
                break;
            case TypeKind.Dyn:
                Type(new TypeId(node.A));
                break;
            case TypeKind.Interface:
                InterfaceDecl declared = module.Interfaces[node.A];
                Line(IrPrinter.InterfaceIdentity(module, new InterfaceId(node.A)));
                for (int i = 0; i < declared.Methods.Count; i++)
                {
                    InterfaceMethod method = module.InterfaceMethods[declared.Methods.Start + i];
                    SigNode signature = module.Sigs[method.Sig.Index];
                    Type(signature.Return);
                    foreach (int item in module.TypeLists[signature.Params.Index])
                    {
                        Type(SigParam.Decode(item).Type);
                    }

                    if (!method.Default.IsNone)
                    {
                        Function(method.Default.Index);
                    }
                }

                break;
            case TypeKind.Union or TypeKind.ComptimeType or TypeKind.ComptimeTypeInfo:
                _unknown = true;
                break;
        }
    }
}
