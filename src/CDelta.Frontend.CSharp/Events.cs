using CDelta.Ir;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using TypeKind = CDelta.Ir.TypeKind;

namespace CDelta.Frontend.CSharp;

internal sealed class Events(CSharpFrontend frontend)
{
    private const string StorageName = "Std.EventStorage";
    private const string HandlersName = "EventHandlers";
    private const string NoHandlers = "event has no handlers";

    private readonly Dictionary<INamedTypeSymbol, FunctionId> _thunks = new(SymbolEqualityComparer.Default);
    private readonly Dictionary<FunctionId, INamedTypeSymbol> _delegates = [];

    public static bool IsFieldLike(IEventSymbol declared) =>
        declared is { IsAbstract: false, ContainingType.TypeKind: not Microsoft.CodeAnalysis.TypeKind.Interface }
        && declared.DeclaringSyntaxReferences is [{ } reference, ..]
        && reference.GetSyntax() is VariableDeclaratorSyntax;

    public static bool IsHandlers(ITypeSymbol? type) =>
        type is INamedTypeSymbol { Name: HandlersName, Arity: 1, ContainingNamespace: { Name: "Std", ContainingNamespace.IsGlobalNamespace: true } };

    private readonly HashSet<INamedTypeSymbol> _disposables = new(SymbolEqualityComparer.Default);
    private readonly Dictionary<FunctionId, INamedTypeSymbol> _disposers = [];

    public bool Owns(FunctionId function) => _delegates.ContainsKey(function) || _disposers.ContainsKey(function);

    public void EnsureDisposable(INamedTypeSymbol delegateType)
    {
        if (TypeMapper.AllTypeArguments(delegateType).Any(argument => argument is ITypeParameterSymbol)
            || delegateType.AllInterfaces.FirstOrDefault(contract => contract.SpecialType == SpecialType.System_IDisposable) is not { } disposable
            || !_disposables.Add(delegateType))
        {
            return;
        }

        Location location = delegateType.Locations.FirstOrDefault() ?? Location.None;
        Module module = frontend.Module;
        TypeId self = frontend.Types.Map(delegateType, location);
        TypeId contract = frontend.Types.InterfaceType(disposable, location);
        string name = frontend.KeyFor(delegateType) + "." + nameof(IDisposable.Dispose);
        FunctionId id = frontend.Builder.DeclareFunction(
            name,
            name,
            SourceSpan.None,
            Origin.Synthetic,
            [new ParamDecl(module.Intern("this"), frontend.Builder.Pointer(self, TypeFlags.Const), ParamMode.Value)],
            false,
            frontend.Builder.Primitive(TypeKind.Void),
            CallConv.Default,
            LinkageKind.Internal,
            null,
            [],
            ParamMode.Value);
        frontend.ReserveSymbol();
        _disposers.Add(id, delegateType);
        frontend.Builder.DeclareImpl(
            name + ":" + IrPrinter.TypeText(module, contract),
            self,
            contract,
            [new ImplMethod(module.Intern(nameof(IDisposable.Dispose)), id, TypeListId.None)]);
    }

    public OperandId MakeHandlers(FunctionBuilder builder, INamedTypeSymbol delegateType, OperandId context, Compilation compilation, Location location, SourceSpan span)
    {
        List<TypeId> arguments = TypeArguments(delegateType, location);
        TypeId type = frontend.Types.Map(delegateType, location);
        return Temporary(builder, type, builder.ClosureMake(Thunk(delegateType, compilation, location), context, arguments), span);
    }

    public OperandId Marker(FunctionBuilder builder, INamedTypeSymbol delegateType, Compilation compilation, Location location, SourceSpan span) =>
        MakeHandlers(builder, delegateType, builder.Const(frontend.Builder.NullConstant(frontend.Closures.ContextType())), compilation, location, span);

    public void Call(FunctionBuilder builder, string method, INamedTypeSymbol delegateType, IReadOnlyList<OperandId> arguments, Compilation compilation, Location location, SourceSpan span)
    {
        FunctionId callee = Helper(method, compilation)!.Value;
        builder.CallStatement(builder.CallDirect(callee, arguments, [frontend.Types.Map(delegateType, location)]), span);
    }

    public bool Available(Compilation compilation) => compilation.GetTypeByMetadataName(StorageName) is not null;

    private FunctionId? Helper(string method, Compilation compilation) =>
        compilation.GetTypeByMetadataName(StorageName) is { } storage
            ? frontend.Declare(storage.GetMembers(method).OfType<IMethodSymbol>().Single())
            : null;

    private List<TypeId> TypeArguments(INamedTypeSymbol delegateType, Location location)
    {
        var arguments = new List<TypeId>();
        foreach (ITypeSymbol argument in TypeMapper.AllTypeArguments(delegateType))
        {
            frontend.Primitives.Ensure(argument);
            arguments.Add(frontend.Types.Map(argument, location));
        }

        return arguments;
    }

    private FunctionId Thunk(INamedTypeSymbol delegateType, Compilation compilation, Location location)
    {
        INamedTypeSymbol definition = delegateType.OriginalDefinition;
        if (_thunks.TryGetValue(definition, out FunctionId existing))
        {
            return existing;
        }

        IMethodSymbol invoke = definition.DelegateInvokeMethod!;
        Module module = frontend.Module;
        var parameters = new List<ParamDecl>
        {
            new(module.Intern("ctx"), frontend.Closures.ContextType(), ParamMode.Value),
            new(module.Intern("word"), frontend.Builder.Primitive(TypeKind.U64), ParamMode.Value),
        };
        foreach (IParameterSymbol parameter in invoke.Parameters)
        {
            parameters.Add(new ParamDecl(module.Intern(parameter.Name), frontend.Types.ParameterType(parameter, location), TypeMapper.ModeOf(parameter.RefKind)));
        }

        string key = frontend.KeyFor(definition) + "/handlers";
        FunctionId id = frontend.Builder.DeclareFunction(
            key,
            key,
            frontend.SpanOf(location),
            Origin.Synthetic,
            parameters,
            false,
            frontend.Types.ReferenceType(frontend.Types.Map(invoke.ReturnType, location), invoke.RefKind),
            CallConv.Default,
            LinkageKind.Internal,
            null,
            []);
        frontend.Builder.SetTypeParams(id, [.. TypeMapper.AllTypeParameters(definition).Select(parameter => parameter.Name)]);
        frontend.ReserveSymbol();
        _thunks.Add(definition, id);
        _delegates.Add(id, definition);
        _compilations.Add(id, compilation);
        return id;
    }

    private readonly Dictionary<FunctionId, Compilation> _compilations = [];

    public Body Lower(FunctionId function) => _delegates.ContainsKey(function) ? LowerThunk(function) : LowerDisposer(function);

    private Body LowerDisposer(FunctionId function)
    {
        INamedTypeSymbol delegateType = _disposers[function];
        Compilation compilation = frontend.Compilation;
        var body = new Body();
        var builder = new FunctionBuilder(frontend.Module, body);
        TypeId self = frontend.Types.Map(delegateType, Location.None);
        LocalId receiver = builder.NewLocal("this", frontend.Builder.Pointer(self, TypeFlags.Const), LocalKind.Param, SourceSpan.None);
        builder.SetBlock(builder.NewBlock());
        if (Available(compilation))
        {
            OperandId held = builder.Copy(builder.DerefPlace(receiver));
            OperandId marker = Marker(builder, delegateType, compilation, Location.None, SourceSpan.None);
            Call(builder, "Dispose", delegateType, [held, marker], compilation, Location.None, SourceSpan.None);
        }

        builder.Return(OperandId.None, SourceSpan.None);
        return body;
    }

    private Body LowerThunk(FunctionId thunk)
    {
        INamedTypeSymbol definition = _delegates[thunk];
        Compilation compilation = _compilations[thunk];
        Location location = definition.Locations.FirstOrDefault() ?? Location.None;
        Module module = frontend.Module;
        FunctionDecl declaration = module.Functions[thunk.Index];
        SourceSpan span = declaration.Span;
        var body = new Body();
        var builder = new FunctionBuilder(module, body);
        var locals = new List<LocalId>();
        for (int i = 0; i < declaration.Params.Count; i++)
        {
            ParamDecl parameter = module.Params[declaration.Params.Start + i];
            locals.Add(builder.NewLocal(module.Text(parameter.Name), parameter.Type, LocalKind.Param, span));
        }

        IMethodSymbol invoke = definition.DelegateInvokeMethod!;
        TypeId closure = frontend.Types.Map(definition, location);
        TypeId boolean = frontend.Builder.Primitive(TypeKind.Bool);
        TypeId integer = frontend.Builder.Primitive(TypeKind.I32);
        bool returns = module.Types[declaration.Return.Index].Kind != TypeKind.Void;
        LocalId result = returns ? builder.NewLocal(null, declaration.Return, LocalKind.Temp, span) : LocalId.None;
        TypeId counter = frontend.Builder.Primitive(TypeKind.I64);
        LocalId version = builder.NewLocal(null, counter, LocalKind.Temp, span);
        LocalId index = builder.NewLocal(null, integer, LocalKind.Temp, span);
        LocalId handler = builder.NewLocal(null, closure, LocalKind.Temp, span);
        BlockId entry = builder.NewBlock();
        BlockId test = builder.NewBlock();
        BlockId call = builder.NewBlock();
        BlockId done = builder.NewBlock();
        builder.SetBlock(entry);
        for (int i = 0; i < invoke.Parameters.Length; i++)
        {
            if (invoke.Parameters[i].RefKind == RefKind.Out)
            {
                PlaceId target = builder.DerefPlace(locals[i + IrTypes.ContextParameters]);
                builder.Assign(target, builder.Use(builder.Const(frontend.ZeroConstant(IrTyper.OfPlace(module, body, target)))), span);
            }
        }

        if (returns)
        {
            builder.Assign(builder.LocalPlace(result), builder.Use(builder.Const(frontend.ZeroConstant(declaration.Return))), span);
        }

        builder.Assign(
            builder.LocalPlace(version),
            builder.CallDirect(Helper("Enter", compilation)!.Value, [builder.Copy(builder.LocalPlace(locals[0]))], [closure]),
            span);
        builder.Assign(builder.LocalPlace(index), builder.Use(builder.Const(frontend.Builder.IntConstant(integer, 0))), span);
        builder.Goto(test, span);
        builder.SetBlock(test);
        OperandId cursor = Temporary(builder, frontend.Builder.Pointer(integer, TypeFlags.None), builder.Addr(builder.LocalPlace(index), true), span);
        OperandId slot = Temporary(builder, frontend.Builder.Pointer(closure, TypeFlags.None), builder.Addr(builder.LocalPlace(handler), true), span);
        OperandId more = Temporary(
            builder,
            boolean,
            builder.CallDirect(
                Helper("Next", compilation)!.Value,
                [builder.Copy(builder.LocalPlace(locals[0])), builder.Copy(builder.LocalPlace(version)), cursor, slot],
                [closure]),
            span);
        builder.Branch(more, call, done, span);
        builder.SetBlock(call);
        RvalueId invoked = builder.CallClosure(
            builder.Copy(builder.LocalPlace(handler)),
            [.. locals.Skip(IrTypes.ContextParameters).Select(local => builder.Copy(builder.LocalPlace(local)))]);
        if (returns)
        {
            builder.Assign(builder.LocalPlace(result), invoked, span);
        }
        else
        {
            builder.CallStatement(invoked, span);
        }

        builder.Goto(test, span);
        builder.SetBlock(done);
        builder.CallStatement(builder.CallDirect(Helper("Leave", compilation)!.Value, [builder.Copy(builder.LocalPlace(locals[0]))], [closure]), span);
        builder.Return(returns ? builder.Copy(builder.LocalPlace(result)) : OperandId.None, span);
        return body;
    }

    public Body LowerAccessor(FunctionId function, IMethodSymbol accessor)
    {
        var declared = (IEventSymbol)accessor.AssociatedSymbol!;
        var delegateType = (INamedTypeSymbol)declared.Type;
        Location location = declared.Locations.FirstOrDefault() ?? Location.None;
        Compilation compilation = frontend.ModelOf(declared.DeclaringSyntaxReferences[0].SyntaxTree).Compilation;
        Module module = frontend.Module;
        FunctionDecl declaration = module.Functions[function.Index];
        SourceSpan span = declaration.Span;
        var body = new Body();
        var builder = new FunctionBuilder(module, body);
        var locals = new List<LocalId>();
        for (int i = 0; i < declaration.Params.Count; i++)
        {
            ParamDecl parameter = module.Params[declaration.Params.Start + i];
            locals.Add(builder.NewLocal(module.Text(parameter.Name), parameter.Type, LocalKind.Param, span));
        }

        builder.SetBlock(builder.NewBlock());
        if (!Available(compilation))
        {
            if (accessor.MethodKind == MethodKind.EventAdd)
            {
                builder.Panic(builder.Const(frontend.Builder.BytesConstant(frontend.Builder.SliceOf(frontend.Builder.Primitive(TypeKind.U8), true), System.Text.Encoding.UTF8.GetBytes(NoHandlers))), span);
            }
            else
            {
                builder.Return(OperandId.None, span);
            }

            return body;
        }

        PlaceId held = declared.IsStatic
            ? builder.GlobalPlace(frontend.DeclareEventGlobal(declared), TypeArguments(declared.ContainingType, location) is { Count: > 0 } owner ? owner : null)
            : builder.Project(builder.DerefPlace(locals[0]), ProjectionKind.Field, frontend.Types.EventFieldIndex(declared.ContainingType, declared));
        OperandId current = builder.Copy(held);
        OperandId marker = Marker(builder, delegateType, compilation, location, span);
        OperandId handler = builder.Copy(builder.LocalPlace(locals[^1]));
        Call(builder, accessor.MethodKind == MethodKind.EventAdd ? "Add" : "Remove", delegateType, [current, marker, handler], compilation, location, span);
        builder.Return(OperandId.None, span);
        return body;
    }

    private static OperandId Temporary(FunctionBuilder builder, TypeId type, RvalueId value, SourceSpan span)
    {
        LocalId local = builder.NewLocal(null, type, LocalKind.Temp, span);
        builder.Assign(builder.LocalPlace(local), value, span);
        return builder.Copy(builder.LocalPlace(local));
    }
}
