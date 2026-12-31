using CDelta.Ir;
using Microsoft.CodeAnalysis;
using TypeKind = CDelta.Ir.TypeKind;

namespace CDelta.Frontend.CSharp;

internal sealed class PrimitiveImpls(CSharpFrontend frontend)
{
    private const int AdditiveIdentity = 0;
    private const int MultiplicativeIdentity = 1;
    private const string CompareToMethod = "CompareTo";
    private const string EqualsMethod = "Equals";
    private const ulong HalfOneBits = 0x3C00;

    private static readonly Dictionary<string, BinOp> _operators = new()
    {
        ["op_Addition"] = BinOp.Add,
        ["op_Subtraction"] = BinOp.Sub,
        ["op_Multiply"] = BinOp.Mul,
        ["op_Division"] = BinOp.Div,
        ["op_CheckedAddition"] = BinOp.Add,
        ["op_CheckedSubtraction"] = BinOp.Sub,
        ["op_CheckedMultiply"] = BinOp.Mul,
        ["op_CheckedDivision"] = BinOp.Div,
        ["op_Equality"] = BinOp.Eq,
        ["op_Inequality"] = BinOp.Ne,
        ["op_LessThan"] = BinOp.Lt,
        ["op_LessThanOrEqual"] = BinOp.Le,
        ["op_GreaterThan"] = BinOp.Gt,
        ["op_GreaterThanOrEqual"] = BinOp.Ge,
    };

    private static readonly Dictionary<string, int> _constants = new()
    {
        ["get_Zero"] = AdditiveIdentity,
        ["get_AdditiveIdentity"] = AdditiveIdentity,
        ["get_One"] = MultiplicativeIdentity,
        ["get_MultiplicativeIdentity"] = MultiplicativeIdentity,
    };

    private readonly HashSet<string> _declared = [];
    private readonly Dictionary<FunctionId, Synthesis> _bodies = [];

    private sealed record Synthesis(string Member, TypeId Result, IReadOnlyList<(string Name, TypeId Type)> Parameters);

    public bool Owns(FunctionId function) => _bodies.ContainsKey(function);

    public void Ensure(ITypeSymbol type)
    {
        if (type is INamedTypeSymbol { IsGenericType: true } generic)
        {
            foreach (ITypeSymbol argument in generic.TypeArguments)
            {
                Ensure(argument);
            }
        }

        if (type is INamedTypeSymbol { TypeKind: Microsoft.CodeAnalysis.TypeKind.Delegate } delegateType)
        {
            frontend.Events.EnsureDisposable(delegateType);
        }

        if (type is not INamedTypeSymbol { TypeKind: Microsoft.CodeAnalysis.TypeKind.Struct } primitive
            || primitive.SpecialType == SpecialType.None
                && TypeMapper.CorelibNumberKind(primitive) is null
            || primitive.AllInterfaces.IsEmpty
            || !_declared.Add(primitive.Name))
        {
            return;
        }

        Declare(primitive);
    }

    public Body Lower(FunctionId function)
    {
        Synthesis synthesis = _bodies[function];
        Module module = frontend.Module;
        var body = new Body();
        var builder = new FunctionBuilder(module, body);
        var arguments = new List<OperandId>();
        foreach ((string name, TypeId type) in synthesis.Parameters)
        {
            arguments.Add(builder.Copy(builder.LocalPlace(builder.NewLocal(name, type, LocalKind.Param, SourceSpan.None))));
        }

        builder.SetBlock(builder.NewBlock());
        if (synthesis.Member == CompareToMethod)
        {
            Compare(builder, synthesis);
            return body;
        }

        if (synthesis.Member == EqualsMethod)
        {
            Equate(builder, synthesis);
            return body;
        }

        RvalueId value = _operators.TryGetValue(synthesis.Member, out BinOp op)
            ? builder.Binop(op, ArithMode.Default, arguments[0], arguments[1])
            : builder.Use(builder.Const(Constant(synthesis.Result, _constants[synthesis.Member])));
        LocalId result = builder.NewLocal(null, synthesis.Result, LocalKind.Temp, SourceSpan.None);
        builder.Assign(builder.LocalPlace(result), value, SourceSpan.None);
        builder.Return(builder.Copy(builder.LocalPlace(result)), SourceSpan.None);
        return body;
    }

    private void Compare(FunctionBuilder builder, Synthesis synthesis)
    {
        Module module = frontend.Module;
        TypeId self = synthesis.Parameters[1].Type;
        TypeKind kind = module.Types[self.Index].Kind;
        PlaceId left = builder.DerefPlace(new LocalId(0));
        PlaceId right = builder.LocalPlace(new LocalId(1));
        if (kind is TypeKind.I8 or TypeKind.U8 or TypeKind.I16 or TypeKind.U16)
        {
            OperandId wideLeft = Temporary(builder, synthesis.Result, builder.Cast(CastKind.IntInt, ArithMode.Wrap, builder.Copy(left), synthesis.Result));
            OperandId wideRight = Temporary(builder, synthesis.Result, builder.Cast(CastKind.IntInt, ArithMode.Wrap, builder.Copy(right), synthesis.Result));
            builder.Return(Temporary(builder, synthesis.Result, builder.Binop(BinOp.Sub, ArithMode.Wrap, wideLeft, wideRight)), SourceSpan.None);
            return;
        }

        bool isFloat = IrTypes.IsFloat(kind);
        TypeId boolean = frontend.Builder.Primitive(TypeKind.Bool);
        BlockId less = builder.NewBlock();
        BlockId notLess = builder.NewBlock();
        BlockId greater = builder.NewBlock();
        BlockId notGreater = builder.NewBlock();
        builder.Branch(Temporary(builder, boolean, builder.Binop(BinOp.Lt, ArithMode.Default, builder.Copy(left), builder.Copy(right))), less, notLess, SourceSpan.None);
        Answer(builder, less, synthesis.Result, -1);
        builder.SetBlock(notLess);
        builder.Branch(Temporary(builder, boolean, builder.Binop(BinOp.Gt, ArithMode.Default, builder.Copy(left), builder.Copy(right))), greater, notGreater, SourceSpan.None);
        Answer(builder, greater, synthesis.Result, 1);
        if (!isFloat)
        {
            Answer(builder, notGreater, synthesis.Result, 0);
            return;
        }

        BlockId equal = builder.NewBlock();
        BlockId unordered = builder.NewBlock();
        BlockId leftNan = builder.NewBlock();
        BlockId rightNan = builder.NewBlock();
        BlockId both = builder.NewBlock();
        BlockId only = builder.NewBlock();
        builder.SetBlock(notGreater);
        builder.Branch(Temporary(builder, boolean, builder.Binop(BinOp.Eq, ArithMode.Default, builder.Copy(left), builder.Copy(right))), equal, unordered, SourceSpan.None);
        Answer(builder, equal, synthesis.Result, 0);
        builder.SetBlock(unordered);
        builder.Branch(Temporary(builder, boolean, builder.Binop(BinOp.Ne, ArithMode.Default, builder.Copy(left), builder.Copy(left))), leftNan, rightNan, SourceSpan.None);
        Answer(builder, rightNan, synthesis.Result, 1);
        builder.SetBlock(leftNan);
        builder.Branch(Temporary(builder, boolean, builder.Binop(BinOp.Ne, ArithMode.Default, builder.Copy(right), builder.Copy(right))), both, only, SourceSpan.None);
        Answer(builder, both, synthesis.Result, 0);
        Answer(builder, only, synthesis.Result, -1);
    }

    private void Equate(FunctionBuilder builder, Synthesis synthesis)
    {
        PlaceId left = builder.DerefPlace(new LocalId(0));
        PlaceId right = builder.LocalPlace(new LocalId(1));
        TypeId boolean = synthesis.Result;
        BlockId equal = builder.NewBlock();
        BlockId unequal = builder.NewBlock();
        BlockId leftNan = builder.NewBlock();
        BlockId different = builder.NewBlock();
        OperandId Test(BinOp op, PlaceId a, PlaceId b) => Temporary(
            builder,
            boolean,
            builder.Binop(op, ArithMode.Default, builder.Copy(a), builder.Copy(b)));
        OperandId Truth(bool value) =>
            builder.Const(frontend.Builder.BoolConstant(boolean, value));

        builder.Branch(Test(BinOp.Eq, left, right), equal, unequal, SourceSpan.None);
        builder.SetBlock(equal);
        builder.Return(Truth(true), SourceSpan.None);
        builder.SetBlock(unequal);
        builder.Branch(Test(BinOp.Ne, left, left), leftNan, different, SourceSpan.None);
        builder.SetBlock(leftNan);
        builder.Return(Test(BinOp.Ne, right, right), SourceSpan.None);
        builder.SetBlock(different);
        builder.Return(Truth(false), SourceSpan.None);
    }

    private void Answer(FunctionBuilder builder, BlockId block, TypeId type, int value)
    {
        builder.SetBlock(block);
        builder.Return(builder.Const(frontend.Builder.IntConstant(type, value)), SourceSpan.None);
    }

    private static OperandId Temporary(FunctionBuilder builder, TypeId type, RvalueId value)
    {
        LocalId local = builder.NewLocal(null, type, LocalKind.Temp, SourceSpan.None);
        builder.Assign(builder.LocalPlace(local), value, SourceSpan.None);
        return builder.Copy(builder.LocalPlace(local));
    }

    private ConstId Constant(TypeId type, int value)
    {
        TypeKind kind = frontend.Module.Types[type.Index].Kind;
        return kind switch
        {
            TypeKind.F16 => frontend.Builder.FloatConstant(
                type,
                value == MultiplicativeIdentity ? HalfOneBits : 0),
            TypeKind.F32 => frontend.Builder.FloatConstant(type, BitConverter.SingleToUInt32Bits(value)),
            TypeKind.F64 => frontend.Builder.FloatConstant(type, BitConverter.DoubleToUInt64Bits(value)),
            _ => frontend.Builder.IntConstant(type, value),
        };
    }

    private void Declare(INamedTypeSymbol primitive)
    {
        Module module = frontend.Module;
        TypeId self = frontend.Types.Map(primitive, Location.None);
        foreach (INamedTypeSymbol contract in primitive.AllInterfaces)
        {
            var methods = new List<ImplMethod>();
            foreach (IMethodSymbol member in contract.GetMembers().OfType<IMethodSymbol>())
            {
                if (_operators.ContainsKey(member.Name) || _constants.ContainsKey(member.Name) || member.Name == CompareToMethod
                    || member.Name == EqualsMethod
                        && self == frontend.Builder.Primitive(TypeKind.F16))
                {
                    methods.Add(new ImplMethod(module.Intern(member.Name), Function(primitive, member), TypeListId.None));
                }
            }

            TypeId interfaceType = frontend.Types.InterfaceType(contract, Location.None);
            string key = primitive.Name + ":" + IrPrinter.TypeText(module, interfaceType);
            frontend.Builder.DeclareImpl(key, self, interfaceType, methods);
        }
    }

    private FunctionId Function(INamedTypeSymbol primitive, IMethodSymbol member)
    {
        Module module = frontend.Module;
        string name = primitive.Name + "." + member.Name;
        var parameters = new List<(string Name, TypeId Type)>();
        if (!member.IsStatic)
        {
            parameters.Add(("this", frontend.Builder.Pointer(frontend.Types.Map(primitive, Location.None), TypeFlags.Const)));
        }

        foreach (IParameterSymbol parameter in member.Parameters)
        {
            parameters.Add((parameter.Name, frontend.Types.Map(parameter.Type, Location.None)));
        }

        TypeId result = frontend.Types.Map(member.ReturnType, Location.None);
        FunctionId id = frontend.Builder.DeclareFunction(
            name,
            name,
            SourceSpan.None,
            Origin.Synthetic,
            [.. parameters.Select(p => new ParamDecl(module.Intern(p.Name), p.Type, ParamMode.Value))],
            false,
            result,
            CallConv.Default,
            LinkageKind.Internal,
            null,
            [],
            ParamMode.Value);
        frontend.ReserveSymbol();
        _bodies.Add(id, new Synthesis(member.Name, result, parameters));
        return id;
    }
}
