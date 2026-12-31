using System.Collections.Immutable;
using CDelta.Core.Comptime;
using CDelta.Diagnostics;
using CDelta.Ir;

namespace CDelta.Core;

public sealed partial class Instantiator
{
    private const string ThunkSuffix = "/thunk";
    private const string ContextName = "ctx";
    private const string WordName = "word";
    private const string ConstructorName = ".ctor";
    private const string UnboundMethod = "the signature of the method does not match the delegate";

    private readonly Dictionary<StructId, List<(FunctionId Source, ReflectedMethod Method)>> _methods = [];
    private readonly Dictionary<InterfaceId, List<ReflectedMethod>> _interfaceMethods = [];
    private readonly Dictionary<TypeId, List<ReflectedMethod>> _genericMethods = [];
    private readonly Dictionary<StructId, List<ReflectedMethod>> _constructors = [];
    private readonly Dictionary<string, FunctionId> _bound = [];
    private readonly List<(FunctionId Source, IReadOnlyList<TypeId> Arguments)> _implementing = [];
    private readonly HashSet<SourceSpan> _unbound = [];

    IReadOnlyList<ReflectedMethod> IComptimeHost.MethodsOf(StructId structure)
    {
        _reflections++;
        return [.. Listed(structure).Select(entry => entry.Method)];
    }

    IReadOnlyList<ReflectedMethod> IComptimeHost.InterfaceMethodsOf(InterfaceId contract)
    {
        _reflections++;
        if (!_interfaceMethods.TryGetValue(contract, out List<ReflectedMethod>? known))
        {
            known = [];
            if (_remap.InterfaceInstances.TryGetValue(contract, out (InterfaceId Source, IReadOnlyList<TypeId> Arguments) origin))
            {
                known.AddRange(_provider.Methods(origin.Source).Select(method => Reflect(method, origin.Arguments)));
            }

            _interfaceMethods.Add(contract, known);
        }

        return known;
    }

    IReadOnlyList<TypeId> IComptimeHost.InterfaceArgumentsOf(InterfaceId contract)
    {
        _reflections++;
        return _remap.InterfaceInstances.TryGetValue(contract, out (InterfaceId Source, IReadOnlyList<TypeId> Arguments) origin) ? origin.Arguments : [];
    }

    IReadOnlyList<TypeId> IComptimeHost.InterfacesOf(TypeId type)
    {
        _reflections++;
        TypeNode node = _destination.Types[type.Index];
        if (node.Kind == TypeKind.Dyn)
        {
            node = _destination.Types[node.A];
        }

        IEnumerable<TypeId> declared;
        IdRange parameters;
        IReadOnlyList<TypeId> arguments;
        if (node.Kind == TypeKind.Struct && _remap.Origin(new StructId(node.A)) is { } structure)
        {
            declared = _provider.Interfaces(structure);
            parameters = _source.Structs[structure.Index].TypeParams;
            arguments = ((IComptimeHost)this).TypeArgumentsOf(new StructId(node.A));
        }
        else if (node.Kind == TypeKind.Interface && _remap.InterfaceInstances.TryGetValue(new InterfaceId(node.A), out (InterfaceId Source, IReadOnlyList<TypeId> Arguments) contract))
        {
            InterfaceDecl declaration = _source.Interfaces[contract.Source.Index];
            declared = Enumerable.Range(declaration.Bases.Start, declaration.Bases.Count).Select(index => _source.InterfaceBases[index]);
            parameters = declaration.TypeParams;
            arguments = contract.Arguments;
        }
        else
        {
            return [];
        }

        Dictionary<int, TypeId>? saved = _remap.Bindings;
        var bindings = new Dictionary<int, TypeId>();
        for (int i = 0; i < Math.Min(parameters.Count, arguments.Count); i++)
        {
            bindings[_source.TypeParams[parameters.Start + i].Index] = arguments[i];
        }

        _remap.Bindings = bindings;
        List<TypeId> mapped = [.. declared.Select(contract => _builder.DynOf(_remap.Type(contract)))];
        _remap.Bindings = saved;
        return mapped;
    }

    IReadOnlyList<ReflectedMethod> IComptimeHost.GenericMethodsOf(TypeId type)
    {
        _reflections++;
        if (_genericMethods.TryGetValue(type, out List<ReflectedMethod>? known))
        {
            return known;
        }

        TypeNode node = _destination.Types[type.Index];
        known = [];
        if (node.Kind == TypeKind.Struct && _remap.Origin(new StructId(node.A)) is { } structure)
        {
            IReadOnlyList<TypeId> arguments = ((IComptimeHost)this).TypeArgumentsOf(new StructId(node.A));
            known.AddRange(_provider.GenericMethods(structure).Select(method => Reflect(method, arguments)));
        }
        else if (node.Kind == TypeKind.Interface && _remap.InterfaceInstances.TryGetValue(new InterfaceId(node.A), out (InterfaceId Source, IReadOnlyList<TypeId> Arguments) contract))
        {
            known.AddRange(_provider.GenericMethods(contract.Source).Select(method => Reflect(method, contract.Arguments)));
        }

        _genericMethods.Add(type, known);
        return known;
    }

    IReadOnlyList<ReflectedProperty> IComptimeHost.PropertiesOf(TypeId type)
    {
        _reflections++;
        TypeNode node = _destination.Types[type.Index];
        if (node.Kind == TypeKind.Struct && _remap.Origin(new StructId(node.A)) is { } structure)
        {
            return ReflectProperties(_provider.Properties(structure), ((IComptimeHost)this).TypeArgumentsOf(new StructId(node.A)));
        }

        return node.Kind == TypeKind.Interface && _remap.InterfaceInstances.TryGetValue(new InterfaceId(node.A), out (InterfaceId Source, IReadOnlyList<TypeId> Arguments) contract)
            ? ReflectProperties(_provider.Properties(contract.Source), contract.Arguments)
            : [];
    }

    IReadOnlyList<int> IComptimeHost.FieldVisibilityOf(StructId structure)
    {
        _reflections++;
        return _remap.Origin(structure) is { } origin ? _provider.FieldVisibility(origin) : [];
    }

    private List<ReflectedProperty> ReflectProperties(ImmutableArray<int> listed, IReadOnlyList<TypeId> typeArguments)
    {
        var found = new List<ReflectedProperty>();
        for (int i = 0; i + 1 < listed.Length; i += 2)
        {
            int flags = listed[i + 1];
            ReflectedMethod declared = Reflect(new FunctionId(listed[i]), typeArguments) with { Visibility = (MemberVisibility)(flags & PropertyFlags.VisibilityMask) };
            found.Add(new ReflectedProperty(declared, (flags & PropertyFlags.Getter) != 0, (flags & PropertyFlags.Setter) != 0));
        }

        return found;
    }

    IReadOnlyList<ReflectedMethod> IComptimeHost.ConstructorsOf(StructId structure)
    {
        _reflections++;
        if (_constructors.TryGetValue(structure, out List<ReflectedMethod>? known))
        {
            return known;
        }

        known = [];
        if (_remap.Origin(structure) is { } origin)
        {
            IReadOnlyList<TypeId> arguments = ((IComptimeHost)this).TypeArgumentsOf(structure);
            TypeId built = _builder.StructType(structure);
            known.AddRange(_provider.Constructors(origin).Select(constructor => Reflect(constructor, arguments) with { Name = ConstructorName, Return = built }));
        }

        _constructors.Add(structure, known);
        return known;
    }

    IReadOnlyList<(int Index, ReflectedMethod Method)>? IComptimeHost.Implementation(TypeId type, TypeId contract)
    {
        _reflections++;
        TypeNode wanted = _destination.Types[contract.Index];
        if (wanted.Kind == TypeKind.Dyn)
        {
            wanted = _destination.Types[wanted.A];
        }

        if (wanted.Kind != TypeKind.Interface || !TryFindImpl(type, wanted, out ImplDecl impl, out Dictionary<int, TypeId> bindings))
        {
            return null;
        }

        InterfaceDecl declaration = _source.Interfaces[SourceInterface(_destination.Text(_destination.Interfaces[wanted.A].Key))];
        var found = new List<(int Index, ReflectedMethod Method)>();
        for (int i = 0; i < declaration.Methods.Count; i++)
        {
            string name = _source.Text(_source.InterfaceMethods[declaration.Methods.Start + i].Name);
            if (ImplementingMethod(impl, bindings, name) is not { } method)
            {
                continue;
            }

            _implementing.Add((method.Function, method.Arguments));
            found.Add((-_implementing.Count, Reflect(method.Function, method.Arguments)));
        }

        return found;
    }

    void IComptimeHost.Unbound(SourceSpan span)
    {
        _reflections++;
        _unbound.Add(span);
    }

    FunctionId IComptimeHost.Bind(StructId declaring, int method, TypeId delegateType, SourceSpan span)
    {
        _reflections++;
        Dictionary<int, TypeId>? saved = _remap.Bindings;
        int depth = _depth;
        (FunctionId source, IReadOnlyList<TypeId> typeArguments) = method < 0
            ? _implementing[-method - 1]
            : (Listed(declaring)[method].Source, ((IComptimeHost)this).TypeArgumentsOf(declaring));
        ReflectedMethod reflected = method < 0 ? Reflect(source, typeArguments) : Listed(declaring)[method].Method;
        FunctionId target = reflected.Parameters.Any(parameter => parameter.IsComptime)
            ? throw new ComptimeError(DiagnosticCode.CD4011, UnboundMethod, span)
            : Reach(source, typeArguments);
        FunctionId thunk = Thunk(target, delegateType, span);
        DrainPending();
        _remap.Bindings = saved;
        _depth = depth;
        _usedComptime = true;
        return thunk;
    }

    private List<(FunctionId Source, ReflectedMethod Method)> Listed(StructId structure)
    {
        if (_methods.TryGetValue(structure, out List<(FunctionId Source, ReflectedMethod Method)>? known))
        {
            return known;
        }

        var listed = new List<(FunctionId Source, ReflectedMethod Method)>();
        if (_remap.Origin(structure) is { } origin)
        {
            IReadOnlyList<TypeId> typeArguments = ((IComptimeHost)this).TypeArgumentsOf(structure);
            listed.AddRange(_provider.Methods(origin).Select(method => (method, Reflect(method, typeArguments))));
        }

        _methods.Add(structure, listed);
        return listed;
    }

    private ReflectedMethod Reflect(FunctionId method, IReadOnlyList<TypeId> typeArguments)
    {
        FunctionDecl declaration = _source.Functions[method.Index];
        Dictionary<int, TypeId>? saved = _remap.Bindings;
        var bindings = new Dictionary<int, TypeId>();
        for (int i = 0; i < declaration.TypeParams.Count; i++)
        {
            StringId parameter = _source.TypeParams[declaration.TypeParams.Start + i];
            bindings[parameter.Index] = i < typeArguments.Count ? typeArguments[i] : _builder.Unknown(_source.Text(parameter));
        }

        _remap.Bindings = bindings;
        bool isStatic = declaration.Params.Count == 0 || _source.Text(_source.Params[declaration.Params.Start].Name) != "this";
        var parameters = new List<ReflectedParameter>();
        for (int i = isStatic ? 0 : 1; i < declaration.Params.Count; i++)
        {
            ParamDecl parameter = _source.Params[declaration.Params.Start + i];
            parameters.Add(new ReflectedParameter(_source.Text(parameter.Name), Referred(_remap.Type(parameter.Type), parameter.Mode), parameter.Mode, parameter.Comptime, _remap.CopyAttributes(parameter.Attributes)));
        }

        string name = _source.Text(declaration.Name);
        var reflected = new ReflectedMethod(
            name[(name.LastIndexOf('.') + 1)..],
            isStatic,
            Referred(_remap.Type(declaration.Return), declaration.ReturnMode),
            parameters,
            _remap.CopyAttributes(declaration.Attributes),
            declaration.Span)
        {
            Visibility = _provider.Visibility(method),
            ReturnsRef = declaration.ReturnMode != ParamMode.Value,
        };
        _remap.Bindings = saved;
        return reflected;
    }

    private TypeId Referred(TypeId type, ParamMode mode) =>
        mode == ParamMode.Value ? type : new TypeId(_destination.Types[type.Index].A);

    private FunctionId Thunk(FunctionId target, TypeId delegateType, SourceSpan span)
    {
        TypeNode node = _destination.Types[delegateType.Index];
        FunctionDecl method = _destination.Functions[target.Index];
        if (node.Kind != TypeKind.Closure)
        {
            throw new ComptimeError(DiagnosticCode.CD4011, UnboundMethod, span);
        }

        SigNode sig = _destination.Sigs[node.A];
        SigParam[] expected = [.. _destination.TypeLists[sig.Params.Index].Select(SigParam.Decode)];
        bool matches = sig.Return == method.Return && sig.ReturnMode == method.ReturnMode && expected.Length == method.Params.Count;
        bool converts = false;
        for (int i = 0; matches && i < expected.Length; i++)
        {
            ParamDecl parameter = _destination.Params[method.Params.Start + i];
            if (expected[i].Type == parameter.Type && expected[i].Mode == parameter.Mode)
            {
                continue;
            }

            converts = true;
            matches = expected[i].Mode == ParamMode.Value && parameter.Mode != ParamMode.Value && IsVoidPointer(expected[i].Type);
        }

        if (!matches)
        {
            throw new ComptimeError(DiagnosticCode.CD4011, UnboundMethod, span);
        }

        string key = _destination.Text(method.Key) + ThunkSuffix + (converts ? "<" + IrPrinter.TypeText(_destination, delegateType) + ">" : string.Empty);
        if (_bound.TryGetValue(key, out FunctionId existing))
        {
            return existing;
        }

        FunctionId thunk = DeclareThunk(key, target, expected, method);
        _bound.Add(key, thunk);
        return thunk;
    }

    private bool IsVoidPointer(TypeId type) =>
        _destination.Types[type.Index] is { Kind: TypeKind.Ptr } pointer && _destination.Types[pointer.A].Kind == TypeKind.Void;

    private FunctionId DeclareThunk(string key, FunctionId target, SigParam[] expected, FunctionDecl method)
    {
        TypeId context = _builder.Pointer(_builder.Primitive(TypeKind.Void), TypeFlags.Nullable | TypeFlags.Many);
        var parameters = new List<ParamDecl>
        {
            new(_destination.Intern(ContextName), context, ParamMode.Value),
            new(_destination.Intern(WordName), _builder.Primitive(TypeKind.U64), ParamMode.Value),
        };
        for (int i = 0; i < expected.Length; i++)
        {
            parameters.Add(new ParamDecl(_destination.Params[method.Params.Start + i].Name, expected[i].Type, expected[i].Mode));
        }

        FunctionId thunk = _builder.DeclareFunction(key, key, method.Span, method.Origin, parameters, false, method.Return, CallConv.Default, LinkageKind.Internal, null, [], method.ReturnMode);
        var body = new Body();
        var function = new FunctionBuilder(_destination, body);
        var locals = parameters.Select(parameter => function.NewLocal(_destination.Text(parameter.Name), parameter.Type, LocalKind.Param, method.Span)).ToList();
        function.SetBlock(function.NewBlock());
        var arguments = new List<OperandId>();
        for (int i = 0; i < expected.Length; i++)
        {
            TypeId wanted = _destination.Params[method.Params.Start + i].Type;
            OperandId passed = function.Copy(function.LocalPlace(locals[i + IrTypes.ContextParameters]));
            if (wanted != expected[i].Type)
            {
                LocalId converted = function.NewLocal(null, wanted, LocalKind.Temp, method.Span);
                function.Assign(function.LocalPlace(converted), function.Cast(CastKind.PtrPtr, ArithMode.Default, passed, wanted), method.Span);
                passed = function.Copy(function.LocalPlace(converted));
            }

            arguments.Add(passed);
        }

        RvalueId call = function.CallDirect(target, arguments);
        if (_destination.Types[method.Return.Index].Kind == TypeKind.Void)
        {
            function.CallStatement(call, method.Span);
            function.Return(OperandId.None, method.Span);
        }
        else
        {
            LocalId result = function.NewLocal(null, method.Return, LocalKind.Temp, method.Span);
            function.Assign(function.LocalPlace(result), call, method.Span);
            function.Return(function.Copy(function.LocalPlace(result)), method.Span);
        }

        _builder.SetBody(thunk, body);
        return thunk;
    }
}
