using System.Collections.Immutable;
using CDelta.Frontend.CSharp.Rules;
using CDelta.Ir;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.FlowAnalysis;
using Microsoft.CodeAnalysis.Operations;
using TypeKind = Microsoft.CodeAnalysis.TypeKind;

namespace CDelta.Frontend.CSharp;

internal sealed partial class BodyLowerer
{
    private readonly record struct Target(PlaceId Place, IPropertyReferenceOperation? Accessor, PlaceId? Receiver, OperandId? Current, PlaceId[] Checks);

    private readonly Dictionary<IOperation, PlaceId> _held = [];
    private readonly Dictionary<(ControlFlowGraph Cfg, CaptureId Id), Target> _targetCaptures = [];
    private readonly Dictionary<ControlFlowGraph, Dictionary<CaptureId, bool>> _writtenCaptures = [];

    private bool IsAccessorTarget(IOperation operation) => operation switch
    {
        IParenthesizedOperation parenthesized => IsAccessorTarget(parenthesized.Operand),
        IFlowCaptureReferenceOperation reference => _targetCaptures.ContainsKey((_cfg, reference.Id)),
        IPropertyReferenceOperation handled when IsHandleAccessor(handled) => true,
        IPropertyReferenceOperation { Property.RefKind: RefKind.None } property =>
            IsUserAccessor(property.Property) && (property.Property.SetMethod is not null || TypeMapper.BackingFieldOf(property.Property) is { IsStatic: false }),
        _ => false,
    };

    private Target TargetOf(IOperation operation)
    {
        switch (operation)
        {
            case IParenthesizedOperation parenthesized:
                return TargetOf(parenthesized.Operand);
            case IFlowCaptureReferenceOperation reference when _targetCaptures.TryGetValue((_cfg, reference.Id), out Target captured):
                return captured;
            case IPropertyReferenceOperation handled when IsHandleAccessor(handled):
                PlaceId handle = HandleValue(handled.Instance!);
                HoldArguments(handled);
                return new Target(default, handled, handle, null, []);
            case IPropertyReferenceOperation { Property.SetMethod: { } setter } property when IsAccessorTarget(property):
                PlaceId? receiver = Pin(property.Instance, setter);
                HoldArguments(property);
                return new Target(default, property, receiver, null, []);
            case IPropertyReferenceOperation property when IsAccessorTarget(property):
                IFieldSymbol storage = TypeMapper.BackingFieldOf(property.Property)!;
                int index = frontend.Types.FieldIndex(property.Property.ContainingType, storage);
                return Placed(() => _f.Project(PlaceOf(property.Instance!), ProjectionKind.Field, index));
            default:
                RequireWritable(operation);
                return Placed(() => PlaceOf(operation));
        }
    }

    private Target Placed(Func<PlaceId> place)
    {
        int mark = _checked.Count;
        PlaceId found = place();
        return new Target(found, null, null, null, [.. _checked.Skip(mark)]);
    }

    private void HoldArguments(IPropertyReferenceOperation property)
    {
        foreach (IArgumentOperation argument in property.Arguments)
        {
            if (argument.Parameter is not { RefKind: RefKind.None })
            {
                continue;
            }

            _held.Remove(argument.Value);
            SourceSpan span = SpanOf(argument.Value);
            _held[argument.Value] = _f.LocalPlace(Spill(Snapshot(LowerValue(argument.Value), span), span));
        }
    }

    private PlaceId? Pin(IOperation? instance, IMethodSymbol setter)
    {
        if (instance is null)
        {
            return null;
        }

        SourceSpan span = SpanOf(instance);
        RefKind? extension = setter.ContainingType.IsExtension ? setter.ContainingType.ExtensionParameter!.RefKind : null;
        if (extension == RefKind.None || instance.Type is { TypeKind: TypeKind.Interface } contract && !TypeMapper.IsUnion(contract))
        {
            return _f.LocalPlace(Spill(Snapshot(LowerValue(instance), span), span));
        }

        PlaceId place = PlaceOf(instance);
        bool mutable = extension is null or RefKind.Ref;
        TypeId pointer = _builder.Pointer(IrTyper.OfPlace(_module, _body, place), mutable ? TypeFlags.None : TypeFlags.Const);
        return _f.DerefPlace(Spill(Emit(pointer, _f.Addr(place, mutable), span), span));
    }

    private OperandId? CallAccessor(IPropertyReferenceOperation property, IMethodSymbol accessor, OperandId? assigned, PlaceId? receiver) =>
        CallAccessor(property, property.Instance, property.Arguments, accessor, assigned, receiver);

    private OperandId? CallAccessor(IOperation member, IOperation? instance, ImmutableArray<IArgumentOperation> arguments, IMethodSymbol accessor, OperandId? assigned, PlaceId? receiver)
    {
        SourceSpan span = SpanOf(member);
        if (instance is not null && receiver is { } pinned)
        {
            _held[instance] = pinned;
        }

        try
        {
            if (ConstrainedParameter(instance, accessor, member.Syntax) is { } parameter)
            {
                return LowerConstrainedCall(parameter, accessor, instance, arguments, assigned, span);
            }

            if (accessor.ContainingType.TypeKind == TypeKind.Interface && TypeMapper.IsUnion(instance?.Type))
            {
                return LowerUnionCall(instance!, accessor, arguments, assigned, span);
            }

            if (accessor.ContainingType.TypeKind == TypeKind.Interface && instance?.Type is { TypeKind: TypeKind.Interface })
            {
                return LowerDynCall(instance, accessor, arguments, assigned, member.Syntax, span);
            }

            frontend.Referenced(accessor, member.Syntax.GetLocation());
            return LowerDirectCall(accessor, instance, arguments, assigned, span);
        }
        finally
        {
            if (instance is not null)
            {
                _held.Remove(instance);
            }
        }
    }

    private PlaceId EventPlace(IEventReferenceOperation reference)
    {
        IEventSymbol declared = reference.Event;
        Location location = reference.Syntax.GetLocation();
        if (declared.IsStatic)
        {
            List<TypeId> owner = [.. TypeMapper.AllTypeArguments(declared.ContainingType).Select(argument => frontend.Types.Map(argument, location))];
            return _f.GlobalPlace(frontend.DeclareEventGlobal(declared), owner.Count > 0 ? owner : null);
        }

        int index = frontend.Types.EventFieldIndex(declared.ContainingType, declared);
        return _f.Project(PlaceOf(reference.Instance!), ProjectionKind.Field, index);
    }

    private void LowerEventAssignment(IEventAssignmentOperation assignment)
    {
        var reference = (IEventReferenceOperation)assignment.EventReference;
        IMethodSymbol accessor = assignment.Adds ? reference.Event.AddMethod! : reference.Event.RemoveMethod!;
        SourceSpan span = SpanOf(assignment);
        PlaceId? receiver = Pin(reference.Instance, accessor);
        OperandId handler = Snapshot(LowerValue(assignment.HandlerValue), span);
        CallAccessor(reference, reference.Instance, [], accessor, Reconciled(handler, frontend.Types.Map(reference.Event.Type, assignment.Syntax.GetLocation()), span), receiver);
    }

    private OperandId LowerHandlersConversion(IConversionOperation conversion)
    {
        Location location = conversion.Syntax.GetLocation();
        SourceSpan span = SpanOf(conversion);
        if (conversion.Type is not INamedTypeSymbol { TypeKind: TypeKind.Delegate } delegateType)
        {
            throw new UnsupportedConstructException("the conversion of EventHandlers to a type parameter is not supported yet", location);
        }

        PlaceId handlers = _f.LocalPlace(Spill(Snapshot(LowerValue(conversion.Operand), span), span));
        OperandId state = _f.Copy(_f.Project(handlers, ProjectionKind.Field, 0));
        TypeId context = frontend.Closures.ContextType();
        OperandId held = Emit(context, _f.Cast(CastKind.PtrPtr, ArithMode.Default, state, context), span);
        return frontend.Events.MakeHandlers(_f, delegateType, held, CompilationOf(conversion.Syntax), location, span);
    }

    private Compilation CompilationOf(SyntaxNode syntax) => frontend.ModelOf(syntax.SyntaxTree).Compilation;

    private static IOperation? DisposedDelegate(IInvocationOperation invocation)
    {
        if (invocation.TargetMethod is not { Name: nameof(IDisposable.Dispose), Parameters.Length: 0 } || invocation.Instance is not { } instance)
        {
            return null;
        }

        while (instance is IConversionOperation { OperatorMethod: null } conversion)
        {
            instance = conversion.Operand;
        }

        return instance.Type switch
        {
            { TypeKind: TypeKind.Delegate } => instance,
            ITypeParameterSymbol parameter when invocation.TargetMethod.ContainingType.SpecialType == SpecialType.System_Delegate
                && parameter.ConstraintTypes.Any(constraint => constraint.SpecialType == SpecialType.System_Delegate) => instance,
            _ => null,
        };
    }

    private void LowerDelegateDispose(IOperation disposed, SourceSpan span)
    {
        Location location = disposed.Syntax.GetLocation();
        if (disposed.Type is ITypeParameterSymbol parameter)
        {
            var disposable = (IMethodSymbol)CompilationOf(disposed.Syntax).GetSpecialType(SpecialType.System_IDisposable).GetMembers(nameof(IDisposable.Dispose)).Single();
            LowerConstrainedCall(parameter.Name, disposable, disposed, [], null, span);
            return;
        }

        Compilation compilation = CompilationOf(disposed.Syntax);
        var delegateType = (INamedTypeSymbol)disposed.Type!;
        OperandId held = Snapshot(LowerValue(disposed), span);
        if (!frontend.Events.Available(compilation))
        {
            return;
        }

        OperandId marker = frontend.Events.Marker(_f, delegateType, compilation, location, span);
        frontend.Events.Call(_f, "Dispose", delegateType, [held, marker], compilation, location, span);
    }

    private static void AddAssigned(List<OperandId> arguments, OperandId? assigned)
    {
        if (assigned is { } value)
        {
            arguments.Add(value);
        }
    }

    private PlaceId Pinned(PlaceId place, SourceSpan span)
    {
        Place held = _body.Places[place.Index];
        Projection[] path = [.. Enumerable.Range(held.Projections.Start, held.Projections.Count).Select(index => _body.Projections[index])];
        int element = Array.FindLastIndex(path, step => step.Kind == ProjectionKind.Index);
        if (element < 0 && held.Base != PlaceBase.DerefLocal)
        {
            return place;
        }

        PlaceId pinned;
        if (element < 0)
        {
            pinned = _f.DerefPlace(Spill(_f.Copy(_f.LocalPlace(new LocalId(held.Id))), span));
        }
        else
        {
            PlaceId prefix = held.Base switch
            {
                PlaceBase.Local => _f.LocalPlace(new LocalId(held.Id)),
                PlaceBase.DerefLocal => _f.DerefPlace(new LocalId(held.Id)),
                _ => _f.GlobalPlace(new GlobalId(held.Id), held.Args == 0 ? null : [.. _module.TypeLists[held.Args - 1].Select(type => new TypeId(type))]),
            };
            foreach (Projection step in path.Take(element + 1))
            {
                prefix = _f.Project(prefix, step.Kind, step.Value);
            }

            TypeId pointer = _builder.Pointer(IrTyper.OfPlace(_module, _body, prefix), TypeFlags.None);
            pinned = _f.DerefPlace(Spill(Emit(pointer, _f.Addr(prefix, true), span), span));
        }

        foreach (Projection step in path.Skip(element + 1))
        {
            pinned = _f.Project(pinned, step.Kind, step.Value);
        }

        return pinned;
    }

    private OperandId Read(Target target, SourceSpan span) =>
        target.Accessor is { } property
            ? CallTarget(property, property.Property.GetMethod, false, null, target.Receiver)!.Value
            : _f.Copy(target.Place);

    private OperandId? CallTarget(IPropertyReferenceOperation property, IMethodSymbol? accessor, bool writing, OperandId? assigned, PlaceId? receiver)
    {
        if (!HandledMembers.IsStub(property.Property))
        {
            return CallAccessor(property, writing ? property.Property.SetMethod! : accessor!, assigned, receiver);
        }

        var member = (IPropertySymbol)HandledMembers.Member(property.Property);
        return CallHandleAccessor(property, writing ? member.SetMethod! : member.GetMethod!, assigned, receiver!.Value);
    }

    private void Write(Target target, OperandId value, SourceSpan span)
    {
        if (target.Accessor is { } property)
        {
            CallTarget(property, null, true, value, target.Receiver);
            return;
        }

        Recheck(target.Checks, span);
        _f.Assign(target.Place, _f.Use(value), span);
    }

    private TypeId StoredType(Target target) =>
        target.Accessor is { } property
            ? frontend.Types.Map(property.Property.Type, property.Syntax.GetLocation())
            : IrTyper.OfPlace(_module, _body, target.Place);

    private TypeId ViewOf(IOperation operation, Target target) =>
        target.Accessor is not null ? StoredType(target) : ViewOf(operation, target.Place);

    private OperandId LowerAccessorAssignment(ISimpleAssignmentOperation assignment)
    {
        SourceSpan span = SpanOf(assignment);
        Target target = TargetOf(assignment.Target);
        OperandId value = Snapshot(Reconciled(LowerValue(assignment.Value), StoredType(target), span), span);
        Write(target, value, span);
        return value;
    }

    private bool TryLowerTargetCapture(IFlowCaptureOperation capture)
    {
        if (!WrittenCaptures().TryGetValue(capture.Id, out bool readsFirst))
        {
            return false;
        }

        bool accessed = IsAccessorTarget(capture.Value);
        if (!accessed && !(readsFirst && IsStorage(capture.Value) && !AddressCaptures().ContainsKey(capture.Id)))
        {
            return false;
        }

        SourceSpan span = SpanOf(capture);
        Target target = TargetOf(capture.Value);
        if (!accessed)
        {
            target = target with { Place = Pinned(target.Place, span) };
        }

        if (readsFirst && (target.Accessor is not null || !accessed))
        {
            target = target with { Current = Snapshot(Read(target, span), span) };
        }

        _targetCaptures[(_cfg, capture.Id)] = target;
        return true;
    }

    private Dictionary<CaptureId, bool> WrittenCaptures()
    {
        if (_writtenCaptures.TryGetValue(_cfg, out Dictionary<CaptureId, bool>? known))
        {
            return known;
        }

        var written = new Dictionary<CaptureId, bool>();
        foreach (BasicBlock block in _cfg.Blocks)
        {
            foreach (IOperation root in block.Operations.Concat(block.BranchValue is null ? [] : [block.BranchValue]))
            {
                foreach (IFlowCaptureReferenceOperation reference in root.DescendantsAndSelf().OfType<IFlowCaptureReferenceOperation>())
                {
                    bool compound = reference.Parent is ICompoundAssignmentOperation assigned && assigned.Target == reference
                        || reference.Parent is IIncrementOrDecrementOperation;
                    if (compound || reference.Parent is IAssignmentOperation assignment && assignment.Target == reference || IsDeconstructed(reference))
                    {
                        written[reference.Id] = compound || written.GetValueOrDefault(reference.Id);
                    }
                }
            }
        }

        _writtenCaptures[_cfg] = written;
        return written;
    }

    private PlaceId MatchedProperty(IPropertyReferenceOperation member, PlaceId subject, SourceSpan span)
    {
        IPropertySymbol property = member.Property;
        if (HandledMembers.IsStub(property))
        {
            _held[member.Instance!] = subject;
            PlaceId found = HandlePlace(member);
            _held.Remove(member.Instance!);
            return found;
        }

        if (IsUserAccessor(property) && property.GetMethod is { } getter)
        {
            PlaceId receiver = frontend.IsReadOnlyMember(getter) ? subject : _f.LocalPlace(Spill(_f.Copy(subject), span));
            OperandId value = CallAccessor(member, getter, null, receiver)!.Value;
            PlaceId result = _f.LocalPlace(Spill(value, span));
            return property.RefKind == RefKind.None ? result : _f.DerefPlace(Spill(value, span));
        }

        if (property.Name == "Length" && member.Instance?.Type is { } owner && (TypeMapper.IsSpanLike(owner) || owner is IArrayTypeSymbol || TypeMapper.IsString(owner)))
        {
            return _f.LocalPlace(Spill(Emit(_builder.Primitive(CDelta.Ir.TypeKind.I32), _f.Len(subject), span), span));
        }

        throw new UnsupportedConstructException("a property pattern on " + property.Name + " is not supported yet", member.Syntax.GetLocation());
    }

    private IFieldSymbol? AutomaticStorageOf(IMethodSymbol accessor) =>
        accessor is { MethodKind: MethodKind.PropertyGet or MethodKind.PropertySet, AssociatedSymbol: IPropertySymbol property }
        && accessor.DeclaringSyntaxReferences is [{ } reference, ..]
        && reference.GetSyntax() is AccessorDeclarationSyntax { Body: null, ExpressionBody: null } or ParameterSyntax
            ? TypeMapper.BackingFieldOf(property)
            : null;

    private Body LowerAutomaticAccessor(IFieldSymbol storage, Location location)
    {
        _f = new FunctionBuilder(_module, _body);
        SourceSpan span = frontend.SpanOf(location);
        if (CSharpFrontend.HasThis(method))
        {
            TypeFlags constness = frontend.IsReadOnlyMember(method) ? TypeFlags.Const : TypeFlags.None;
            _thisLocal = _f.NewLocal("this", _builder.Pointer(frontend.Types.Map(method.ContainingType, location), constness), LocalKind.Param, span);
        }

        foreach (IParameterSymbol parameter in method.Parameters)
        {
            _locals[parameter] = _f.NewLocal(parameter.Name, frontend.Types.ParameterType(parameter, location), LocalKind.Param, span);
        }

        _f.SetBlock(_f.NewBlock());
        PlaceId place = storage.IsStatic
            ? _f.GlobalPlace(
                frontend.DeclareGlobal(storage),
                storage.ContainingType.IsGenericType
                    ? [.. TypeMapper.AllTypeArguments(storage.ContainingType).Select(argument => frontend.Types.Map(argument, location))]
                    : null)
            : _f.Project(_f.DerefPlace(_thisLocal), ProjectionKind.Field, frontend.Types.FieldIndex(method.ContainingType, storage));
        if (method.MethodKind == MethodKind.PropertyGet)
        {
            _f.Return(_f.Copy(place), span);
        }
        else
        {
            _f.Assign(place, _f.Use(_f.Copy(_f.LocalPlace(_locals[method.Parameters[0]]))), span);
            _f.Return(OperandId.None, span);
        }

        return _body;
    }
}
