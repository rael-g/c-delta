using CDelta.Ir;

namespace CDelta.Core.Comptime;

internal sealed class StaticAllocator(Module module, Target target)
{
    public const string Key = "synthetic:StaticAllocator";

    private const string InstanceKey = Key + ".Instance";
    private const string OutOfMemory = "OutOfMemory";
    private const string SelfName = "this";
    private const string MemoryName = "memory";
    private const string SizeName = "size";
    private const string AlignmentName = "alignment";

    private static readonly string[][] _parameterNames = [[SizeName, AlignmentName], [MemoryName, SizeName, AlignmentName], [MemoryName]];

    private enum Method
    {
        Alloc,
        Resize,
        Free,
    }

    private readonly ModuleBuilder _builder = new(module);

    public ConstId Constant(TypeId dyn)
    {
        int impl = module.Impls.FindIndex(candidate => module.Text(candidate.Key) == Key);
        if (impl < 0)
        {
            impl = Declare(dyn);
        }

        TypeId self = _builder.Pointer(module.Impls[impl].Type, TypeFlags.None);
        return _builder.DynConstant(dyn, impl, _builder.AddressConstant(self, module.GlobalsByKey[InstanceKey], 0));
    }

    private int Declare(TypeId dyn)
    {
        var contract = new TypeId(module.Types[dyn.Index].A);
        StructId structure = _builder.DeclareStruct(Key, Key, SourceSpan.None, Origin.Synthetic, [], StructLayoutKind.C, 0, 0, []);
        TypeId type = _builder.StructType(structure, []);
        new TypeLayouts(module, target).OfStruct(structure);
        _builder.DeclareGlobal(InstanceKey, InstanceKey, SourceSpan.None, Origin.Synthetic, type, false, false, _builder.AggregateConstant(type, []), LinkageKind.Internal, null);
        var methods = new List<ImplMethod>();
        foreach (Method method in Enum.GetValues<Method>())
        {
            (List<TypeId> parameters, TypeId result, InterfaceMethod declared) = IrTypes.InterfaceMethodSignature(module, contract, (int)method)!.Value;
            methods.Add(new ImplMethod(declared.Name, Function(method, type, parameters, result), TypeListId.None));
        }

        _builder.DeclareImpl(Key, type, contract, methods);
        return module.Impls.Count - 1;
    }

    private FunctionId Function(Method method, TypeId type, List<TypeId> parameters, TypeId result)
    {
        TypeId self = _builder.Pointer(type, TypeFlags.None);
        var declared = new List<ParamDecl> { new(module.Intern(SelfName), self, ParamMode.Ref) };
        string[] names = _parameterNames[(int)method];
        declared.AddRange(parameters.Select((parameter, i) => new ParamDecl(module.Intern(names[i]), parameter, ParamMode.Value)));
        string key = Key + "." + method;
        FunctionId id = _builder.DeclareFunction(key, key, SourceSpan.None, Origin.Synthetic, declared, false, result, CallConv.Default, LinkageKind.Internal, null, []);
        var body = new Body();
        var function = new FunctionBuilder(module, body);
        var locals = declared.Select(parameter => function.NewLocal(module.Text(parameter.Name), parameter.Type, LocalKind.Param, SourceSpan.None)).ToList();
        function.SetBlock(function.NewBlock());
        switch (method)
        {
            case Method.Alloc:
                Fail(function, result);
                break;
            case Method.Resize:
                Keep(function, result, locals[1], locals[2]);
                break;
            default:
                function.Return(OperandId.None, SourceSpan.None);
                break;
        }

        _builder.SetBody(id, body);
        return id;
    }

    private void Keep(FunctionBuilder function, TypeId result, LocalId memory, LocalId size)
    {
        TypeId length = _builder.Primitive(TypeKind.I32);
        TypeId wide = _builder.Primitive(TypeKind.USize);
        LocalId count = function.NewLocal(null, length, LocalKind.Temp, SourceSpan.None);
        function.Assign(function.LocalPlace(count), function.Len(function.LocalPlace(memory)), SourceSpan.None);
        LocalId held = function.NewLocal(null, wide, LocalKind.Temp, SourceSpan.None);
        function.Assign(function.LocalPlace(held), function.Cast(CastKind.IntInt, ArithMode.Wrap, function.Copy(function.LocalPlace(count)), wide), SourceSpan.None);
        LocalId same = function.NewLocal(null, _builder.Primitive(TypeKind.Bool), LocalKind.Temp, SourceSpan.None);
        function.Assign(function.LocalPlace(same), function.Binop(BinOp.Eq, ArithMode.Default, function.Copy(function.LocalPlace(held)), function.Copy(function.LocalPlace(size))), SourceSpan.None);
        BlockId kept = function.NewBlock();
        BlockId refused = function.NewBlock();
        function.Branch(function.Copy(function.LocalPlace(same)), kept, refused, SourceSpan.None);
        function.SetBlock(kept);
        LocalId success = function.NewLocal(null, result, LocalKind.Temp, SourceSpan.None);
        function.Assign(function.LocalPlace(success), function.ResultOk(result, function.Copy(function.LocalPlace(memory))), SourceSpan.None);
        function.Return(function.Copy(function.LocalPlace(success)), SourceSpan.None);
        function.SetBlock(refused);
        Fail(function, result);
    }

    private void Fail(FunctionBuilder function, TypeId result)
    {
        var errors = new TypeId(module.Types[result.Index].B);
        LocalId failure = function.NewLocal(null, result, LocalKind.Temp, SourceSpan.None);
        function.Assign(function.LocalPlace(failure), function.ResultErr(result, function.Const(_builder.ErrorConstant(errors, OutOfMemory))), SourceSpan.None);
        function.Return(function.Copy(function.LocalPlace(failure)), SourceSpan.None);
    }
}
