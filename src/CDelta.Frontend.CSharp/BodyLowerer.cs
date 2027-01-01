using System.Collections.Immutable;
using System.Text;
using CDelta.Frontend.CSharp.Rules;
using CDelta.Ir;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.FlowAnalysis;
using Microsoft.CodeAnalysis.Operations;
using DiagnosticCode = CDelta.Diagnostics.DiagnosticCode;
using TypeKind = CDelta.Ir.TypeKind;

namespace CDelta.Frontend.CSharp;

internal sealed partial class BodyLowerer(CSharpFrontend frontend, IMethodSymbol method, IFieldSymbol? initialized = null, ComptimeRegion? region = null)
{
    private const string CStringName = "CString";
    private const string CStringNamespace = "Std";
    private const int WideHalves = 2;
    private const int WideHalfBits = 64;
    private const int WideSignBit = 127;
    private const string MemoryMarshalType = "System.Runtime.InteropServices.MemoryMarshal";
    private const string PinnableReferenceName = "GetPinnableReference";
    private const string CallerFilePathType = "System.Runtime.CompilerServices.CallerFilePathAttribute";
    private const int ArgumentTypeField = 1;
    private const int ArgumentConstantField = 2;
    private const string MistypedAttributeArgument = "the value of an attribute argument is read with the type of its constant";
    private const string NoSwitchArm = "no switch arm matched";
    private const int RangeCurrent = 0;
    private const int RangeEnd = 1;
    private const int EnumeratorItems = 0;
    private const int EnumeratorIndex = 1;
    private const int EnumeratorScalar = 2;

    private readonly Module _module = frontend.Module;
    private readonly ModuleBuilder _builder = frontend.Builder;
    private readonly Body _body = new();
    private readonly Dictionary<ISymbol, LocalId> _locals = new(SymbolEqualityComparer.Default);
    private readonly Dictionary<(ControlFlowGraph Cfg, CaptureId Id), LocalId> _captures = [];
    private readonly Dictionary<(ControlFlowGraph Cfg, CaptureId Id), PlaceId> _captureAliases = [];
    private readonly Dictionary<ControlFlowGraph, HashSet<CaptureId>> _assignedCaptures = [];
    private readonly Dictionary<ControlFlowGraph, Dictionary<CaptureId, bool>> _addressCaptures = [];
    private readonly List<DeferRecord> _defers = [];
    private readonly Dictionary<ControlFlowGraph, List<HashSet<int>>> _dominators = [];
    private Dictionary<int, BlockId> _blocks = [];
    private Dictionary<int, List<ILocalSymbol>> _regionLocals = [];
    private BlockId _inlineExit = BlockId.None;
    private int _inlineFirst;
    private int _inlineLast;
    private LocalId _thisLocal = LocalId.None;
    private LocalId _initialValue = LocalId.None;
    private int _currentOrdinal;
    private FunctionBuilder _f = null!;
    private ControlFlowGraph _cfg = null!;
    private SemanticModel _model = null!;
    private int _lambdaCount;
    private FrameInfo? _ownFrame;
    private FrameInfo? _outerFrame;
    private LocalId _frameLocal = LocalId.None;
    private LocalId _ctxLocal = LocalId.None;
    private LocalId _wordLocal = LocalId.None;
    private const string EnclosingName = "enclosing";
    private bool _prologueDone;
    private readonly List<ISymbol> _frameSymbols = [];

    public Body Lower()
    {
        Location location = (initialized as ISymbol ?? method).Locations[0];
        SyntaxNode syntax = initialized is null
            ? method.DeclaringSyntaxReferences[0].GetSyntax()
            : CSharpFrontend.InitializerOf(initialized)!;
        SemanticModel model = _model = frontend.ModelOf(syntax.SyntaxTree);
        if (region is null && initialized is null && PrimaryConstructors.IsPrimary(method))
        {
            return LowerPrimaryConstructor(location);
        }

        if (region is null && initialized is null && AutomaticStorageOf(method) is { } storage)
        {
            return LowerAutomaticAccessor(storage, location);
        }

        IOperation? operation = model.GetOperation(syntax);
        _cfg = region is not null ? region.Graph : frontend.Closures.TryGraph(method, out ControlFlowGraph lambdaGraph) ? lambdaGraph : operation switch
        {
            IMethodBodyOperation methodBody => ControlFlowGraph.Create(methodBody),
            IConstructorBodyOperation constructorBody => ControlFlowGraph.Create(constructorBody),
            IBlockOperation block => ControlFlowGraph.Create(block),
            IFieldInitializerOperation fieldInitializer => ControlFlowGraph.Create(fieldInitializer),
            IPropertyInitializerOperation propertyInitializer => ControlFlowGraph.Create(propertyInitializer),
            _ => throw new UnsupportedConstructException("the method body has no operation tree", location),
        };
        _f = new FunctionBuilder(_module, _body);
        SourceSpan methodSpan = frontend.SpanOf(location);
        if (region is null && method.MethodKind is MethodKind.AnonymousFunction or MethodKind.LocalFunction)
        {
            _outerFrame = frontend.Closures.TryOuter(method, out FrameInfo outer) ? outer : null;
            TypeId contextType = _outerFrame is null ? frontend.Closures.ContextType() : _outerFrame.Held?.Slot ?? _builder.Pointer(_outerFrame.Type, TypeFlags.None);
            _ctxLocal = _f.NewLocal("ctx", contextType, LocalKind.Param, methodSpan);
            _wordLocal = _f.NewLocal("word", _builder.Primitive(TypeKind.U64), LocalKind.Param, methodSpan);
        }
        else if (region is null && CSharpFrontend.HasThis(method))
        {
            TypeId self = CSharpFrontend.IsDefaultBody(method) ? _builder.ParamType(TypeMapper.SelfParameter) : frontend.Types.Map(method.ContainingType, location);
            TypeFlags constness = frontend.IsReadOnlyMember(method) ? TypeFlags.Const : TypeFlags.None;
            _thisLocal = _f.NewLocal("this", _builder.Pointer(self, constness), LocalKind.Param, methodSpan);
        }

        foreach (IParameterSymbol parameter in region?.Captures ?? (CSharpFrontend.IsTopLevelEntry(method) ? [] : CSharpFrontend.ParametersOf(method)))
        {
            _locals[parameter] = _f.NewLocal(parameter.Name, frontend.Types.ParameterType(parameter, location), LocalKind.Param, methodSpan);
        }

        if (initialized is not null)
        {
            _initialValue = NewTemp(frontend.TypeOfGlobal(initialized, location));
        }

        DeclareFrame(syntax, methodSpan);
        foreach (IMethodSymbol localFunction in _cfg.LocalFunctions)
        {
            RegisterLocalFunction(localFunction, location);
        }

        CollectRegionLocals(_cfg.Root);
        foreach (BasicBlock block in _cfg.Blocks)
        {
            if (block.Kind == BasicBlockKind.Block && !InFinally(block) && !DeadBlocks(_cfg).Contains(block.Ordinal))
            {
                _blocks[block.Ordinal] = _f.NewBlock();
            }
        }

        foreach (BasicBlock block in _cfg.Blocks)
        {
            if (block.Kind == BasicBlockKind.Block && !InFinally(block) && !DeadBlocks(_cfg).Contains(block.Ordinal))
            {
                LowerBlock(block);
            }
        }

        if (_blocks.Count == 0)
        {
            _f.SetBlock(_f.NewBlock());
            if (RunsInstanceInitializers())
            {
                LowerInstanceInitializers();
            }

            _f.Return(OperandId.None, methodSpan);
        }

        return _body;
    }

    private bool RunsInstanceInitializers() =>
        region is null && initialized is null
        && method is { MethodKind: MethodKind.Constructor, IsStatic: false, ContainingType.TypeKind: Microsoft.CodeAnalysis.TypeKind.Struct }
        && method.DeclaringSyntaxReferences is [{ } reference, ..]
        && reference.GetSyntax() is ConstructorDeclarationSyntax { Initializer: null or { ThisOrBaseKeyword.RawKind: not (int)SyntaxKind.ThisKeyword } };

    private Body LowerPrimaryConstructor(Location location)
    {
        _f = new FunctionBuilder(_module, _body);
        SourceSpan span = frontend.SpanOf(location);
        TypeId self = frontend.Types.Map(method.ContainingType, location);
        _thisLocal = _f.NewLocal("this", _builder.Pointer(self, TypeFlags.None), LocalKind.Param, span);
        foreach (IParameterSymbol parameter in method.Parameters)
        {
            _locals[parameter] = _f.NewLocal(parameter.Name, frontend.Types.ParameterType(parameter, location), LocalKind.Param, span);
        }

        _f.SetBlock(_f.NewBlock());
        foreach (IParameterSymbol parameter in method.Parameters)
        {
            if (RecordMembers.PositionalProperty(method.ContainingType, parameter) is { } positional)
            {
                int stored = frontend.Types.FieldIndex(method.ContainingType, TypeMapper.BackingFieldOf(positional)!);
                PlaceId assigned = _f.Project(_f.DerefPlace(_thisLocal), ProjectionKind.Field, stored);
                _f.Assign(assigned, _f.Use(_f.Copy(_f.LocalPlace(_locals[parameter]))), span);
            }
        }

        foreach (IParameterSymbol parameter in frontend.Types.Primary.Captured(method.ContainingType))
        {
            int index = frontend.Types.PrimaryFieldIndex(method.ContainingType, parameter);
            PlaceId field = _f.Project(_f.DerefPlace(_thisLocal), ProjectionKind.Field, index);
            _f.Assign(field, _f.Use(_f.Copy(_f.LocalPlace(_locals[parameter]))), span);
        }

        LowerInstanceInitializers();
        _f.Return(OperandId.None, span);
        return _body;
    }

    private void LowerInstanceInitializers() =>
        LowerInstanceInitializers(method.ContainingType, _f.DerefPlace(_thisLocal), listedOnly: false);

    private void LowerInstanceInitializers(INamedTypeSymbol owner, PlaceId target, bool listedOnly)
    {
        foreach (SyntaxReference reference in owner.OriginalDefinition.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax() is not TypeDeclarationSyntax declaration)
            {
                continue;
            }

            SemanticModel model = frontend.ModelOf(declaration.SyntaxTree);
            foreach (MemberDeclarationSyntax member in declaration.Members.Where(member => !member.Modifiers.Any(SyntaxKind.StaticKeyword) && !member.Modifiers.Any(SyntaxKind.ConstKeyword)))
            {
                if (member is FieldDeclarationSyntax declared)
                {
                    foreach (VariableDeclaratorSyntax declarator in declared.Declaration.Variables.Where(variable => variable.Initializer is not null))
                    {
                        var field = (IFieldSymbol)model.GetDeclaredSymbol(declarator)!;
                        var initializer = (IFieldInitializerOperation)model.GetOperation(declarator.Initializer!)!;
                        if (!listedOnly || FixedArrays.ElementsOf(initializer.Value).Any())
                        {
                            InitializeField(owner, target, field, initializer.Value, SpanOf(initializer));
                        }
                    }
                }
                else if (!listedOnly && member is EventFieldDeclarationSyntax events)
                {
                    foreach (VariableDeclaratorSyntax declarator in events.Declaration.Variables.Where(variable => variable.Initializer is not null))
                    {
                        IOperation assigned = model.GetOperation(declarator.Initializer!.Value)!;
                        while (assigned.Parent is IDelegateCreationOperation or IConversionOperation)
                        {
                            assigned = assigned.Parent;
                        }

                        InitializeEvent(owner, target, (IEventSymbol)model.GetDeclaredSymbol(declarator)!, assigned);
                    }
                }
                else if (!listedOnly && member is PropertyDeclarationSyntax { Initializer: { } assigned } property)
                {
                    var initializer = (IPropertyInitializerOperation)model.GetOperation(assigned)!;
                    InitializeField(owner, target, TypeMapper.BackingFieldOf(model.GetDeclaredSymbol(property)!)!, initializer.Value, SpanOf(initializer));
                }
            }
        }
    }

    private void InitializeField(INamedTypeSymbol owner, PlaceId target, IFieldSymbol field, IOperation initial, SourceSpan span)
    {
        OperandId value = field.RefKind == RefKind.None
            ? LowerValue(initial)
            : ReferenceTo(initial, field.RefKind != RefKind.Ref, span);
        int index = frontend.Types.FieldIndex(owner, field);
        _f.Assign(_f.Project(target, ProjectionKind.Field, index), _f.Use(value), span);
    }

    private void InitializeEvent(INamedTypeSymbol owner, PlaceId target, IEventSymbol declared, IOperation initial)
    {
        SourceSpan span = SpanOf(initial);
        TypeId type = frontend.Types.Map(declared.Type, initial.Syntax.GetLocation());
        OperandId value = Reconciled(LowerValue(initial), type, span);
        _f.Assign(_f.Project(target, ProjectionKind.Field, frontend.Types.EventFieldIndex(owner, declared)), _f.Use(value), span);
    }

    private static bool InFinally(BasicBlock block)
    {
        for (ControlFlowRegion? region = block.EnclosingRegion; region is not null; region = region.EnclosingRegion)
        {
            if (region.Kind == ControlFlowRegionKind.Finally)
            {
                return true;
            }
        }

        return false;
    }

    private static string Describe(IOperation operation) => operation.Kind + " (" + operation.Syntax + ")";

    private void CollectRegionLocals(ControlFlowRegion region)
    {
        if (region.Kind == ControlFlowRegionKind.LocalLifetime && !region.Locals.IsEmpty)
        {
            if (!_regionLocals.TryGetValue(region.FirstBlockOrdinal, out List<ILocalSymbol>? list))
            {
                list = [];
                _regionLocals[region.FirstBlockOrdinal] = list;
            }

            list.AddRange(region.Locals);
        }

        foreach (ControlFlowRegion nested in region.NestedRegions)
        {
            CollectRegionLocals(nested);
        }
    }

    private LocalId LocalOf(ILocalSymbol symbol, SourceSpan span)
    {
        if (!_locals.TryGetValue(symbol, out LocalId id))
        {
            Location location = symbol.Locations.FirstOrDefault() ?? Location.None;
            TypeId type = frontend.Types.ReferenceType(frontend.TypeOfLocal(symbol, location), symbol.RefKind);
            id = _f.NewLocal(symbol.Name, type, LocalKind.User, span);
            _locals[symbol] = id;
        }

        return id;
    }

    private LocalId NewTemp(ITypeSymbol type, Location location) =>
        _f.NewLocal(null, frontend.Types.Map(type, location), LocalKind.Temp, SourceSpan.None);

    private LocalId NewTemp(TypeId type) => _f.NewLocal(null, type, LocalKind.Temp, SourceSpan.None);

    private void LowerBlock(BasicBlock block)
    {
        _f.SetBlock(_blocks[block.Ordinal]);
        _currentOrdinal = block.Ordinal;
        if (!_prologueDone)
        {
            _prologueDone = true;
            WriteHeldPrologue(frontend.SpanOf(method.Locations[0]));
            WriteFramePrologue(frontend.SpanOf(method.Locations[0]));
            if (RunsInstanceInitializers())
            {
                LowerInstanceInitializers();
            }
        }

        SourceSpan blockSpan = frontend.SpanOf(method.Locations[0]);
        if (_regionLocals.TryGetValue(block.Ordinal, out List<ILocalSymbol>? entering))
        {
            foreach (ILocalSymbol local in entering.Where(candidate => CapturedPlace(candidate) is null))
            {
                _f.Live(LocalOf(local, blockSpan), blockSpan);
            }
        }

        foreach (IOperation operation in block.Operations)
        {
            if (!IsOmitted(operation) && !TryRecordDefer(operation, block))
            {
                LowerStatement(operation);
            }
        }

        LowerTerminator(block);
    }

    private bool TryRecordDefer(IOperation operation, BasicBlock block)
    {
        IOperation statement = operation is IExpressionStatementOperation expression ? expression.Operation : operation;
        if (statement is not IInvocationOperation invocation
            || invocation.TargetMethod.Name is not ("Defer" or "ErrDefer")
            || invocation.TargetMethod.ContainingType.ToDisplayString() != "CDelta.Intrinsics"
            || invocation.Arguments.Length != 1)
        {
            return false;
        }

        if (invocation.Arguments[0].Value is not IDelegateCreationOperation { Target: IFlowAnonymousFunctionOperation lambda })
        {
            throw new UnsupportedConstructException("Defer needs a lambda written in place", operation.Syntax.GetLocation());
        }

        SyntaxNode scope = invocation.Syntax.Ancestors().FirstOrDefault(n => n is BlockSyntax or SwitchSectionSyntax or ArrowExpressionClauseSyntax)
            ?? invocation.Syntax;
        _defers.Add(new DeferRecord(
            _cfg,
            scope,
            block.Ordinal,
            _cfg.GetAnonymousFunctionControlFlowGraph(lambda),
            invocation.TargetMethod.Name == "ErrDefer",
            lambda.Symbol.Parameters.Length == 1 ? lambda.Symbol.Parameters[0] : null));
        return true;
    }

    private void LowerTerminator(BasicBlock block)
    {
        SourceSpan span = SpanOfOperation(block.BranchValue) ?? frontend.SpanOf(method.Locations[0]);
        ControlFlowBranch fallThrough = block.FallThroughSuccessor ?? throw new UnsupportedConstructException("a block has no successor", method.Locations[0]);
        if (block.ConditionKind != ControlFlowConditionKind.None && !IsOmitted(block.BranchValue))
        {
            OperandId condition = LowerValue(block.BranchValue!);
            ControlFlowBranch conditional = block.ConditionalSuccessor!;
            bool whenTrue = block.ConditionKind == ControlFlowConditionKind.WhenTrue;
            BlockId onTrue = EdgeTarget(whenTrue ? conditional : fallThrough, block, span);
            BlockId onFalse = EdgeTarget(whenTrue ? fallThrough : conditional, block, span);
            _f.Branch(condition, onTrue, onFalse, span);
            return;
        }

        if (LeavesInlinedRegion(fallThrough))
        {
            _f.Goto(_inlineExit, span);
            return;
        }

        if (initialized is not null && fallThrough.Destination is { Kind: BasicBlockKind.Exit })
        {
            _f.Return(_f.Copy(_f.LocalPlace(_initialValue)), span);
            return;
        }

        if (fallThrough.Destination is { Kind: BasicBlockKind.Exit } || fallThrough.Semantics == ControlFlowBranchSemantics.Return)
        {
            OperandId? value = block.BranchValue is null
                ? null
                : method.RefKind == RefKind.None ? LowerValue(block.BranchValue) : ReferenceTo(block.BranchValue, method.RefKind != RefKind.Ref, span);
            if (value is not null && (!fallThrough.LeavingRegions.IsEmpty || ActiveDefers(fallThrough, block).Count > 0))
            {
                LocalId saved = NewTemp(OperandType(value.Value));
                _f.Assign(_f.LocalPlace(saved), _f.Use(value.Value), span);
                value = _f.Copy(_f.LocalPlace(saved));
            }

            EmitExitActions(fallThrough, block, span, true, value);
            if (IsErrorConversion(block.BranchValue))
            {
                _f.TracePush(span);
            }

            _f.Return(value ?? OperandId.None, span);
            return;
        }

        if (fallThrough.Semantics == ControlFlowBranchSemantics.Throw && ThrownIntrinsic(block.BranchValue) is { } thrown)
        {
            if (thrown.TargetMethod.Name == "Panic")
            {
                _f.Panic(Snapshot(LowerValue(thrown.Arguments[0].Value), span), span);
            }
            else
            {
                _f.Unreachable(UnreachableMode.Default, span);
            }

            return;
        }

        if (fallThrough.Semantics == ControlFlowBranchSemantics.Throw
            && (block.BranchValue is null || block.BranchValue.IsImplicit || block.BranchValue is IObjectCreationOperation { Type.Name: "SwitchExpressionException" }))
        {
            _f.Panic(_f.Const(_builder.BytesConstant(_builder.SliceOf(_builder.Primitive(TypeKind.U8), true), Encoding.UTF8.GetBytes(NoSwitchArm))), span);
            return;
        }

        if (fallThrough.Semantics == ControlFlowBranchSemantics.Throw
            && block.BranchValue is IObjectCreationOperation { Type.Name: "InvalidOperationException" })
        {
            _f.Unreachable(UnreachableMode.Default, span);
            return;
        }

        if (fallThrough.Semantics != ControlFlowBranchSemantics.Regular)
        {
            throw new UnsupportedConstructException("the control flow " + fallThrough.Semantics + " is not supported yet", method.Locations[0]);
        }

        _f.Goto(EdgeTarget(fallThrough, block, span), span);
    }

    private static IInvocationOperation? ThrownIntrinsic(IOperation? value)
    {
        while (value is IConversionOperation conversion)
        {
            value = conversion.Operand;
        }

        return value is IInvocationOperation { TargetMethod: { ContainingType: { Name: "Intrinsics" } container, Name: "Panic" or "Unreachable" } } invocation
            && container.ToDisplayString() == "CDelta.Intrinsics"
            ? invocation
            : null;
    }

    private bool LeavesInlinedRegion(ControlFlowBranch branch)
    {
        if (_inlineExit.IsNone)
        {
            return false;
        }

        BasicBlock? destination = branch.Destination;
        return destination is null
            || destination.Kind == BasicBlockKind.Exit
            || destination.Ordinal < _inlineFirst
            || destination.Ordinal > _inlineLast;
    }

    private BlockId EdgeTarget(ControlFlowBranch branch, BasicBlock source, SourceSpan span)
    {
        if (LeavesInlinedRegion(branch))
        {
            return _inlineExit;
        }

        if (branch.Destination!.Kind == BasicBlockKind.Exit)
        {
            BlockId exit = _f.NewBlock();
            BlockId resume = _f.Current;
            _f.SetBlock(exit);
            EmitExitActions(branch, source, span, true);
            _f.Return(OperandId.None, span);
            _f.SetBlock(resume);
            return exit;
        }

        BlockId target = _blocks[branch.Destination.Ordinal];
        if (branch.LeavingRegions.IsEmpty && ActiveDefers(branch, source).Count == 0)
        {
            return target;
        }

        BlockId edge = _f.NewBlock();
        BlockId current = _f.Current;
        _f.SetBlock(edge);
        EmitExitActions(branch, source, span, false);
        _f.Goto(target, span);
        _f.SetBlock(current);
        return edge;
    }

    private void EmitExitActions(ControlFlowBranch branch, BasicBlock source, SourceSpan span, bool isReturn, OperandId? returned = null)
    {
        RunDefers(branch, source, span, returned);
        foreach (ControlFlowRegion region in branch.LeavingRegions)
        {
            switch (region.Kind)
            {
                case ControlFlowRegionKind.Try when region.EnclosingRegion is { Kind: ControlFlowRegionKind.TryAndFinally } protectedRegion:
                    ControlFlowRegion finallyRegion = protectedRegion.NestedRegions.First(r => r.Kind == ControlFlowRegionKind.Finally);
                    InlineFinally(finallyRegion, span);
                    break;
                case ControlFlowRegionKind.LocalLifetime:
                    foreach (ILocalSymbol local in region.Locals.Where(candidate => CapturedPlace(candidate) is null))
                    {
                        _f.Dead(LocalOf(local, span), span);
                    }

                    break;
            }
        }
    }

    private static SyntaxNode? PositionOf(BasicBlock block, int depth = 0)
    {
        SyntaxNode? own = block.Operations.LastOrDefault()?.Syntax ?? block.BranchValue?.Syntax;
        if (own is not null || depth > 8)
        {
            return own;
        }

        BasicBlock? next = block.FallThroughSuccessor?.Destination;
        return next is null || next.Kind == BasicBlockKind.Exit ? null : PositionOf(next, depth + 1);
    }

    private void RunDefers(ControlFlowBranch branch, BasicBlock source, SourceSpan span, OperandId? returned)
    {
        foreach (DeferRecord defer in ActiveDefers(branch, source))
        {
            if (!defer.OnErrorOnly)
            {
                InlineCfg(defer.Body, 0, defer.Body.Blocks.Length - 1, span);
            }
            else if (returned is not null)
            {
                RunErrorDefer(defer, returned.Value, span);
            }
        }
    }

    private List<DeferRecord> ActiveDefers(ControlFlowBranch branch, BasicBlock source)
    {
        SyntaxNode? from = PositionOf(source);
        SyntaxNode? to = branch.Destination is null || branch.Destination.Kind == BasicBlockKind.Exit ? null : PositionOf(branch.Destination);
        var active = new List<DeferRecord>();
        foreach (DeferRecord defer in _defers)
        {
            if (defer.Cfg != _cfg || !Dominates(defer.BlockOrdinal, source.Ordinal))
            {
                continue;
            }

            bool insideBefore = from is null || defer.Scope.Span.Contains(from.Span);
            bool insideAfter = to is not null && defer.Scope.Span.Contains(to.Span);
            if (insideBefore && !insideAfter)
            {
                active.Add(defer);
            }
        }

        active = [.. active.Select((d, order) => (d, order)).OrderByDescending(x => x.d.Scope.SpanStart).ThenByDescending(x => x.order).Select(x => x.d)];
        return active;
    }

    private bool Dominates(int candidate, int block)
    {
        if (!_dominators.TryGetValue(_cfg, out List<HashSet<int>>? sets))
        {
            sets = ComputeDominators(_cfg);
            _dominators[_cfg] = sets;
        }

        return sets[block].Contains(candidate);
    }

    private static List<HashSet<int>> ComputeDominators(ControlFlowGraph cfg)
    {
        int count = cfg.Blocks.Length;
        var predecessors = new List<int>[count];
        for (int i = 0; i < count; i++)
        {
            predecessors[i] = [];
        }

        foreach (BasicBlock block in cfg.Blocks)
        {
            foreach (BasicBlock? next in new[] { block.FallThroughSuccessor?.Destination, block.ConditionalSuccessor?.Destination })
            {
                if (next is not null)
                {
                    predecessors[next.Ordinal].Add(block.Ordinal);
                }
            }
        }

        var all = Enumerable.Range(0, count).ToHashSet();
        var sets = new List<HashSet<int>>();
        for (int i = 0; i < count; i++)
        {
            sets.Add(i == 0 ? [0] : new HashSet<int>(all));
        }

        bool changed = true;
        while (changed)
        {
            changed = false;
            for (int i = 1; i < count; i++)
            {
                HashSet<int>? intersection = null;
                foreach (int predecessor in predecessors[i])
                {
                    intersection = intersection is null ? new HashSet<int>(sets[predecessor]) : [.. intersection.Intersect(sets[predecessor])];
                }

                intersection ??= [];
                intersection.Add(i);
                if (!intersection.SetEquals(sets[i]))
                {
                    sets[i] = intersection;
                    changed = true;
                }
            }
        }

        return sets;
    }

    private void InlineFinally(ControlFlowRegion region, SourceSpan span)
    {
        if (!DisposesThroughInterface(region))
        {
            InlineCfg(_cfg, region.FirstBlockOrdinal, region.LastBlockOrdinal, span);
        }
    }

    private bool DisposesThroughInterface(ControlFlowRegion region) =>
        _cfg.Blocks
            .Where(block => block.Ordinal >= region.FirstBlockOrdinal && block.Ordinal <= region.LastBlockOrdinal)
            .SelectMany(block => block.Operations.Concat(block.BranchValue is null ? [] : [block.BranchValue]))
            .SelectMany(operation => operation.DescendantsAndSelf())
            .Any(operation => operation.Type is { Name: "IDisposable", TypeKind: Microsoft.CodeAnalysis.TypeKind.Interface }
                && operation is not IConversionOperation { Operand.Type.TypeKind: Microsoft.CodeAnalysis.TypeKind.Interface or Microsoft.CodeAnalysis.TypeKind.Delegate });

    private void InlineCfg(ControlFlowGraph cfg, int first, int last, SourceSpan span)
    {
        BlockId continuation = _f.NewBlock();
        ControlFlowGraph savedCfg = _cfg;
        Dictionary<int, BlockId> savedBlocks = _blocks;
        Dictionary<int, List<ILocalSymbol>> savedRegionLocals = _regionLocals;
        BlockId savedExit = _inlineExit;
        int savedFirst = _inlineFirst;
        int savedLast = _inlineLast;
        int savedOrdinal = _currentOrdinal;

        _cfg = cfg;
        _blocks = new Dictionary<int, BlockId>(cfg == savedCfg ? savedBlocks : []);
        _regionLocals = cfg == savedCfg ? savedRegionLocals : [];
        if (cfg != savedCfg)
        {
            CollectRegionLocals(cfg.Root);
        }

        _inlineExit = continuation;
        _inlineFirst = first;
        _inlineLast = last;
        var inlined = new List<BasicBlock>();
        foreach (BasicBlock block in cfg.Blocks)
        {
            if (block.Kind == BasicBlockKind.Block && block.Ordinal >= first && block.Ordinal <= last && !DeadBlocks(cfg).Contains(block.Ordinal))
            {
                _blocks[block.Ordinal] = _f.NewBlock();
                inlined.Add(block);
            }
        }

        _f.Goto(_blocks[inlined.Count == 0 ? first : inlined[0].Ordinal], span);
        foreach (BasicBlock block in inlined)
        {
            LowerBlock(block);
        }

        _cfg = savedCfg;
        _blocks = savedBlocks;
        _regionLocals = savedRegionLocals;
        _inlineExit = savedExit;
        _inlineFirst = savedFirst;
        _inlineLast = savedLast;
        _currentOrdinal = savedOrdinal;
        _f.SetBlock(continuation);
    }

    private SourceSpan? SpanOfOperation(IOperation? operation) =>
        operation is null ? null : frontend.SpanOf(operation.Syntax.GetLocation());

    private SourceSpan SpanOf(IOperation operation) => frontend.SpanOf(operation.Syntax.GetLocation());

    private TypeId OperandType(OperandId operand) => IrTyper.OfOperand(_module, _body, operand);

    private void LowerStatement(IOperation operation)
    {
        if (initialized is not null && InitializedValue(operation) is { } initial)
        {
            SourceSpan span = SpanOfOperation(initial) ?? frontend.SpanOf(initialized.Locations[0]);
            _f.Assign(_f.LocalPlace(_initialValue), _f.Use(LowerValue(initial)), span);
            return;
        }

        switch (operation)
        {
            case IExpressionStatementOperation statement:
                LowerExpression(statement.Operation);
                break;
            case ILocalFunctionOperation:
                break;
            case IVariableDeclarationGroupOperation group:
                foreach (IVariableDeclarationOperation declaration in group.Declarations)
                {
                    LowerDeclaration(declaration);
                }

                break;
            case IVariableDeclarationOperation declaration:
                LowerDeclaration(declaration);
                break;
            case IFlowCaptureOperation capture:
                LowerCapture(capture);
                break;
            default:
                LowerExpression(operation);
                break;
        }
    }

    private IOperation? InitializedValue(IOperation operation)
    {
        IOperation statement = operation is IExpressionStatementOperation expression ? expression.Operation : operation;
        return statement is ISimpleAssignmentOperation assignment && initialized is not null && assignment.Target switch
        {
            IFieldReferenceOperation target => SymbolEqualityComparer.Default.Equals(target.Field.OriginalDefinition, initialized),
            IPropertyReferenceOperation target => SymbolEqualityComparer.Default.Equals(target.Property.OriginalDefinition, initialized.AssociatedSymbol),
            _ => false,
        }
            ? assignment.Value
            : null;
    }

    private void LowerDeclaration(IVariableDeclarationOperation declaration)
    {
        foreach (IVariableDeclaratorOperation declarator in declaration.Declarators)
        {
            SourceSpan span = SpanOf(declarator);
            PlaceId? captured = CapturedPlace(declarator.Symbol);
            LocalId local = captured is null ? LocalOf(declarator.Symbol, span) : LocalId.None;
            IOperation? initializer = declarator.Initializer?.Value ?? declaration.Initializer?.Value;
            if (initializer is not null)
            {
                PlaceId place = captured ?? _f.LocalPlace(local);
                if (BuildsInPlace(initializer))
                {
                    ConstructInPlace((IObjectCreationOperation)initializer, place);
                    continue;
                }

                OperandId value = LowerValue(initializer);
                _f.Assign(place, _f.Use(value), span);
            }
        }
    }

    private static bool IsThrowValue(IOperation value)
    {
        while (value is IConversionOperation conversion)
        {
            value = conversion.Operand;
        }

        return value is { Kind: OperationKind.None, Syntax: ThrowExpressionSyntax };
    }

    private void LowerCapture(IFlowCaptureOperation capture)
    {
        if (IsThrowValue(capture.Value))
        {
            return;
        }

        if (TryLowerTargetCapture(capture))
        {
            return;
        }

        if (AddressCaptures().TryGetValue(capture.Id, out bool readOnly))
        {
            SourceSpan captureSpan = SpanOf(capture);
            int mark = _checked.Count;
            PlaceId target = PlaceOf(capture.Value);
            _captureChecks[(_cfg, capture.Id)] = [.. _checked.Skip(mark)];
            TypeId pointee = IrTyper.OfPlace(_module, _body, target);
            OperandId address = Emit(_builder.Pointer(pointee, readOnly ? TypeFlags.Const : TypeFlags.None), _f.Addr(target, !readOnly), captureSpan);
            if (!_captures.TryGetValue((_cfg, capture.Id), out LocalId holder))
            {
                holder = NewTemp(OperandType(address));
                _captures[(_cfg, capture.Id)] = holder;
            }

            _f.Assign(_f.LocalPlace(holder), _f.Use(address), captureSpan);
            return;
        }

        if (AssignedCaptures().Contains(capture.Id) && IsStorage(capture.Value))
        {
            int mark = _checked.Count;
            _captureAliases[(_cfg, capture.Id)] = Pinned(PlaceOf(capture.Value), SpanOf(capture));
            _captureChecks[(_cfg, capture.Id)] = [.. _checked.Skip(mark)];
            return;
        }

        OperandId value = LowerValue(capture.Value);
        if (!_captures.TryGetValue((_cfg, capture.Id), out LocalId local))
        {
            local = NewTemp(OperandType(value));
            _captures[(_cfg, capture.Id)] = local;
        }

        _f.Assign(_f.LocalPlace(local), _f.Use(value), SpanOf(capture));
    }

    private static bool IsStorage(IOperation operation) => operation switch
    {
        ILocalReferenceOperation or IParameterReferenceOperation or IFieldReferenceOperation or IArrayElementReferenceOperation or IEventReferenceOperation => true,
        IInstanceReferenceOperation => true,
        IPropertyReferenceOperation property => property.Property.RefKind != RefKind.None
            || (property.Property.IsIndexer && TypeMapper.IsSpanLike(property.Instance?.Type)),
        IInvocationOperation invocation => invocation.TargetMethod.RefKind != RefKind.None,
        _ => operation.Kind == OperationKind.ImplicitIndexerReference || IsPointerForm(operation),
    };

    private static IFlowCaptureReferenceOperation? ReferencedCapture(IOperation node) => node switch
    {
        IFlowCaptureReferenceOperation part when IsDeconstructed(part) => part,
        IAssignmentOperation { Target: IFlowCaptureReferenceOperation assigned } => assigned,
        IInvocationOperation { TargetMethod.IsStatic: false, Instance: IFlowCaptureReferenceOperation { Type.IsValueType: true } receiver } => receiver,
        IArgumentOperation { Parameter.RefKind: not RefKind.None, Value: IFlowCaptureReferenceOperation passed } => passed,
        _ => null,
    };

    private static bool IsDeconstructed(IOperation operation)
    {
        IOperation part = operation;
        while (part.Parent is ITupleOperation or IConversionOperation)
        {
            part = part.Parent;
        }

        return part != operation && part.Parent is IDeconstructionAssignmentOperation deconstruction && deconstruction.Target == part;
    }

    private Dictionary<CaptureId, bool> AddressCaptures()
    {
        if (_addressCaptures.TryGetValue(_cfg, out Dictionary<CaptureId, bool>? known))
        {
            return known;
        }

        var writes = new Dictionary<CaptureId, List<IFlowCaptureOperation>>();
        var addressed = new HashSet<CaptureId>();
        foreach (BasicBlock block in _cfg.Blocks)
        {
            foreach (IOperation root in block.Operations.Concat(block.BranchValue is null ? [] : [block.BranchValue]))
            {
                foreach (IOperation node in root.DescendantsAndSelf())
                {
                    if (node is IFlowCaptureOperation written)
                    {
                        if (!writes.TryGetValue(written.Id, out List<IFlowCaptureOperation>? list))
                        {
                            writes[written.Id] = list = [];
                        }

                        list.Add(written);
                    }
                    else if (node is IFlowCaptureReferenceOperation reference && UsedAsReference(reference))
                    {
                        addressed.Add(reference.Id);
                    }
                }
            }
        }

        var ids = new Dictionary<CaptureId, bool>();
        foreach (CaptureId id in addressed)
        {
            if (writes.TryGetValue(id, out List<IFlowCaptureOperation>? list) && list.Count > 1 && list.All(write => IsStorage(write.Value) || write.Value is IFlowCaptureReferenceOperation))
            {
                ids[id] = list.Any(write => IsReadOnlyReference(write.Value));
            }
        }

        _addressCaptures[_cfg] = ids;
        return ids;
    }

    private static bool IsReadOnlyReference(IOperation value) => value switch
    {
        ILocalReferenceOperation local => local.Local.RefKind == RefKind.RefReadOnly,
        IParameterReferenceOperation parameter => parameter.Parameter.RefKind is RefKind.In or RefKind.RefReadOnlyParameter,
        _ => false,
    };

    private bool UsedAsReference(IFlowCaptureReferenceOperation reference) => reference.Parent switch
    {
        IAssignmentOperation assignment => assignment.Target == reference || assignment is ISimpleAssignmentOperation { IsRef: true },
        IArgumentOperation argument => argument.Parameter?.RefKind is not (null or RefKind.None),
        IIncrementOrDecrementOperation => true,
        IInvocationOperation { Instance: { } instance } => instance == reference && reference.Type?.IsValueType == true,
        null => method.RefKind != RefKind.None,
        _ => false,
    };

    private HashSet<CaptureId> AssignedCaptures()
    {
        if (_assignedCaptures.TryGetValue(_cfg, out HashSet<CaptureId>? known))
        {
            return known;
        }

        var ids = new HashSet<CaptureId>();
        foreach (BasicBlock block in _cfg.Blocks)
        {
            foreach (IOperation root in block.Operations.Concat(block.BranchValue is null ? [] : [block.BranchValue]))
            {
                foreach (IOperation node in root.DescendantsAndSelf())
                {
                    if (ReferencedCapture(node) is { } target)
                    {
                        ids.Add(target.Id);
                    }
                }
            }
        }

        _assignedCaptures[_cfg] = ids;
        return ids;
    }

    private OperandId LowerValue(IOperation operation)
    {
        int mark = _checked.Count;
        OperandId value = LowerExpression(operation) ?? throw new UnsupportedConstructException("a void expression is used as a value", operation.Syntax.GetLocation());
        Truncate(mark);
        return value;
    }

    private OperandId? LowerExpression(IOperation operation)
    {
        Location location = operation.Syntax.GetLocation();
        if (_held.TryGetValue(operation, out PlaceId held))
        {
            return Snapshot(_f.Copy(held), SpanOf(operation));
        }

        if (operation.ConstantValue is { HasValue: true } constant && operation.Type is not null)
        {
            return LowerConstant(constant.Value, operation.Type, location);
        }

        if (operation is IPropertyReferenceOperation { Property: { ContainingType: { Name: "Builtin", ContainingNamespace.Name: "CDelta" } } builtin })
        {
            TypeId answered = frontend.Types.Map(builtin.Type, location);
            return Emit(answered, _f.Intrinsic(IrTyper.BuiltinPrefix + builtin.Name.ToLowerInvariant(), []), SpanOf(operation));
        }

        if (operation is IPropertyReferenceOperation { Property: { IsStatic: true } bound } && TypeMapper.WideKind(bound.ContainingType) is { } boundKind)
        {
            return LowerWideBound(bound.Name, frontend.Types.Map(bound.Type, location), boundKind == TypeKind.I128, SpanOf(operation));
        }

        if (operation is IPropertyReferenceOperation { Property: { IsStatic: true } halved }
            && TypeMapper.CorelibNumberKind(halved.ContainingType) == TypeKind.F16)
        {
            return LowerHalfBound(halved.Name, frontend.Types.Map(halved.Type, location));
        }

        if (operation is IPropertyReferenceOperation { Property: { IsStatic: true } importedArray } && frontend.ImportedArrayOf(importedArray) is { } arrayGlobal)
        {
            PlaceId imported = _f.GlobalPlace(arrayGlobal, null);
            TypeId importedType = IrTyper.OfPlace(_module, _body, imported);
            TypeId index = _builder.Primitive(TypeKind.I32);
            OperandId from = _f.Const(_builder.IntConstant(index, 0));
            OperandId to = _f.Const(_builder.IntConstant(index, _module.Types[importedType.Index].B));
            return Emit(frontend.Types.Map(importedArray.Type, location), _f.Slice(imported, from, to), SpanOf(operation));
        }

        if (operation is IFieldReferenceOperation { Instance: { } described } member && TypeMapper.IsTypeInfo(member.Field.ContainingType))
        {
            return TypeInfoMember(member.Field.Name, member.Type!, described, SpanOf(operation));
        }

        if (operation is IPropertyReferenceOperation { Instance: { } subject } computed && TypeMapper.IsTypeInfo(computed.Property.ContainingType))
        {
            return TypeInfoMember(computed.Property.Name, computed.Type!, subject, SpanOf(operation));
        }

        if (operation is IPropertyReferenceOperation stub && HandledMembers.IsStub(stub.Property))
        {
            return ReadPlace(operation, HandlePlace(stub));
        }

        switch (operation)
        {
            case IPropertyReferenceOperation length when length.Property.Name == "Length"
                && (length.Instance?.Type is IArrayTypeSymbol || TypeMapper.IsSpanLike(length.Instance?.Type)):
                return Emit(_builder.Primitive(TypeKind.I32), _f.Len(PlaceOf(length.Instance!)), SpanOf(operation));
            case IFieldReferenceOperation { Field.IsFixedSizeBuffer: true } buffer:
                PlaceId bufferPlace = PlaceOf(buffer);
                TypeId bufferType = IrTyper.OfPlace(_module, _body, bufferPlace);
                return AddressOfFirst(bufferPlace, new TypeId(_module.Types[bufferType.Index].A), frontend.Types.Map(buffer.Type!, location), SpanOf(operation));
            case IFieldReferenceOperation macroField when CSharpFrontend.IsCMacroField(macroField.Field):
                return Emit(frontend.Types.Map(macroField.Type!, operation.Syntax.GetLocation()), _f.CallDirect(frontend.DeclareMacroField(macroField.Field), []), SpanOf(operation));
            case IFieldReferenceOperation:
                return ReadPlace(operation);
            case IArrayElementReferenceOperation:
                return ReadPlace(operation);
            case IFlowCaptureReferenceOperation reference when _targetCaptures.TryGetValue((_cfg, reference.Id), out Target captured):
                return Read(captured, SpanOf(operation));
            case ILocalReferenceOperation or IParameterReferenceOperation or IFlowCaptureReferenceOperation
                or IInstanceReferenceOperation or IDeclarationExpressionOperation:
                return _f.Copy(PlaceOf(operation));
            case IPropertyReferenceOperation { Property.IsIndexer: true } when TypeMapper.IsSpanLike(((IPropertyReferenceOperation)operation).Instance?.Type):
                return _f.Copy(PlaceOf(operation));
            case IPropertyReferenceOperation { Property.Name: "Bytes", Instance: { } text } when TypeMapper.IsString(text.Type):
                TypeId bytesType = frontend.Types.Map(operation.Type!, location);
                return Emit(bytesType, _f.Cast(CastKind.Bitcast, ArithMode.Default, LowerValue(text), bytesType), SpanOf(operation));
            case IPropertyReferenceOperation { Property.Name: "Current", Instance: { } runes } when TypeMapper.IsRuneEnumerator(runes.Type):
                return LowerRuneCurrent(runes, SpanOf(operation));
            case IInvocationOperation { TargetMethod.Name: "GetEnumerator" or "EnumerateRunes" } textEnumeration when TypeMapper.IsString(textEnumeration.TargetMethod.ContainingType):
                return LowerStringEnumerator(textEnumeration);
            case IInvocationOperation { TargetMethod.Name: "GetEnumerator", Instance: { } runeEnumerator } when TypeMapper.IsRuneEnumerator(runeEnumerator.Type):
                return Snapshot(LowerValue(runeEnumerator), SpanOf(runeEnumerator));
            case IInvocationOperation { TargetMethod.Name: "MoveNext" } textAdvance when TypeMapper.IsRuneEnumerator(textAdvance.TargetMethod.ContainingType):
                return LowerStringMoveNext(textAdvance);
            case IPropertyReferenceOperation { Property.GetMethod: { } } userProperty when IsUserAccessor(userProperty.Property):
                return LowerPropertyGet(userProperty);
            case IOperation { Kind: OperationKind.ImplicitIndexerReference } rangeSlice when IsRangeAccess(rangeSlice):
                return LowerRangeSlice(rangeSlice);
            case IOperation { Kind: OperationKind.ImplicitIndexerReference }:
                return _f.Copy(PlaceOf(operation));
            case IIsNullOperation isNull:
                return LowerIsNull(isNull);
            case IArrayCreationOperation or ICollectionExpressionOperation { Type: IArrayTypeSymbol }:
                return LowerArrayValue(operation);
            case ICollectionExpressionOperation collection:
                return LowerCollectionExpression(collection);
            case IInvocationOperation { TargetMethod: { Name: "GetEnumerator", ContainingType.Name: "RangeExtensions" } } rangeEnumeration:
                return LowerRangeEnumerator(rangeEnumeration);
            case IInvocationOperation { TargetMethod: { Name: "MoveNext", ContainingType.Name: "RangeEnumerator" } } rangeAdvance:
                return LowerRangeMoveNext(rangeAdvance);
            case IPropertyReferenceOperation { Property: { Name: "Current", ContainingType.Name: "RangeEnumerator" } } rangeCurrent:
                return _f.Copy(_f.Project(PlaceOf(rangeCurrent.Instance!), ProjectionKind.Field, RangeCurrent));
            case IInvocationOperation { TargetMethod: { Name: "GetEnumerator", ContainingType.Name: "IEnumerable" } } arrayEnumeration:
                return LowerArrayEnumerator(arrayEnumeration);
            case IInvocationOperation { TargetMethod: { Name: "MoveNext", ContainingType.Name: "IEnumerator" } } arrayAdvance:
                return LowerMoveNext(arrayAdvance);
            case IPropertyReferenceOperation { Property: { Name: "Current", ContainingType.Name: "IEnumerator" } }:
                return _f.Copy(PlaceOf(operation));
            case IInvocationOperation { TargetMethod.Name: "GetEnumerator" } enumeration when TypeMapper.IsSpanLike(enumeration.TargetMethod.ContainingType):
                return LowerGetEnumerator(enumeration);
            case IInvocationOperation { TargetMethod.Name: "MoveNext" } advance when advance.TargetMethod.ContainingType is { Name: "Enumerator", ContainingType: { } owner } && TypeMapper.IsSpanLike(owner):
                return LowerMoveNext(advance);
            case IPropertyReferenceOperation { Property.Name: "Current" } current when current.Property.ContainingType is { Name: "Enumerator", ContainingType: { } outer } && TypeMapper.IsSpanLike(outer):
                return _f.Copy(PlaceOf(operation));
            case IOperation { Kind: OperationKind.None } fixedInitializer when fixedInitializer.Syntax.Parent is EqualsValueClauseSyntax { Parent.Parent.Parent: FixedStatementSyntax }:
                return LowerFixedInitializer(fixedInitializer);
            case IOperation { Kind: OperationKind.None } stackAllocation when stackAllocation.Syntax is StackAllocArrayCreationExpressionSyntax:
                return LowerStackAlloc(stackAllocation);
            case IPropertyReferenceOperation { Property.Name: "Value", Instance: { } longValue } when TypeMapper.IsCLong(longValue.Type):
                TypeId machineInteger = frontend.Types.Map(operation.Type!, operation.Syntax.GetLocation());
                return Emit(machineInteger, _f.Cast(CastKind.IntInt, ArithMode.Wrap, Snapshot(LowerValue(longValue), SpanOf(operation)), machineInteger), SpanOf(operation));
            case IPropertyReferenceOperation { Instance: not null } nullableMember when TypeMapper.IsNullable(nullableMember.Instance.Type):
                return LowerNullableMember(nullableMember);
            case IConversionOperation { Operand.Type: not null, OperatorMethod: null } fromNullable when TypeMapper.IsNullable(fromNullable.Operand.Type) && !TypeMapper.IsNullable(fromNullable.Type):
                return _f.Copy(_f.Project(PlaceOf(fromNullable.Operand), ProjectionKind.Payload, 0));
            case IOperation { Kind: OperationKind.None } when IsPointerForm(operation):
                return _f.Copy(PlaceOf(operation));
            case ITupleOperation tuple:
                return LowerTuple(tuple);
            case ITupleBinaryOperation tupleBinary:
                return LowerTupleBinary(tupleBinary);
            case IDeconstructionAssignmentOperation deconstruction:
                return LowerDeconstruction(deconstruction);
            case IIsTypeOperation { ValueOperand.Type: ITypeParameterSymbol typeParameter } isType:
                return TestTypeParameter(isType.TypeOperand, typeParameter, PlaceOf(isType.ValueOperand), null, location, SpanOf(operation));
            case IIsTypeOperation { ValueOperand.Type: INamedTypeSymbol union, TypeOperand.TypeKind: Microsoft.CodeAnalysis.TypeKind.Struct or Microsoft.CodeAnalysis.TypeKind.Interface } isType when TypeMapper.IsUnion(union):
                return TestUnionType(union, isType.TypeOperand, PlaceOf(isType.ValueOperand), location, SpanOf(operation));
            case IIsPatternOperation isPattern:
                return TestPattern(isPattern.Pattern, PlaceOf(isPattern.Value), SpanOf(operation));
            case IObjectCreationOperation creation:
                return LowerObjectCreation(creation);
            case ITypeParameterObjectCreationOperation:
                TypeId created = frontend.Types.Map(operation.Type!, location);
                return Emit(created, _f.CallNew(created), SpanOf(operation));
            case IDefaultValueOperation when TypeMapper.IsNullable(operation.Type):
                TypeId none = frontend.Types.Map(operation.Type!, location);
                return Emit(none, _f.OptionalNone(new TypeId(_module.Types[none.Index].A)), SpanOf(operation));
            case IDefaultValueOperation:
                return Zero(frontend.Types.Map(operation.Type!, location), SpanOf(operation));
            case IAddressOfOperation { Reference: IMethodReferenceOperation { Method: { IsStatic: true } referenced } }:
                frontend.Referenced(referenced, location);
                return _f.FnRef(frontend.Declare(referenced), TypeArguments(referenced));
            case IAddressOfOperation address:
                return LowerAddressOf(address);
            case ITypeOfOperation { TypeOperand: INamedTypeSymbol { IsUnboundGenericType: true } }:
                frontend.Report(CDelta.Diagnostics.DiagnosticCode.CD4010, location, UnboundOutsideIs);
                return _f.Const(_builder.TypeConstant(_builder.Primitive(TypeKind.Void)));
            case ITypeOfOperation typeOf:
                return _f.Const(_builder.TypeConstant(frontend.Types.Map(typeOf.TypeOperand, location)));
            case IFunctionPointerInvocationOperation pointerCall:
                return LowerFunctionPointerCall(pointerCall);
            case IDelegateCreationOperation creation:
                return LowerDelegateCreation(creation);
            case IEventReferenceOperation subscribed:
                return Snapshot(_f.Copy(PlaceOf(subscribed)), SpanOf(subscribed));
            case IEventAssignmentOperation assignment:
                LowerEventAssignment(assignment);
                return null;
            case ISizeOfOperation sizeOf:
                return Emit(_builder.Primitive(TypeKind.I32), _f.SizeOf(frontend.Types.Map(sizeOf.TypeOperand, location)), SpanOf(operation));
            case IParenthesizedOperation parenthesized:
                return LowerExpression(parenthesized.Operand);
            case IUtf8StringOperation utf8:
                return LowerTextBytes(utf8.Value, SpanOf(utf8));
            case IOperation when TryLowerErrorOperation(operation, out OperandId? errorValue):
                return errorValue;
            case IOperation when TryLowerEqualityOperation(operation, out OperandId? equalityValue):
                return equalityValue;
            case IBinaryOperation binary:
                return LowerBinary(binary);
            case IUnaryOperation unary:
                return LowerUnary(unary);
            case IConversionOperation conversion:
                return LowerConversion(conversion);
            case ISimpleAssignmentOperation { IsRef: true } refAssignment:
                return LowerRefAssignment(refAssignment);
            case ISimpleAssignmentOperation { Target: ILocalReferenceOperation or IFieldReferenceOperation } built when BuildsInPlace(built.Value):
                PlaceId stored = PlaceOf(built.Target);
                ConstructInPlace((IObjectCreationOperation)built.Value, stored);
                return IsDeclaredByHeader(built.Target) ? ReadPlace(built.Target, stored) : _f.Copy(stored);
            case ISimpleAssignmentOperation assignment when IsAccessorTarget(assignment.Target):
                return LowerAccessorAssignment(assignment);
            case ISimpleAssignmentOperation assignment:
                return LowerSimpleAssignment(assignment);
            case ICompoundAssignmentOperation compound:
                return LowerCompound(compound);
            case IIncrementOrDecrementOperation increment:
                return LowerIncrement(increment);
            case IInvocationOperation { TargetMethod.RefKind: not RefKind.None } returnsReference:
                return _f.Copy(PlaceOf(returnsReference));
            case IInvocationOperation invocation:
                return LowerInvocation(invocation);
            default:
                throw new UnsupportedConstructException("the construct " + Describe(operation) + " is not supported yet", location);
        }
    }

    private OperandId LowerConstant(object? value, ITypeSymbol type, Location location)
    {
        TypeId typeId = frontend.Types.Map(type, location);
        if (TypeMapper.IsNullable(type))
        {
            SourceSpan constantSpan = frontend.SpanOf(location);
            TypeId payloadType = new(_module.Types[typeId.Index].A);
            return value is null
                ? Emit(typeId, _f.OptionalNone(payloadType), constantSpan)
                : Emit(typeId, _f.OptionalSome(LowerConstant(value, ((INamedTypeSymbol)type).TypeArguments[0], location)), constantSpan);
        }

        if (value is null)
        {
            return _module.Types[typeId.Index].Kind is TypeKind.Dyn or TypeKind.Union
                ? _f.Const(ZeroConstant(typeId))
                : _f.Const(_builder.NullConstant(typeId));
        }

        if (value is bool flag)
        {
            return _f.Const(_builder.BoolConstant(typeId, flag));
        }

        if (value is double or float)
        {
            ulong bits = value is double wide ? BitConverter.DoubleToUInt64Bits(wide) : BitConverter.SingleToUInt32Bits((float)value);
            return _f.Const(_builder.FloatConstant(typeId, bits));
        }

        if (value is string literal)
        {
            return _f.Const(_builder.BytesConstant(typeId, new UTF8Encoding(false, true).GetBytes(literal)));
        }

        Int128 number = value switch
        {
            sbyte v => v,
            byte v => v,
            short v => v,
            ushort v => v,
            int v => v,
            uint v => v,
            long v => v,
            ulong v => v,
            char v => v,
            _ => throw new UnsupportedConstructException("the constant of type " + type.ToDisplayString() + " is not supported yet", location),
        };
        return _f.Const(_builder.IntConstant(typeId, number));
    }

    private ArithMode ModeOf(IOperation operation)
    {
        foreach (SyntaxNode ancestor in operation.Syntax.AncestorsAndSelf())
        {
            switch (ancestor.Kind())
            {
                case SyntaxKind.CheckedExpression:
                case SyntaxKind.CheckedStatement:
                    return ArithMode.Trap;
                case SyntaxKind.UncheckedExpression:
                case SyntaxKind.UncheckedStatement:
                    return ArithMode.Wrap;
            }
        }

        return ArithMode.Default;
    }

    private OperandId Emit(TypeId type, RvalueId rvalue, SourceSpan span)
    {
        LocalId temp = NewTemp(type);
        _f.Assign(_f.LocalPlace(temp), rvalue, span);
        return _f.Copy(_f.LocalPlace(temp));
    }

    private static bool IsPure(IOperation operation) =>
        operation.ConstantValue.HasValue
        || operation is ILocalReferenceOperation or IParameterReferenceOperation or IFlowCaptureReferenceOperation
        || operation is IConversionOperation { Operand: var inner, OperatorMethod: null } && IsPure(inner)
        || operation is IParenthesizedOperation { Operand: var wrapped } && IsPure(wrapped);

    private OperandId Snapshot(OperandId operand, SourceSpan span)
    {
        Operand o = _body.Operands[operand.Index];
        if (o.Kind != OperandKind.Copy)
        {
            return operand;
        }

        return Emit(OperandType(operand), _f.Use(operand), span);
    }

    private static BinOp? BinaryOperator(BinaryOperatorKind kind) => kind switch
    {
        BinaryOperatorKind.Add => BinOp.Add,
        BinaryOperatorKind.Subtract => BinOp.Sub,
        BinaryOperatorKind.Multiply => BinOp.Mul,
        BinaryOperatorKind.Divide => BinOp.Div,
        BinaryOperatorKind.Remainder => BinOp.Rem,
        BinaryOperatorKind.LeftShift => BinOp.Shl,
        BinaryOperatorKind.RightShift => BinOp.Shr,
        BinaryOperatorKind.And => BinOp.And,
        BinaryOperatorKind.Or => BinOp.Or,
        BinaryOperatorKind.ExclusiveOr => BinOp.Xor,
        BinaryOperatorKind.Equals => BinOp.Eq,
        BinaryOperatorKind.NotEquals => BinOp.Ne,
        BinaryOperatorKind.LessThan => BinOp.Lt,
        BinaryOperatorKind.LessThanOrEqual => BinOp.Le,
        BinaryOperatorKind.GreaterThan => BinOp.Gt,
        BinaryOperatorKind.GreaterThanOrEqual => BinOp.Ge,
        _ => null,
    };

    private static bool IsNullLiteral(IOperation operation) =>
        operation.ConstantValue is { HasValue: true, Value: null }
        || operation is IConversionOperation { Operand: var inner } && IsNullLiteral(inner);

    private OperandId? LowerNullComparison(IBinaryOperation binary)
    {
        if (binary.OperatorKind is not (BinaryOperatorKind.Equals or BinaryOperatorKind.NotEquals))
        {
            return null;
        }

        IOperation left = Unconverted(binary.LeftOperand);
        IOperation right = Unconverted(binary.RightOperand);
        IOperation? tested = IsNullable(left.Type) && IsNullLiteral(binary.RightOperand) ? left
            : IsNullable(right.Type) && IsNullLiteral(binary.LeftOperand) ? right
            : null;
        if (tested is null)
        {
            return null;
        }

        SourceSpan span = SpanOf(binary);
        TypeId boolean = _builder.Primitive(TypeKind.Bool);
        if (TypeMapper.IsNullable(tested.Type))
        {
            OperandId present = Emit(boolean, _f.HasPayload(PlaceOf(tested)), span);
            return binary.OperatorKind == BinaryOperatorKind.NotEquals ? present : Emit(boolean, _f.Unop(UnOp.Not, ArithMode.Default, present), span);
        }

        OperandId absent = NullTest(LowerValue(tested), span);
        return binary.OperatorKind == BinaryOperatorKind.Equals ? absent : Emit(boolean, _f.Unop(UnOp.Not, ArithMode.Default, absent), span);

        static bool IsNullable(ITypeSymbol? type) => TypeMapper.IsNullable(type) || IsNullableReference(type);
    }

    private static bool IsNullableReference(ITypeSymbol? type) =>
        type?.TypeKind is Microsoft.CodeAnalysis.TypeKind.Delegate or Microsoft.CodeAnalysis.TypeKind.FunctionPointer
        || type?.TypeKind == Microsoft.CodeAnalysis.TypeKind.Interface && !TypeMapper.IsUnion(type);

    private static IOperation Unconverted(IOperation operation) =>
        operation is IConversionOperation { IsImplicit: true, OperatorMethod: null, Operand: { } inner } && IsNullableReference(inner.Type)
            ? Unconverted(inner)
            : operation;

    private bool IsReferenceValue(TypeId type) => _module.Types[type.Index].Kind is TypeKind.Closure or TypeKind.Fn or TypeKind.Dyn;

    private OperandId NullTest(OperandId value, SourceSpan span) =>
        Emit(_builder.Primitive(TypeKind.Bool), _f.Intrinsic(IrTyper.DynIsNullIntrinsic, [value]), span);

    private OperandId LowerBinary(IBinaryOperation binary)
    {
        if (LowerNullComparison(binary) is { } comparison)
        {
            return comparison;
        }

        Location location = binary.Syntax.GetLocation();
        SourceSpan span = SpanOf(binary);
        if (binary.IsLifted)
        {
            return LowerLiftedBinary(binary, span);
        }

        IOperation typeLeft = WithoutObjectConversion(binary.LeftOperand);
        if ((typeLeft.Type?.ToDisplayString() == "System.Type" || TypeMapper.IsTypeInfo(typeLeft.Type)) && binary.OperatorKind is BinaryOperatorKind.Equals or BinaryOperatorKind.NotEquals)
        {
            BinOp typeComparison = binary.OperatorKind == BinaryOperatorKind.Equals ? BinOp.Eq : BinOp.Ne;
            return Emit(
                _builder.Primitive(TypeKind.Bool),
                _f.Binop(typeComparison, ArithMode.Default, LowerValue(typeLeft), LowerValue(WithoutObjectConversion(binary.RightOperand))),
                span);
        }

        if (TypeMapper.IsString(binary.LeftOperand.Type) && binary.OperatorKind is BinaryOperatorKind.Equals or BinaryOperatorKind.NotEquals)
        {
            OperandId textLeft = Snapshot(LowerValue(binary.LeftOperand), span);
            OperandId equal = TextEquals(textLeft, LowerValue(binary.RightOperand), span);
            return binary.OperatorKind == BinaryOperatorKind.Equals
                ? equal
                : Emit(_builder.Primitive(TypeKind.Bool), _f.Unop(UnOp.Not, ArithMode.Default, equal), span);
        }

        if (UserOperator(binary.OperatorMethod) is { } method)
        {
            OperandId first = LowerValue(binary.LeftOperand);
            if (!IsPure(binary.RightOperand))
            {
                first = Snapshot(first, span);
            }

            return CallOperator(method, [first, Snapshot(LowerValue(binary.RightOperand), span)], ModeOf(binary), span)!.Value;
        }

        bool unsignedShift = binary.OperatorKind == BinaryOperatorKind.UnsignedRightShift;
        BinOp op = unsignedShift ? BinOp.Shr : BinaryOperator(binary.OperatorKind)
            ?? throw new UnsupportedConstructException("the operator " + binary.OperatorKind + " is not supported yet", location);
        OperandId left = LowerValue(binary.LeftOperand);
        if (!IsPure(binary.RightOperand))
        {
            left = Snapshot(left, span);
        }

        OperandId right = LowerValue(binary.RightOperand);
        if (unsignedShift)
        {
            return UnsignedShiftRight(left, right, span);
        }

        bool leftPointer = IsPointer(left);
        bool rightPointer = IsPointer(right);
        if (leftPointer || rightPointer)
        {
            return LowerPointerBinary(binary, op, left, right, span);
        }

        TypeId result = frontend.Types.Map(binary.Type!, location);
        return IsEnumArithmetic(op, left, right)
            ? EnumArithmetic(ModeOf(binary), op, left, right, result, span)
            : Emit(result, _f.Binop(op, ModeOf(binary), left, right), span);
    }

    private bool IsEnum(TypeId type) => !type.IsNone && _module.Types[type.Index].Kind == TypeKind.Enum;

    private bool IsEnumArithmetic(BinOp op, OperandId left, OperandId right) =>
        op is BinOp.Add or BinOp.Sub && (IsEnum(OperandType(left)) || IsEnum(OperandType(right)));

    private OperandId EnumArithmetic(ArithMode mode, BinOp op, OperandId left, OperandId right, TypeId result, SourceSpan span)
    {
        TypeId enumeration = IsEnum(OperandType(left)) ? OperandType(left) : OperandType(right);
        TypeId underlying = _module.Enums[_module.Types[enumeration.Index].A].Underlying;
        OperandId first = EnumOperand(left, underlying, span);
        OperandId value = Emit(underlying, _f.Binop(op, mode, first, EnumOperand(right, underlying, span)), span);
        return IsEnum(result) ? Emit(result, _f.Cast(CastKind.IntEnum, ArithMode.Wrap, value, result), span) : value;
    }

    private OperandId EnumOperand(OperandId operand, TypeId underlying, SourceSpan span)
    {
        if (IsEnum(OperandType(operand)))
        {
            return Emit(underlying, _f.Cast(CastKind.EnumInt, ArithMode.Wrap, operand, underlying), span);
        }

        return OperandType(operand) == underlying ? operand : Converted(operand, underlying, ArithMode.Wrap, span);
    }

    private static IMethodSymbol? UserOperator(IMethodSymbol? method) =>
        method is not null && (!method.IsImplicitlyDeclared || RecordMembers.IsGenerated(method)) && (method.Locations.Any(location => location.IsInSource) || IsInterfaceMember(method)) ? method : null;

    private static bool IsInterfaceMember(IMethodSymbol method) =>
        method.IsStatic && method.ContainingType.TypeKind == Microsoft.CodeAnalysis.TypeKind.Interface;

    private OperandId? CallOperator(IMethodSymbol method, IReadOnlyList<OperandId> arguments, ArithMode mode, SourceSpan span)
    {
        if (method.ContainingType.TypeKind == Microsoft.CodeAnalysis.TypeKind.Interface && method.IsStatic)
        {
            return Emit(CallReturnType(method), _f.CallConstrained(ConstrainedOperator(method, arguments), arguments.ToList(), mode: mode), span);
        }

        FunctionId callee = frontend.Declare(method);
        return Emit(CallReturnType(method), _f.CallDirect(callee, arguments.ToList(), TypeArguments(method)), span);
    }

    private int ConstrainedOperator(IMethodSymbol method, IReadOnlyList<OperandId> arguments)
    {
        foreach (OperandId argument in arguments)
        {
            TypeNode node = _module.Types[OperandType(argument).Index];
            if (node.Kind == TypeKind.Param)
            {
                TypeId contract = frontend.Types.InterfaceType(method.ContainingType, method.Locations.FirstOrDefault() ?? Location.None);
                return _builder.ConstrainedRef(_module.Text(new StringId(node.A)), contract, method.Name);
            }
        }

        throw new UnsupportedConstructException("an operator of an interface needs an operand of a type parameter", method.Locations.FirstOrDefault() ?? Location.None);
    }

    private PlaceId SpillToPlace(OperandId operand, SourceSpan span)
    {
        LocalId temp = NewTemp(OperandType(operand));
        _f.Assign(_f.LocalPlace(temp), _f.Use(operand), span);
        return _f.LocalPlace(temp);
    }

    private OperandId LowerLiftedBinary(IBinaryOperation binary, SourceSpan span)
    {
        Location location = binary.Syntax.GetLocation();
        IMethodSymbol? method = UserOperator(binary.OperatorMethod);
        BinOp op = BinaryOperator(binary.OperatorKind)
            ?? throw new UnsupportedConstructException("the operator " + binary.OperatorKind + " is not supported yet", location);
        if (binary.OperatorKind is BinaryOperatorKind.And or BinaryOperatorKind.Or
            && binary.LeftOperand.Type is INamedTypeSymbol { TypeArguments: [{ SpecialType: SpecialType.System_Boolean }] } lifted
            && TypeMapper.IsNullable(lifted))
        {
            OperandId logicLeft = LowerValue(binary.LeftOperand);
            if (!IsPure(binary.RightOperand))
            {
                logicLeft = Snapshot(logicLeft, span);
            }

            return LiftedLogic(logicLeft, LowerValue(binary.RightOperand), op, span);
        }

        OperandId first = LowerValue(binary.LeftOperand);
        if (!IsPure(binary.RightOperand))
        {
            first = Snapshot(first, span);
        }

        PlaceId left = SpillToPlace(first, span);
        PlaceId right = SpillToPlace(LowerValue(binary.RightOperand), span);
        TypeId boolean = _builder.Primitive(TypeKind.Bool);
        TypeId resultType = frontend.Types.Map(binary.Type!, location);
        bool optionalResult = TypeMapper.IsNullable(binary.Type);
        bool equality = op is BinOp.Eq or BinOp.Ne;
        OperandId leftPresent = Emit(boolean, _f.HasPayload(left), span);
        OperandId rightPresent = Emit(boolean, _f.HasPayload(right), span);
        LocalId result = NewTemp(resultType);
        OperandId initial = equality
            ? Emit(boolean, _f.Binop(op, ArithMode.Default, leftPresent, rightPresent), span)
            : optionalResult
                ? Emit(resultType, _f.OptionalNone(new TypeId(_module.Types[resultType.Index].A)), span)
                : _f.Const(_builder.BoolConstant(boolean, false));
        _f.Assign(_f.LocalPlace(result), _f.Use(initial), span);
        BlockId checkRight = _f.NewBlock();
        BlockId compute = _f.NewBlock();
        BlockId join = _f.NewBlock();
        _f.Branch(leftPresent, checkRight, join, span);
        _f.SetBlock(checkRight);
        _f.Branch(rightPresent, compute, join, span);
        _f.SetBlock(compute);
        OperandId a = _f.Copy(_f.Project(left, ProjectionKind.Payload, 0));
        OperandId b = _f.Copy(_f.Project(right, ProjectionKind.Payload, 0));
        OperandId value = method is not null
            ? CallOperator(method, [a, b], ModeOf(binary), span)!.Value
            : IsEnumArithmetic(op, a, b)
                ? EnumArithmetic(ModeOf(binary), op, a, b, new TypeId(_module.Types[resultType.Index].A), span)
                : Emit(optionalResult ? new TypeId(_module.Types[resultType.Index].A) : boolean, _f.Binop(op, ModeOf(binary), a, b), span);
        OperandId stored = optionalResult ? Emit(resultType, _f.OptionalSome(value), span) : value;
        _f.Assign(_f.LocalPlace(result), _f.Use(stored), span);
        _f.Goto(join, span);
        _f.SetBlock(join);
        return _f.Copy(_f.LocalPlace(result));
    }

    private OperandId LowerLiftedUnary(IUnaryOperation unary, SourceSpan span)
    {
        Location location = unary.Syntax.GetLocation();
        TypeId resultType = frontend.Types.Map(unary.Type!, location);
        TypeId payloadType = new(_module.Types[resultType.Index].A);
        PlaceId operand = SpillToPlace(LowerValue(unary.Operand), span);
        TypeId boolean = _builder.Primitive(TypeKind.Bool);
        OperandId present = Emit(boolean, _f.HasPayload(operand), span);
        LocalId result = NewTemp(resultType);
        _f.Assign(_f.LocalPlace(result), _f.Use(Emit(resultType, _f.OptionalNone(payloadType), span)), span);
        BlockId compute = _f.NewBlock();
        BlockId join = _f.NewBlock();
        _f.Branch(present, compute, join, span);
        _f.SetBlock(compute);
        OperandId value = ApplyUnary(unary, _f.Copy(_f.Project(operand, ProjectionKind.Payload, 0)), payloadType, span);
        _f.Assign(_f.LocalPlace(result), _f.Use(Emit(resultType, _f.OptionalSome(value), span)), span);
        _f.Goto(join, span);
        _f.SetBlock(join);
        return _f.Copy(_f.LocalPlace(result));
    }

    private bool IsPointer(OperandId operand)
    {
        TypeId type = OperandType(operand);
        return !type.IsNone && _module.Types[type.Index].Kind == TypeKind.Ptr;
    }

    private OperandId LowerPointerBinary(IBinaryOperation binary, BinOp op, OperandId left, OperandId right, SourceSpan span)
    {
        if (op >= BinOp.Eq)
        {
            return Emit(_builder.Primitive(TypeKind.Bool), _f.Binop(op, ArithMode.Default, left, right), span);
        }

        if (IsPointer(left) && IsPointer(right))
        {
            OperandId difference = Emit(_builder.Primitive(TypeKind.ISize), _f.Binop(BinOp.Sub, ArithMode.Default, left, right), span);
            TypeId result = frontend.Types.Map(binary.Type!, binary.Syntax.GetLocation());
            return result == OperandType(difference)
                ? difference
                : Emit(result, _f.Cast(CastKind.IntInt, ArithMode.Wrap, difference, result), span);
        }

        OperandId pointer = IsPointer(left) ? left : right;
        OperandId count = ToIndexType(IsPointer(left) ? right : left, span);
        return Emit(OperandType(pointer), _f.Binop(op, ArithMode.Default, pointer, count), span);
    }

    private OperandId LowerUnary(IUnaryOperation unary)
    {
        Location location = unary.Syntax.GetLocation();
        SourceSpan span = SpanOf(unary);
        if (unary.IsLifted)
        {
            return LowerLiftedUnary(unary, span);
        }

        OperandId operand = LowerValue(unary.Operand);
        TypeId type = frontend.Types.Map(unary.Type!, location);
        return ApplyUnary(unary, operand, type, span);
    }

    private OperandId ApplyUnary(IUnaryOperation unary, OperandId operand, TypeId type, SourceSpan span)
    {
        if (UserOperator(unary.OperatorMethod) is { } method)
        {
            return CallOperator(method, [operand], ModeOf(unary), span)!.Value;
        }

        switch (unary.OperatorKind)
        {
            case UnaryOperatorKind.Plus:
                return operand;
            case UnaryOperatorKind.Minus:
                return Emit(type, _f.Unop(UnOp.Neg, ModeOf(unary), operand), span);
            case UnaryOperatorKind.Not:
                return Emit(type, _f.Unop(UnOp.Not, ArithMode.Default, operand), span);
            case UnaryOperatorKind.BitwiseNegation:
                return Emit(type, _f.Unop(UnOp.BitNot, ArithMode.Default, operand), span);
            default:
                throw new UnsupportedConstructException("the operator " + unary.OperatorKind + " is not supported yet", unary.Syntax.GetLocation());
        }
    }

    private OperandId LowerConversion(IConversionOperation conversion)
    {
        Location location = conversion.Syntax.GetLocation();
        if (IsCStringConversion(conversion) && conversion.Operand.ConstantValue is { HasValue: true, Value: string constantText })
        {
            return LowerStringToCString(constantText, conversion, location);
        }

        if (IsLiftedConversion(conversion))
        {
            return LowerLiftedConversion(conversion);
        }

        if (conversion.OperatorMethod is { MethodKind: MethodKind.Conversion } handlers && Events.IsHandlers(handlers.ContainingType))
        {
            return LowerHandlersConversion(conversion);
        }

        if (UserOperator(conversion.OperatorMethod) is { } converter)
        {
            return CallOperator(converter, [Snapshot(LowerValue(conversion.Operand), SpanOf(conversion))], ModeOf(conversion), SpanOf(conversion))!.Value;
        }

        ITypeSymbol target = conversion.Type!;
        ITypeSymbol? source = conversion.Operand.Type;
        if (TypeMapper.IsUnion(target) && source is { TypeKind: Microsoft.CodeAnalysis.TypeKind.Struct })
        {
            int member = frontend.Types.UnionMemberIndex((INamedTypeSymbol)target, source, location);
            if (member < 0)
            {
                throw new UnsupportedConstructException(source.ToDisplayString() + " is not a member of " + target.ToDisplayString(), location);
            }

            return Emit(
                frontend.Types.Map(target, location),
                _f.UnionMake(frontend.Types.Map(target, location), member, Snapshot(LowerValue(conversion.Operand), SpanOf(conversion))),
                SpanOf(conversion));
        }

        if (TypeMapper.IsUnion(target) && TypeMapper.IsUnion(source))
        {
            return LowerValue(conversion.Operand);
        }

        if (source is null && TypeMapper.IsNullable(target) && conversion.Operand.ConstantValue is { HasValue: true, Value: null })
        {
            TypeId optional = frontend.Types.Map(target, location);
            return Emit(optional, _f.OptionalNone(new TypeId(_module.Types[optional.Index].A)), SpanOf(conversion));
        }

        if (source is null && conversion.Operand.ConstantValue is { HasValue: true, Value: null })
        {
            return _f.Const(_builder.NullConstant(frontend.Types.Map(target, location)));
        }

        if (conversion.Operand.ConstantValue is { HasValue: true, Value: string literal }
            && source?.SpecialType == SpecialType.System_String && TypeMapper.IsReadOnlySpan(target))
        {
            return LowerTextBytes(literal, SpanOf(conversion));
        }

        if (conversion.Operand.ConstantValue is { HasValue: true, Value: string text } && source?.SpecialType == SpecialType.System_String
            && target is IPointerTypeSymbol)
        {
            return LowerStringToPointer(text, target, conversion, location);
        }

        if (source?.SpecialType == SpecialType.System_String && TypeMapper.IsReadOnlySpan(target))
        {
            TypeId spanType = frontend.Types.Map(target, location);
            return Emit(spanType, _f.Cast(CastKind.Bitcast, ArithMode.Default, LowerValue(conversion.Operand), spanType), SpanOf(conversion));
        }

        if (conversion.Operand is IPropertyReferenceOperation { Property: { Name: "Current", ContainingType.Name: "IEnumerator" } })
        {
            return _f.Copy(PlaceOf(conversion.Operand));
        }

        if (TypeMapper.IsSpanLike(target) && Unparenthesized(conversion.Operand) is IArrayCreationOperation { DimensionSizes.Length: 1 } stackArray)
        {
            return LowerStackArrayAsSpan(stackArray, frontend.Types.Map(target, location));
        }

        if (source is not null && TypeMapper.IsSpanLike(target) && (source is IArrayTypeSymbol || TypeMapper.IsSpanLike(source)) && !SymbolEqualityComparer.Default.Equals(source, target))
        {
            return LowerSliceOfWhole(conversion.Operand, frontend.Types.Map(target, location), SpanOf(conversion));
        }

        OperandId operand = LowerValue(conversion.Operand);
        if (source is null || SymbolEqualityComparer.Default.Equals(source, target))
        {
            return operand;
        }

        if (TypeMapper.IsNullable(target) && !TypeMapper.IsNullable(source))
        {
            ITypeSymbol payload = ((INamedTypeSymbol)target).TypeArguments[0];
            OperandId value = ConvertValue(operand, source, payload, conversion);
            return Emit(frontend.Types.Map(target, location), _f.OptionalSome(value), SpanOf(conversion));
        }

        return ConvertValue(operand, source, target, conversion);
    }

    private static bool IsLiftedConversion(IConversionOperation conversion) =>
        conversion.Operand.Type is INamedTypeSymbol source && conversion.Type is INamedTypeSymbol target
        && TypeMapper.IsNullable(source) && TypeMapper.IsNullable(target)
        && !SymbolEqualityComparer.Default.Equals(source.TypeArguments[0], target.TypeArguments[0])
        && conversion.OperatorMethod?.Parameters[0].Type is not INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T };

    private OperandId LowerLiftedConversion(IConversionOperation conversion)
    {
        Location location = conversion.Syntax.GetLocation();
        SourceSpan span = SpanOf(conversion);
        ITypeSymbol source = ((INamedTypeSymbol)conversion.Operand.Type!).TypeArguments[0];
        ITypeSymbol target = ((INamedTypeSymbol)conversion.Type!).TypeArguments[0];
        TypeId resultType = frontend.Types.Map(conversion.Type!, location);
        TypeId payloadType = new(_module.Types[resultType.Index].A);
        PlaceId operand = SpillToPlace(LowerValue(conversion.Operand), span);
        OperandId present = Emit(_builder.Primitive(TypeKind.Bool), _f.HasPayload(operand), span);
        LocalId result = NewTemp(resultType);
        _f.Assign(_f.LocalPlace(result), _f.Use(Emit(resultType, _f.OptionalNone(payloadType), span)), span);
        BlockId compute = _f.NewBlock();
        BlockId join = _f.NewBlock();
        _f.Branch(present, compute, join, span);
        _f.SetBlock(compute);
        OperandId held = _f.Copy(_f.Project(operand, ProjectionKind.Payload, 0));
        OperandId value = UserOperator(conversion.OperatorMethod) is { } converter
            ? CallOperator(converter, [Snapshot(held, span)], ModeOf(conversion), span)!.Value
            : ConvertValue(held, source, target, conversion);
        _f.Assign(_f.LocalPlace(result), _f.Use(Emit(resultType, _f.OptionalSome(value), span)), span);
        _f.Goto(join, span);
        _f.SetBlock(join);
        return _f.Copy(_f.LocalPlace(result));
    }

    private OperandId ConvertValue(OperandId operand, ITypeSymbol source, ITypeSymbol target, IConversionOperation conversion)
    {
        Location location = conversion.Syntax.GetLocation();
        TypeId targetType = frontend.Types.Map(target, location);
        TypeId sourceType = frontend.Types.Map(source, location);
        if (sourceType == targetType)
        {
            return operand;
        }

        TypeKind sourceKind = _module.Types[sourceType.Index].Kind;
        TypeKind targetKind = _module.Types[targetType.Index].Kind;
        SourceSpan span = SpanOf(conversion);
        ArithMode mode = conversion.IsImplicit ? ArithMode.Wrap : ModeOf(conversion);
        if (source is INamedTypeSymbol { IsTupleType: true } fromTuple && target is INamedTypeSymbol { IsTupleType: true } toTuple)
        {
            return ConvertTuple(operand, fromTuple, toTuple, conversion);
        }

        if (TypeMapper.IsNullable(target))
        {
            ITypeSymbol payload = ((INamedTypeSymbol)target).TypeArguments[0];
            if (!TypeMapper.IsNullable(source))
            {
                return Emit(targetType, _f.OptionalSome(ConvertValue(operand, source, payload, conversion)), span);
            }

            ITypeSymbol held = ((INamedTypeSymbol)source).TypeArguments[0];
            return Lifted(operand, null, (value, _) => ConvertValue(value, held, payload, conversion), span, targetType);
        }

        if (sourceKind == TypeKind.Dyn && targetKind == TypeKind.Dyn)
        {
            return Emit(targetType, _f.Cast(CastKind.DynUp, ArithMode.Default, operand, targetType), span);
        }

        if (sourceKind == TypeKind.Enum || targetKind == TypeKind.Enum)
        {
            return LowerEnumConversion(operand, sourceType, targetType, conversion, span);
        }

        if (IrTypes.IsInteger(sourceKind) && IrTypes.IsInteger(targetKind))
        {
            return Emit(targetType, _f.Cast(CastKind.IntInt, mode, operand, targetType), span);
        }

        if (IrTypes.IsInteger(sourceKind) && IrTypes.IsFloat(targetKind))
        {
            return Emit(targetType, _f.Cast(CastKind.IntFloat, ArithMode.Default, operand, targetType), span);
        }

        if (IrTypes.IsFloat(sourceKind) && IrTypes.IsFloat(targetKind))
        {
            return Emit(targetType, _f.Cast(CastKind.FloatFloat, ArithMode.Default, operand, targetType), span);
        }

        if (IrTypes.IsFloat(sourceKind) && IrTypes.IsInteger(targetKind))
        {
            return Emit(targetType, _f.Cast(CastKind.FloatInt, ModeOf(conversion), operand, targetType), span);
        }

        if (IsPointerLike(sourceKind) && IsPointerLike(targetKind))
        {
            return Emit(targetType, _f.Cast(CastKind.PtrPtr, ArithMode.Default, operand, targetType), span);
        }

        if (IsPointerLike(sourceKind) && IrTypes.IsInteger(targetKind))
        {
            return Emit(targetType, _f.Cast(CastKind.PtrInt, ArithMode.Default, operand, targetType), span);
        }

        if (IrTypes.IsInteger(sourceKind) && IsPointerLike(targetKind))
        {
            return Emit(targetType, _f.Cast(CastKind.IntPtr, ArithMode.Default, operand, targetType), span);
        }

        throw new UnsupportedConstructException("the conversion from " + source.ToDisplayString() + " to " + target.ToDisplayString() + " is not supported yet", location);
    }

    private OperandId ConvertTuple(OperandId operand, INamedTypeSymbol source, INamedTypeSymbol target, IConversionOperation conversion)
    {
        SourceSpan span = SpanOf(conversion);
        TypeId type = frontend.Types.Map(target, conversion.Syntax.GetLocation());
        PlaceId held = SpillToPlace(operand, span);
        var elements = new List<OperandId>();
        for (int i = 0; i < target.TupleElements.Length; i++)
        {
            OperandId element = _f.Copy(_f.Project(held, ProjectionKind.Field, i));
            ITypeSymbol from = source.TupleElements[i].Type;
            ITypeSymbol to = target.TupleElements[i].Type;
            OperandId converted = UserConversionBetween(from, to, conversion.Syntax) is { } converter
                ? CallOperator(converter, [Snapshot(element, span)], ModeOf(conversion), span)!.Value
                : ConvertValue(element, from, to, conversion);
            elements.Add(Snapshot(converted, span));
        }

        return Emit(type, _f.Aggregate(type, elements), span);
    }

    private IMethodSymbol? UserConversionBetween(ITypeSymbol source, ITypeSymbol target, SyntaxNode syntax)
    {
        var compilation = (CSharpCompilation)frontend.ModelOf(syntax.SyntaxTree).Compilation;
        Conversion conversion = compilation.ClassifyConversion(source, target);
        return conversion.IsUserDefined ? UserOperator(conversion.MethodSymbol) : null;
    }

    private static bool IsPointerLike(TypeKind kind) => kind is TypeKind.Ptr or TypeKind.Fn;

    private OperandId LowerEnumConversion(OperandId operand, TypeId sourceType, TypeId targetType, IConversionOperation conversion, SourceSpan span)
    {
        TypeKind sourceKind = _module.Types[sourceType.Index].Kind;
        TypeKind targetKind = _module.Types[targetType.Index].Kind;
        if (sourceKind == TypeKind.Enum)
        {
            TypeId underlying = _module.Enums[_module.Types[sourceType.Index].A].Underlying;
            operand = Emit(underlying, _f.Cast(CastKind.EnumInt, ArithMode.Wrap, operand, underlying), span);
            sourceType = underlying;
        }

        if (targetKind != TypeKind.Enum)
        {
            return sourceType == targetType
                ? operand
                : Emit(targetType, _f.Cast(CastKind.IntInt, conversion.IsImplicit ? ArithMode.Wrap : ModeOf(conversion), operand, targetType), span);
        }

        TypeId targetUnderlying = _module.Enums[_module.Types[targetType.Index].A].Underlying;
        if (sourceType != targetUnderlying)
        {
            operand = Emit(targetUnderlying, _f.Cast(CastKind.IntInt, conversion.IsImplicit ? ArithMode.Wrap : ModeOf(conversion), operand, targetUnderlying), span);
        }

        return Emit(targetType, _f.Cast(CastKind.IntEnum, ArithMode.Wrap, operand, targetType), span);
    }

    private OperandId LowerTextBytes(string text, SourceSpan span)
    {
        byte[] encoded = new UTF8Encoding(false, true).GetBytes(text);
        TypeId slice = _builder.SliceOf(_builder.Primitive(TypeKind.U8), true);
        return _f.Const(_builder.BytesConstant(slice, encoded));
    }

    private static bool IsCStringConversion(IConversionOperation conversion) =>
        conversion.OperatorMethod is { MethodKind: MethodKind.Conversion, ContainingType: { Name: CStringName, ContainingNamespace: { Name: CStringNamespace, ContainingNamespace.IsGlobalNamespace: true } } };

    private OperandId LowerStringToCString(string text, IConversionOperation conversion, Location location)
    {
        byte[] encoded = new UTF8Encoding(false, true).GetBytes(text);
        TypeId u8 = _builder.Primitive(TypeKind.U8);
        TypeId constType = _builder.Pointer(u8, TypeFlags.Nullable | TypeFlags.Const | TypeFlags.Many);
        OperandId constant = _f.Const(_builder.BytesConstant(constType, encoded));
        TypeId structType = frontend.Types.Map(conversion.Type!, location);
        TypeId fieldType = _builder.Pointer(u8, TypeFlags.Nullable | TypeFlags.Many);
        OperandId pointer = Emit(fieldType, _f.Cast(CastKind.PtrPtr, ArithMode.Default, constant, fieldType), SpanOf(conversion));
        return Emit(structType, _f.Aggregate(structType, [pointer]), SpanOf(conversion));
    }

    private OperandId LowerStringToPointer(string text, ITypeSymbol target, IConversionOperation conversion, Location location)
    {
        if (target is not IPointerTypeSymbol pointer || pointer.PointedAtType.SpecialType != SpecialType.System_Byte)
        {
            throw new UnsupportedConstructException("a string converts only to byte* at this stage", location);
        }

        byte[] encoded = new UTF8Encoding(false, true).GetBytes(text);

        TypeId u8 = _builder.Primitive(TypeKind.U8);
        TypeId constType = _builder.Pointer(u8, TypeFlags.Nullable | TypeFlags.Const | TypeFlags.Many);
        OperandId constant = _f.Const(_builder.BytesConstant(constType, encoded));
        TypeId targetType = frontend.Types.Map(target, location);
        return Emit(targetType, _f.Cast(CastKind.PtrPtr, ArithMode.Default, constant, targetType), SpanOf(conversion));
    }

    private static bool MayWrite(IOperation value) =>
        value.DescendantsAndSelf().Any(part => part is IInvocationOperation or IFunctionPointerInvocationOperation or IObjectCreationOperation
            or IPropertyReferenceOperation or IAssignmentOperation or IIncrementOrDecrementOperation
            or IBinaryOperation { OperatorMethod: not null } or IUnaryOperation { OperatorMethod: not null } or IConversionOperation { OperatorMethod: not null });

    private OperandId LowerSimpleAssignment(ISimpleAssignmentOperation assignment)
    {
        if (!MayWrite(assignment.Value) || assignment.Target is ILocalReferenceOperation or IParameterReferenceOperation or IDiscardOperation or IDeclarationExpressionOperation)
        {
            return LowerAssignment(assignment.Target, LowerValue(assignment.Value), assignment);
        }

        int mark = _checked.Count;
        PlaceId place = Pinned(PlaceOf(assignment.Target), SpanOf(assignment.Target));
        PlaceId[] handles = [.. _checked.Skip(mark)];
        OperandId value = LowerValue(assignment.Value);
        Recheck(handles, SpanOf(assignment));
        return Store(assignment.Target, place, value, assignment);
    }

    private OperandId LowerAssignment(IOperation target, OperandId value, IOperation origin) =>
        Store(target, PlaceOf(target), value, origin);

    private OperandId Store(IOperation target, PlaceId place, OperandId value, IOperation origin)
    {
        RequireWritable(target);
        SourceSpan span = SpanOf(origin);
        _f.Assign(place, _f.Use(Reconciled(value, IrTyper.OfPlace(_module, _body, place), span)), span);
        return IsDeclaredByHeader(target) ? ReadPlace(target, place) : _f.Copy(place);
    }

    private static bool IsDeclaredByHeader(IOperation target) => target is IFieldReferenceOperation or IArrayElementReferenceOperation;

    private OperandId ReadPlace(IOperation operation) => ReadPlace(operation, PlaceOf(operation));

    private OperandId ReadPlace(IOperation operation, PlaceId place)
    {
        if (operation.Type is null)
        {
            return _f.Copy(place);
        }

        TypeId view = frontend.Types.Map(operation.Type, operation.Syntax.GetLocation());
        SourceSpan span = SpanOf(operation);
        return Reconciled(_f.Copy(place), view, span);
    }

    private TypeId ViewOf(IOperation target, PlaceId place) =>
        IsDeclaredByHeader(target) && target.Type is not null && frontend.Types.Map(target.Type, target.Syntax.GetLocation()) is var view && CanReconcile(IrTyper.OfPlace(_module, _body, place), view)
            ? view
            : IrTyper.OfPlace(_module, _body, place);

    private bool CanReconcile(TypeId from, TypeId to)
    {
        TypeKind source = _module.Types[from.Index].Kind;
        TypeKind target = _module.Types[to.Index].Kind;
        return from != to && ((IsPointerLike(source) && IsPointerLike(target)) || (IrTypes.IsInteger(source) && IrTypes.IsInteger(target)));
    }

    private OperandId Reconciled(OperandId operand, TypeId target, SourceSpan span)
    {
        TypeId actual = OperandType(operand);
        if (!CanReconcile(actual, target))
        {
            return operand;
        }

        return IrTypes.IsInteger(_module.Types[actual.Index].Kind)
            ? Emit(target, _f.Cast(CastKind.IntInt, ArithMode.Wrap, operand, target), span)
            : Emit(target, _f.Cast(CastKind.PtrPtr, ArithMode.Default, operand, target), span);
    }

    private static bool IsPointerForm(IOperation operation) =>
        operation.Syntax.IsKind(SyntaxKind.PointerIndirectionExpression)
        || operation.Syntax.IsKind(SyntaxKind.ElementAccessExpression)
        || operation.Syntax.Parent?.IsKind(SyntaxKind.PointerMemberAccessExpression) == true;

    private PlaceId PlaceOf(IOperation target)
    {
        if (_held.TryGetValue(target, out PlaceId pinned))
        {
            return pinned;
        }

        switch (target)
        {
            case ILocalReferenceOperation local when CapturedPlace(local.Local) is { } capturedLocal:
                return capturedLocal;
            case IParameterReferenceOperation parameter when CapturedPlace(parameter.Parameter) is { } capturedParameter:
                return capturedParameter;
            case ILocalReferenceOperation local:
                return ValuePlace(LocalOf(local.Local, SpanOf(target)), local.Local.RefKind);
            case IParameterReferenceOperation parameter when !_locals.ContainsKey(parameter.Parameter)
                && frontend.Types.PrimaryFieldIndex(method.ContainingType, parameter.Parameter) is var captured and >= 0:
                return _f.Project(_f.DerefPlace(_thisLocal), ProjectionKind.Field, captured);
            case IParameterReferenceOperation parameter:
                return ValuePlace(_locals[parameter.Parameter], parameter.Parameter.RefKind);
            case IFlowCaptureReferenceOperation reference when AddressCaptures().ContainsKey(reference.Id):
                Recheck(_captureChecks.GetValueOrDefault((_cfg, reference.Id), []), SpanOf(reference));
                return _f.DerefPlace(_captures[(_cfg, reference.Id)]);
            case IFlowCaptureReferenceOperation reference:
                Recheck(_captureChecks.GetValueOrDefault((_cfg, reference.Id), []), SpanOf(reference));
                return _captureAliases.TryGetValue((_cfg, reference.Id), out PlaceId alias)
                    ? alias
                    : _f.LocalPlace(_captures[(_cfg, reference.Id)]);
            case IParenthesizedOperation parenthesized:
                return PlaceOf(parenthesized.Operand);
            case IConversionOperation { IsImplicit: true, Conversion.IsIdentity: true } unchanged:
                return PlaceOf(unchanged.Operand);
            case IInstanceReferenceOperation:
                return _f.DerefPlace(_thisLocal);
            case IDeclarationExpressionOperation declaration:
                return PlaceOf(declaration.Expression);
            case IInvocationOperation { TargetMethod.RefKind: not RefKind.None } returnsReference:
                OperandId pointer = LowerInvocation(returnsReference)!.Value;
                LocalId held = NewTemp(OperandType(pointer));
                _f.Assign(_f.LocalPlace(held), _f.Use(pointer), SpanOf(returnsReference));
                return _f.DerefPlace(held);
            case IPropertyReferenceOperation handled when HandledMembers.IsStub(handled.Property):
                return HandlePlace(handled);
            case IPropertyReferenceOperation { Property: { RefKind: not RefKind.None, GetMethod: { } } } userReference when IsUserAccessor(userReference.Property):
                OperandId referenced = LowerDirectCall(userReference.Property.GetMethod!, userReference.Instance, userReference.Arguments, null, SpanOf(userReference))!.Value;
                LocalId heldReference = NewTemp(OperandType(referenced));
                _f.Assign(_f.LocalPlace(heldReference), _f.Use(referenced), SpanOf(userReference));
                return _f.DerefPlace(heldReference);
            case IDiscardOperation discard:
                return _f.LocalPlace(NewTemp(discard.Type!, discard.Syntax.GetLocation()));
            case IOperation { Kind: OperationKind.ImplicitIndexerReference } implicitIndexer:
                return ImplicitElementPlace(implicitIndexer);
            case IPropertyReferenceOperation { Property: { Name: "Current" } } current when IsEnumeratorMember(current.Property.ContainingType):
                PlaceId enumerator = PlaceOf(current.Instance!);
                PlaceId items = _f.Project(enumerator, ProjectionKind.Field, EnumeratorItems);
                OperandId at = _f.Copy(_f.Project(enumerator, ProjectionKind.Field, EnumeratorIndex));
                return _f.Project(items, ProjectionKind.Index, at.Index);
            case IPropertyReferenceOperation { Property.IsIndexer: true } indexer when TypeMapper.IsSpanLike(indexer.Instance?.Type):
                PlaceId container = PlaceOf(indexer.Instance!);
                OperandId currentIndex = LowerValue(indexer.Arguments[0].Value);
                return _f.Project(container, ProjectionKind.Index, currentIndex.Index);
            case IPropertyReferenceOperation { Property.Name: "Value" } payload when TypeMapper.IsNullable(payload.Instance?.Type):
                return _f.Project(PlaceOf(payload.Instance!), ProjectionKind.Payload, 0);
            case IArrayElementReferenceOperation element:
                PlaceId array = PlaceOf(element.ArrayReference);
                OperandId position = LowerValue(element.Indices[0]);
                return _f.Project(array, ProjectionKind.Index, position.Index);
            case IFieldReferenceOperation field when field.Field.IsStatic && !CSharpFrontend.IsCMacroField(field.Field):
                Location declared = field.Syntax.GetLocation();
                return _f.GlobalPlace(
                    frontend.DeclareGlobal(field.Field),
                    field.Field.ContainingType.IsGenericType
                        ? [.. TypeMapper.AllTypeArguments(field.Field.ContainingType).Select(argument => frontend.Types.Map(argument, declared))]
                        : null);
            case IEventReferenceOperation subscribed:
                return EventPlace(subscribed);
            case IFieldReferenceOperation field when !TypeMapper.IsTypeInfo(field.Field.ContainingType):
                PlaceId owner = PlaceOf(field.Instance!);
                int index = frontend.Types.FieldIndex((INamedTypeSymbol)field.Field.ContainingType, field.Field);
                PlaceId stored = _f.Project(owner, ProjectionKind.Field, index);
                return field.Field.RefKind == RefKind.None
                    ? stored
                    : _f.DerefPlace(Spill(_f.Copy(stored), SpanOf(field)));
            case IOperation { Kind: OperationKind.None } when target.Syntax.IsKind(SyntaxKind.PointerIndirectionExpression)
                || target.Syntax.Parent?.IsKind(SyntaxKind.PointerMemberAccessExpression) == true:
                return _f.DerefPlace(PointerLocal(target.ChildOperations.First()));
            case IOperation { Kind: OperationKind.None } when target.Syntax.IsKind(SyntaxKind.ElementAccessExpression):
                return ElementThroughPointer(target);
            default:
                OperandId value = LowerValue(target);
                LocalId spill = NewTemp(OperandType(value));
                _f.Assign(_f.LocalPlace(spill), _f.Use(value), SpanOf(target));
                return _f.LocalPlace(spill);
        }
    }

    private PlaceId ValuePlace(LocalId local, RefKind kind) =>
        kind == RefKind.None ? _f.LocalPlace(local) : _f.DerefPlace(local);

    private LocalId PointerLocal(IOperation pointer)
    {
        OperandId value = LowerValue(pointer);
        Operand operand = _body.Operands[value.Index];
        if (operand.Kind == OperandKind.Copy)
        {
            Place place = _body.Places[operand.A];
            if (place.Base == PlaceBase.Local && place.Projections.Count == 0)
            {
                return new LocalId(place.Id);
            }
        }

        LocalId spill = NewTemp(OperandType(value));
        _f.Assign(_f.LocalPlace(spill), _f.Use(value), SpanOf(pointer));
        return spill;
    }

    private PlaceId ElementThroughPointer(IOperation access)
    {
        IOperation[] children = access.ChildOperations.ToArray();
        SourceSpan span = SpanOf(access);
        OperandId pointer = LowerValue(children[0]);
        OperandId offset = ToIndexType(LowerValue(children[1]), span);
        TypeId pointerType = OperandType(pointer);
        OperandId moved = Emit(pointerType, _f.Binop(BinOp.Add, ArithMode.Default, pointer, offset), span);
        Operand operand = _body.Operands[moved.Index];
        return _f.DerefPlace(new LocalId(_body.Places[operand.A].Id));
    }

    private OperandId ToIndexType(OperandId value, SourceSpan span)
    {
        TypeId isize = _builder.Primitive(TypeKind.ISize);
        return OperandType(value) == isize ? value : Emit(isize, _f.Cast(CastKind.IntInt, ArithMode.Wrap, value, isize), span);
    }

    private OperandId LowerCompound(ICompoundAssignmentOperation compound)
    {
        Location location = compound.Syntax.GetLocation();
        if (InstanceOperator(compound.OperatorMethod) is { } member)
        {
            return LowerInstanceOperator(member, compound.Target, compound.Value, SpanOf(compound));
        }

        bool unsignedShift = compound.OperatorKind == BinaryOperatorKind.UnsignedRightShift;
        BinOp op = unsignedShift ? BinOp.Shr : BinaryOperator(compound.OperatorKind)
            ?? throw new UnsupportedConstructException("the operator " + compound.OperatorKind + " is not supported yet", location);
        SourceSpan span = SpanOf(compound);
        Target target = TargetOf(compound.Target);
        TypeId stored = StoredType(target);
        TypeId type = ViewOf(compound.Target, target);
        if (target.Accessor is null && target.Current is null && !IsPure(compound.Value))
        {
            target = target with { Place = Pinned(target.Place, span) };
        }

        OperandId current = Reconciled(target.Current ?? Snapshot(Read(target, span), span), type, span);
        OperandId right = LowerValue(compound.Value);
        OperandId result = !compound.IsLifted
            ? Combined(compound, op, current, right, type, span)
            : IsThreeValued(op, type)
                ? LiftedLogic(current, right, op, span)
                : Lifted(current, right, (left, other) => Combined(compound, op, left, other, PayloadOf(type), span), span);
        if (target.Accessor is not null)
        {
            OperandId assigned = Snapshot(result, span);
            Write(target, Reconciled(assigned, stored, span), span);
            return assigned;
        }

        Write(target, Reconciled(result, stored, span), span);
        return Reconciled(_f.Copy(target.Place), type, span);
    }

    private static IMethodSymbol? InstanceOperator(IMethodSymbol? method) =>
        UserOperator(method) is { IsStatic: false } member ? member : null;

    private OperandId LowerInstanceOperator(IMethodSymbol method, IOperation changed, IOperation? value, SourceSpan span)
    {
        Target target = TargetOf(changed);
        PlaceId place = Pinned(target.Place, span);
        List<OperandId> arguments = value is null ? [] : [Snapshot(LowerValue(value), span)];
        ITypeSymbol owner = changed.Type!;
        RefKind? extension = method.ContainingType.IsExtension ? method.ContainingType.ExtensionParameter!.RefKind : null;
        bool mutable = extension is null or RefKind.Ref;
        TypeId pointer = _builder.Pointer(IrTyper.OfPlace(_module, _body, place), mutable ? TypeFlags.None : TypeFlags.Const);
        arguments.Insert(0, extension == RefKind.None ? Snapshot(_f.Copy(place), span) : Emit(pointer, _f.Addr(place, mutable), span));
        if (method.ContainingType.TypeKind == Microsoft.CodeAnalysis.TypeKind.Interface && owner is ITypeParameterSymbol parameter)
        {
            TypeId contract = frontend.Types.InterfaceType(method.ContainingType, method.Locations.FirstOrDefault() ?? Location.None);
            _f.CallStatement(_f.CallConstrained(_builder.ConstrainedRef(parameter.Name, contract, method.Name), arguments), span);
        }
        else
        {
            _f.CallStatement(_f.CallDirect(frontend.Declare(method), arguments, TypeArguments(method)), span);
        }

        return _f.Copy(place);
    }

    private OperandId Combined(ICompoundAssignmentOperation compound, BinOp op, OperandId current, OperandId right, TypeId type, SourceSpan span)
    {
        IMethodSymbol? inward = UserConversion(compound.InConversion);
        IMethodSymbol? outward = UserConversion(compound.OutConversion);
        if (inward is null && outward is null)
        {
            return Computed(compound, op, current, right, type, span);
        }

        ArithMode mode = ModeOf(compound);
        if (inward is not null)
        {
            current = CallOperator(inward, [current], mode, span)!.Value;
        }

        OperandId result = UserOperator(compound.OperatorMethod) is { } method
            ? CallOperator(method, [current, Snapshot(right, span)], mode, span)!.Value
            : Computed(compound, op, current, right, inward is null ? type : OperandType(current), span);
        return outward is null ? Reconciled(result, type, span) : CallOperator(outward, [result], mode, span)!.Value;
    }

    private static IMethodSymbol? UserConversion(CommonConversion conversion) =>
        conversion.IsUserDefined ? UserOperator(conversion.MethodSymbol) : null;

    private OperandId Computed(ICompoundAssignmentOperation compound, BinOp op, OperandId current, OperandId right, TypeId type, SourceSpan span)
    {
        ArithMode mode = ModeOf(compound);
        if (UserOperator(compound.OperatorMethod) is { } method)
        {
            return Reconciled(CallOperator(method, [current, Snapshot(right, span)], mode, span)!.Value, type, span);
        }

        bool unsignedShift = compound.OperatorKind == BinaryOperatorKind.UnsignedRightShift;
        if (_module.Types[type.Index].Kind == TypeKind.Ptr)
        {
            return Emit(type, _f.Binop(op, ArithMode.Default, current, ToIndexType(right, span)), span);
        }

        if (IsEnumArithmetic(op, current, right))
        {
            return EnumArithmetic(mode, op, current, right, type, span);
        }

        if (IsPromoted(type))
        {
            OperandId promoted = PromotedOperation(unsignedShift, mode, op, Converted(current, _builder.Primitive(TypeKind.I32), mode, span), right, span);
            return Converted(promoted, type, op is BinOp.Shl or BinOp.Shr ? ArithMode.Wrap : mode, span);
        }

        return unsignedShift ? UnsignedShiftRight(current, right, span) : Emit(type, _f.Binop(op, mode, current, right), span);
    }

    private TypeId PayloadOf(TypeId optional) => new(_module.Types[optional.Index].A);

    private bool IsOptional(TypeId type) => _module.Types[type.Index].Kind == TypeKind.Optional;

    private bool IsThreeValued(BinOp op, TypeId optional) =>
        op is BinOp.And or BinOp.Or && _module.Types[PayloadOf(optional).Index].Kind == TypeKind.Bool;

    private OperandId Lifted(OperandId left, OperandId? right, Func<OperandId, OperandId, OperandId> compute, SourceSpan span, TypeId? produced = null)
    {
        TypeId boolean = _builder.Primitive(TypeKind.Bool);
        TypeId optional = produced ?? OperandType(left);
        PlaceId first = SpillToPlace(left, span);
        PlaceId? second = right is { } other && IsOptional(OperandType(other)) ? SpillToPlace(other, span) : null;
        LocalId result = NewTemp(optional);
        _f.Assign(_f.LocalPlace(result), _f.Use(Emit(optional, _f.OptionalNone(PayloadOf(optional)), span)), span);
        BlockId present = _f.NewBlock();
        BlockId join = _f.NewBlock();
        _f.Branch(Emit(boolean, _f.HasPayload(first), span), present, join, span);
        _f.SetBlock(present);
        if (second is { } checkedPlace)
        {
            BlockId both = _f.NewBlock();
            _f.Branch(Emit(boolean, _f.HasPayload(checkedPlace), span), both, join, span);
            _f.SetBlock(both);
        }

        OperandId a = _f.Copy(_f.Project(first, ProjectionKind.Payload, 0));
        OperandId b = second is { } place ? _f.Copy(_f.Project(place, ProjectionKind.Payload, 0)) : right.GetValueOrDefault();
        _f.Assign(_f.LocalPlace(result), _f.Use(Emit(optional, _f.OptionalSome(compute(a, b)), span)), span);
        _f.Goto(join, span);
        _f.SetBlock(join);
        return _f.Copy(_f.LocalPlace(result));
    }

    private OperandId LiftedLogic(OperandId left, OperandId right, BinOp op, SourceSpan span)
    {
        TypeId boolean = _builder.Primitive(TypeKind.Bool);
        TypeId optional = OperandType(left);
        bool absorbing = op == BinOp.Or;
        PlaceId first = SpillToPlace(left, span);
        PlaceId second = SpillToPlace(right, span);
        LocalId result = NewTemp(optional);
        _f.Assign(_f.LocalPlace(result), _f.Use(Emit(optional, _f.OptionalNone(boolean), span)), span);
        BlockId readFirst = _f.NewBlock();
        BlockId checkSecond = _f.NewBlock();
        BlockId readSecond = _f.NewBlock();
        BlockId neither = _f.NewBlock();
        BlockId both = _f.NewBlock();
        BlockId absorbed = _f.NewBlock();
        BlockId join = _f.NewBlock();
        _f.Branch(Emit(boolean, _f.HasPayload(first), span), readFirst, checkSecond, span);
        _f.SetBlock(readFirst);
        BranchOnAbsorbing(first, checkSecond);
        _f.SetBlock(checkSecond);
        _f.Branch(Emit(boolean, _f.HasPayload(second), span), readSecond, join, span);
        _f.SetBlock(readSecond);
        BranchOnAbsorbing(second, neither);
        _f.SetBlock(neither);
        _f.Branch(Emit(boolean, _f.HasPayload(first), span), both, join, span);
        _f.SetBlock(both);
        Store(!absorbing);
        _f.SetBlock(absorbed);
        Store(absorbing);
        _f.SetBlock(join);
        return _f.Copy(_f.LocalPlace(result));

        void BranchOnAbsorbing(PlaceId operand, BlockId otherwise)
        {
            OperandId value = _f.Copy(_f.Project(operand, ProjectionKind.Payload, 0));
            _f.Branch(value, absorbing ? absorbed : otherwise, absorbing ? otherwise : absorbed, span);
        }

        void Store(bool value)
        {
            OperandId constant = _f.Const(_builder.BoolConstant(boolean, value));
            _f.Assign(_f.LocalPlace(result), _f.Use(Emit(optional, _f.OptionalSome(constant), span)), span);
            _f.Goto(join, span);
        }
    }

    private OperandId PromotedOperation(bool unsignedShift, ArithMode mode, BinOp op, OperandId left, OperandId right, SourceSpan span) =>
        unsignedShift ? UnsignedShiftRight(left, right, span) : Promoted(mode, op, left, right, span);

    private OperandId UnsignedShiftRight(OperandId value, OperandId count, SourceSpan span)
    {
        TypeId type = OperandType(value);
        TypeKind? unsigned = _module.Types[type.Index].Kind switch
        {
            TypeKind.I8 => TypeKind.U8,
            TypeKind.I16 => TypeKind.U16,
            TypeKind.I32 => TypeKind.U32,
            TypeKind.I64 => TypeKind.U64,
            TypeKind.I128 => TypeKind.U128,
            TypeKind.ISize => TypeKind.USize,
            _ => null,
        };
        if (unsigned is null)
        {
            return Emit(type, _f.Binop(BinOp.Shr, ArithMode.Wrap, value, count), span);
        }

        TypeId bits = _builder.Primitive(unsigned.Value);
        OperandId shifted = Emit(bits, _f.Binop(BinOp.Shr, ArithMode.Wrap, Converted(value, bits, ArithMode.Wrap, span), count), span);
        return Converted(shifted, type, ArithMode.Wrap, span);
    }

    private bool IsPromoted(TypeId type) => _module.Types[type.Index].Kind is TypeKind.I8 or TypeKind.U8 or TypeKind.I16 or TypeKind.U16;

    private OperandId Promoted(ArithMode mode, BinOp op, OperandId left, OperandId right, SourceSpan span) =>
        Emit(_builder.Primitive(TypeKind.I32), _f.Binop(op, mode, left, right), span);

    private OperandId Converted(OperandId operand, TypeId target, ArithMode mode, SourceSpan span) =>
        Emit(target, _f.Cast(CastKind.IntInt, mode, operand, target), span);

    private OperandId LowerIncrement(IIncrementOrDecrementOperation increment)
    {
        SourceSpan span = SpanOf(increment);
        if (InstanceOperator(increment.OperatorMethod) is { } member)
        {
            return LowerInstanceOperator(member, increment.Target, null, span);
        }

        Target target = TargetOf(increment.Target);
        TypeId stored = StoredType(target);
        TypeId type = ViewOf(increment.Target, target);
        OperandId before = Reconciled(target.Current ?? Snapshot(Read(target, span), span), type, span);
        OperandId updated = increment.IsLifted
            ? Lifted(before, null, (value, _) => Stepped(increment, value, PayloadOf(type), span), span)
            : Stepped(increment, before, type, span);
        if (target.Accessor is not null)
        {
            OperandId assigned = Snapshot(updated, span);
            Write(target, Reconciled(assigned, stored, span), span);
            return increment.IsPostfix ? before : assigned;
        }

        Write(target, Reconciled(updated, stored, span), span);
        return increment.IsPostfix ? before : Reconciled(_f.Copy(target.Place), type, span);
    }

    private OperandId Stepped(IIncrementOrDecrementOperation increment, OperandId value, TypeId type, SourceSpan span)
    {
        if (UserOperator(increment.OperatorMethod) is { } method)
        {
            return CallOperator(method, [value], ModeOf(increment), span)!.Value;
        }

        TypeKind incrementKind = _module.Types[type.Index].Kind;
        if (incrementKind == TypeKind.Struct)
        {
            throw new UnsupportedConstructException("++ and -- through a conversion to a number are not supported yet", increment.Syntax.GetLocation());
        }

        TypeId step = incrementKind == TypeKind.Enum ? _module.Enums[_module.Types[type.Index].A].Underlying : type;
        OperandId one = _f.Const(incrementKind switch
        {
            TypeKind.Ptr => _builder.IntConstant(_builder.Primitive(TypeKind.ISize), 1),
            TypeKind.F16 => _builder.FloatConstant(type, HalfOneBits),
            TypeKind.F32 => _builder.FloatConstant(type, BitConverter.SingleToUInt32Bits(1f)),
            TypeKind.F64 => _builder.FloatConstant(type, BitConverter.DoubleToUInt64Bits(1d)),
            _ => _builder.IntConstant(step, 1),
        });
        BinOp op = increment.Kind == OperationKind.Increment ? BinOp.Add : BinOp.Sub;
        return IsEnum(type)
            ? EnumArithmetic(ModeOf(increment), op, value, one, type, span)
            : Emit(type, _f.Binop(op, ModeOf(increment), value, one), span);
    }

    private OperandId? LowerInvocation(IInvocationOperation invocation)
    {
        Location location = invocation.Syntax.GetLocation();
        SourceSpan span = SpanOf(invocation);
        IMethodSymbol target = invocation.TargetMethod;
        if (HandledMembers.IsStub(target))
        {
            return LowerHandleCall(invocation, span);
        }

        if (TypeMapper.IsTypeInfo(target.ContainingType))
        {
            return target.Name == "Of"
                ? _f.Const(_builder.TypeConstant(frontend.Types.Map(target.TypeArguments[0], location), TypeKind.ComptimeTypeInfo))
                : target.Name is "Implements" or "Implementation"
                    ? LowerImplementationQuery(invocation, span)
                    : TypeInfoMember(target.Name, target.ReturnType, invocation.Instance!, span);
        }

        if (DisposedDelegate(invocation) is { } disposed)
        {
            LowerDelegateDispose(disposed, span);
            return null;
        }

        if (IsAttributeIs(target))
        {
            OperandId described = LowerValue(invocation.Instance!);
            IOperation asked = invocation.Arguments[0].Value;
            OperandId type = asked is ITypeOfOperation { TypeOperand: INamedTypeSymbol { TypeKind: Microsoft.CodeAnalysis.TypeKind.Class } attributeClass }
                ? _f.Const(_builder.TypeConstant(frontend.Types.AttributeClass(attributeClass, location)))
                : LowerValue(asked);
            return Emit(_builder.Primitive(TypeKind.Bool), _f.Intrinsic(IrTyper.AttributeIsIntrinsic, [described, type]), span);
        }

        if (LowerHookCall(invocation, span, out OperandId? hooked))
        {
            return hooked;
        }

        if (target is { Name: "Value", ContainingType: { Name: TypeMapper.ArgumentInfoName, ContainingNamespace.Name: "CDelta" } })
        {
            return LowerArgumentValue(invocation, frontend.Types.Map(target.TypeArguments[0], location), span);
        }

        if (target is { Name: "As", ContainingType: { Name: TypeMapper.MethodInfoName, ContainingNamespace.Name: "CDelta" } })
        {
            TypeId bound = frontend.Types.Map(target.TypeArguments[0], location);
            OperandId described = LowerValue(invocation.Instance!);
            return Emit(bound, _f.Intrinsic(IrTyper.MethodInfoAsIntrinsic, [described, _f.Const(_builder.TypeConstant(bound))]), span);
        }

        if (target.ContainingType.ToDisplayString() == MemoryMarshalType && target.Name is "CreateSpan" or "CreateReadOnlySpan")
        {
            return LowerSpanFromReference(invocation, span);
        }

        if (target is { Name: "SkipInit", ContainingType.Name: "Unsafe" } && target.ContainingType.ToDisplayString() == "System.Runtime.CompilerServices.Unsafe")
        {
            PlaceId skipped = PlaceOf(invocation.Arguments[0].Value);
            _f.Assign(skipped, _f.Use(_f.Undef(IrTyper.OfPlace(_module, _body, skipped))), span);
            return null;
        }

        if (IsHalfComparison(target))
        {
            return LowerHalfComparison(invocation, target, span);
        }

        if (IsAtomicMember(target))
        {
            return LowerAtomic(invocation, target, span);
        }

        if (IsClassifier(target))
        {
            return LowerClassifier(invocation, target, span);
        }

        if (IsMathMember(target))
        {
            return LowerMath(invocation, target, span);
        }

        if (target.ContainingType.ToDisplayString() == "System.Runtime.CompilerServices.Unsafe" && LowerUnsafe(invocation, target, span) is { } raw)
        {
            return raw;
        }

        if (target is { Name: "Option", ContainingType: { Name: "Builtin", ContainingNamespace.Name: "CDelta" } })
        {
            TypeId requested = frontend.Types.Map(target.TypeArguments[0], location);
            OperandId named = LowerValue(invocation.Arguments[0].Value);
            return Emit(requested, _f.Intrinsic(IrTyper.BuiltinOptionIntrinsic, [_f.Const(_builder.TypeConstant(requested)), named]), span);
        }

        if (target is { Name: "Of", ContainingType: { Name: "CTableMask", ContainingNamespace.Name: "CDelta" } })
        {
            CTableInfo contract = CTables.Of(target.TypeArguments[1])
                ?? throw new UnsupportedConstructException(target.TypeArguments[1].ToDisplayString() + " is not the interface of a C table", location);
            return LowerImplementedMask(contract, target.TypeArguments[0], location, span);
        }

        if (target is { Name: "Embed", ContainingType: { Name: "Intrinsics", ContainingNamespace.Name: "CDelta" } })
        {
            TypeId bytes = frontend.Types.Map(target.ReturnType, location);
            return Emit(bytes, _f.Intrinsic(IrTyper.EmbedIntrinsic, [LowerValue(invocation.Arguments[0].Value)]), span);
        }

        if (target is { Name: "CompileError", ContainingType: { Name: "Intrinsics", ContainingNamespace.Name: "CDelta" } })
        {
            var lowered = new OperandId[invocation.Arguments.Length];
            foreach (IArgumentOperation argument in invocation.Arguments)
            {
                lowered[argument.Parameter!.Ordinal] = LowerValue(argument.Value);
            }

            _f.IntrinsicStatement(_f.Intrinsic(IrTyper.CompileErrorIntrinsic, lowered), span);
            return null;
        }

        if (target is { Name: "Comptime", ContainingType: { Name: "Intrinsics", ContainingNamespace.Name: "CDelta" } })
        {
            return LowerComptime(invocation, span);
        }

        if (target.ContainingType.TypeKind == Microsoft.CodeAnalysis.TypeKind.Interface
            && invocation.Instance?.Type is { TypeKind: Microsoft.CodeAnalysis.TypeKind.Struct } receiver
            && receiver.FindImplementationForInterfaceMember(target) is IMethodSymbol implementation)
        {
            target = implementation;
        }

        if (target is { Name: "PrintErrorTrace", ContainingType: { Name: "Intrinsics", ContainingNamespace.Name: "CDelta" } })
        {
            _f.IntrinsicStatement(_f.Intrinsic(IrTyper.TracePrintIntrinsic, []), span);
            return null;
        }

        if (target is { Name: "Overlaps", ContainingType: { Name: "Intrinsics", ContainingNamespace.Name: "CDelta" } })
        {
            OperandId first = LowerArgument(invocation.Arguments[0], span);
            OperandId second = LowerArgument(invocation.Arguments[1], span);
            return Emit(_builder.Primitive(TypeKind.Bool), _f.Intrinsic(IrTyper.SpansOverlapIntrinsic, [first, second]), span);
        }

        if (target.Name == "BuildId" && target.ContainingType.ToDisplayString() == "System.Diagnostics.StackTrace")
        {
            return Emit(frontend.Types.Map(target.ReturnType, invocation.Syntax.GetLocation()), _f.Intrinsic(IrTyper.StackBuildIdIntrinsic, []), span);
        }

        if (target.Name == "Capture" && target.ContainingType.ToDisplayString() == "System.Diagnostics.StackTrace")
        {
            OperandId frames = LowerArgument(invocation.Arguments[0], span);
            return Emit(_builder.Primitive(TypeKind.I32), _f.Intrinsic(IrTyper.StackCaptureIntrinsic, [frames]), span);
        }

        if (target.ContainingType.ToDisplayString() == "CDelta.Startup")
        {
            return LowerStartup(target, span);
        }

        if ((TypeMapper.IsSpanLike(target.ContainingType) || TypeMapper.IsString(target.ContainingType)) && target.Name == "Slice")
        {
            return LowerSlice(invocation, span);
        }

        if (TypeMapper.IsSpanLike(target.ContainingType) && target.Name == PinnableReferenceName)
        {
            return LowerPinnableReference(invocation, target, span);
        }

        if (TypeMapper.IsNullable(target.ContainingType))
        {
            switch (target.Name)
            {
                case "GetValueOrDefault":
                    return LowerGetValueOrDefault(invocation, span);
                case "get_HasValue":
                    return Emit(_builder.Primitive(TypeKind.Bool), _f.HasPayload(PlaceOf(invocation.Instance!)), span);
                case "get_Value":
                    return _f.Copy(_f.Project(PlaceOf(invocation.Instance!), ProjectionKind.Payload, 0));
            }
        }

        if (ConstrainedParameter(invocation.Instance, target, invocation.Syntax) is { } parameter)
        {
            return LowerConstrainedCall(parameter, target, invocation.Instance, invocation.Arguments, null, span);
        }

        if (target.MethodKind == MethodKind.LocalFunction)
        {
            return LowerLocalFunctionCall(invocation, target, span);
        }

        if (target.MethodKind == MethodKind.DelegateInvoke)
        {
            return LowerDelegateInvoke(invocation, target, span);
        }

        if (target is { Name: "Of", ContainingType: { Name: "Interface", Arity: 1, ContainingNamespace.Name: "CDelta" } })
        {
            return LowerDynOf(invocation, target, span);
        }

        if (target.ContainingType.TypeKind == Microsoft.CodeAnalysis.TypeKind.Interface && TypeMapper.IsUnion(invocation.Instance?.Type))
        {
            return LowerUnionCall(invocation.Instance!, target, invocation.Arguments, null, span);
        }

        if (target.ContainingType.TypeKind == Microsoft.CodeAnalysis.TypeKind.Interface && invocation.Instance?.Type is { TypeKind: Microsoft.CodeAnalysis.TypeKind.Interface })
        {
            return LowerDynCall(invocation.Instance!, target, invocation.Arguments, null, invocation.Syntax, span);
        }

        frontend.Referenced(target, location);
        return LowerDirectCall(target, invocation.Instance, invocation.Arguments, null, span);
    }

    private OperandId? LowerFunctionPointerCall(IFunctionPointerInvocationOperation invocation)
    {
        SourceSpan span = SpanOf(invocation);
        OperandId pointer = Snapshot(IsDeclaredByHeader(invocation.Target) ? _f.Copy(PlaceOf(invocation.Target)) : LowerValue(invocation.Target), span);
        var arguments = invocation.Arguments.Select(argument => LowerArgument(argument, span)).ToList();
        SigNode signature = _module.Sigs[_module.Types[OperandType(pointer).Index].A];
        int[] parameters = _module.TypeLists[signature.Params.Index];
        for (int i = 0; i < arguments.Count && i < parameters.Length; i++)
        {
            arguments[i] = Reconciled(arguments[i], SigParam.Decode(parameters[i]).Type, span);
        }

        RvalueId call = _f.CallIndirect(pointer, arguments);
        TypeId returnType = frontend.Types.Map(invocation.Type!, invocation.Syntax.GetLocation());
        if (_module.Types[signature.Return.Index].Kind == TypeKind.Void)
        {
            _f.CallStatement(call, span);
            return null;
        }

        return Reconciled(Emit(signature.Return, call, span), returnType, span);
    }

    private OperandId? LowerLocalFunctionCall(IInvocationOperation invocation, IMethodSymbol target, SourceSpan span)
    {
        Location location = invocation.Syntax.GetLocation();
        IMethodSymbol definition = target.OriginalDefinition;
        RegisterLocalFunction(definition, location);
        FunctionId function = frontend.Closures.Lambda(definition, string.Empty, location, null!);
        List<OperandId> arguments = DirectContext(ContextFor(definition, span, location), span);
        arguments.AddRange(invocation.Arguments.Select(argument => LowerArgument(argument, span)));
        RvalueId call = _f.CallDirect(function, arguments, NestedArguments(definition, target.TypeArguments, location));
        TypeId returnType = CallReturnType(target);
        if (_module.Types[returnType.Index].Kind == TypeKind.Void)
        {
            _f.CallStatement(call, span);
            return null;
        }

        return Emit(returnType, call, span);
    }

    private OperandId? LowerDelegateInvoke(IInvocationOperation invocation, IMethodSymbol target, SourceSpan span)
    {
        OperandId closure = Snapshot(LowerValue(invocation.Instance!), span);
        var arguments = invocation.Arguments.Select(argument => LowerArgument(argument, span)).ToList();
        RvalueId call = _f.CallClosure(closure, arguments);
        TypeId returnType = CallReturnType(target);
        if (_module.Types[returnType.Index].Kind == TypeKind.Void)
        {
            _f.CallStatement(call, span);
            return null;
        }

        return Emit(returnType, call, span);
    }

    private OperandId LowerDelegateCreation(IDelegateCreationOperation creation)
    {
        if (creation.Target is IMethodReferenceOperation { Method: var named } && HandledMembers.IsStub(named))
        {
            throw new UnsupportedConstructException("a method of a handle is called, not made into a delegate", creation.Syntax.GetLocation());
        }

        Location location = creation.Syntax.GetLocation();
        SourceSpan span = SpanOf(creation);
        TypeId closureType = frontend.Types.Map(creation.Type!, location);
        FunctionId function;
        switch (creation.Target)
        {
            case IFlowAnonymousFunctionOperation flow:
                function = LambdaFunction(flow, location, out FrameInfo? captured);
                OperandId held = captured is null ? _f.Const(_builder.NullConstant(frontend.Closures.ContextType())) : ContextFor(flow.Symbol, span, location);
                List<TypeId> arguments = NestedArguments(flow.Symbol, [], location);
                OperandId made = Emit(closureType, _f.ClosureMake(function, held, arguments), span);
                return captured is null ? WithCFunction(creation, made, function, arguments, span) : made;
            case IMethodReferenceOperation { Method.MethodKind: MethodKind.LocalFunction } local:
                IMethodSymbol referenced = local.Method.OriginalDefinition;
                RegisterLocalFunction(referenced, location);
                FunctionId nested = frontend.Closures.Lambda(referenced, string.Empty, location, null!);
                bool capturing = frontend.Closures.TryOuter(referenced, out _);
                List<TypeId> nestedArguments = NestedArguments(referenced, local.Method.TypeArguments, location);
                OperandId bound = Emit(closureType, _f.ClosureMake(nested, ContextFor(referenced, span, location), nestedArguments), span);
                return capturing ? bound : WithCFunction(creation, bound, nested, nestedArguments, span);
            case IMethodReferenceOperation { Method: { IsStatic: true } staticMethod }:
                function = frontend.Closures.Thunk(staticMethod, location);
                break;
            default:
                throw new UnsupportedConstructException("this delegate conversion is not supported yet", location);
        }

        OperandId context = _f.Const(_builder.NullConstant(frontend.Closures.ContextType()));
        OperandId thunk = Emit(closureType, _f.ClosureMake(function, context), span);
        return WithCFunction(creation, thunk, function, [], span);
    }

    private List<TypeId> NestedArguments(IMethodSymbol nested, IReadOnlyList<ITypeSymbol> own, Location location)
    {
        int count = CSharpFrontend.EnclosingTypeParameterNames(nested).Count;
        var arguments = CSharpFrontend.EnclosingTypeParameterNames(nested).Take(count - nested.TypeParameters.Length).Select(_builder.ParamType).ToList();
        foreach (ITypeSymbol argument in own)
        {
            frontend.Primitives.Ensure(argument);
            arguments.Add(frontend.Types.Map(argument, location));
        }

        return arguments;
    }

    private FunctionId LambdaFunction(IFlowAnonymousFunctionOperation flow, Location location, out FrameInfo? frame)
    {
        IMethodSymbol lambda = flow.Symbol;
        string key = frontend.KeyOf(method) + "/lambda" + _lambdaCount++;
        frame = CapturedFrame(flow.Syntax, lambda, key);
        return frontend.Closures.Lambda(lambda, key, location, _cfg.GetAnonymousFunctionControlFlowGraph(flow), frame);
    }

    private static bool IsAttributeIs(IMethodSymbol target) =>
        target is { Name: "Is", ContainingType: { Name: "AttributeInfo", ContainingNamespace.Name: "CDelta" } };

    private const string UnboundOutsideIs = "an unbound generic type is only the argument of AttributeInfo.Is";

    private OperandId LowerImplementationQuery(IInvocationOperation invocation, SourceSpan span)
    {
        IMethodSymbol target = invocation.TargetMethod;
        TypeId result = frontend.Types.Map(target.ReturnType, invocation.Syntax.GetLocation());
        OperandId described = LowerValue(invocation.Instance!);
        OperandId contract = LowerValue(invocation.Arguments[0].Value);
        string intrinsic = IrTyper.TypeInfoPrefix + target.Name.ToLowerInvariant();
        return Emit(result, _f.Intrinsic(intrinsic, [described, contract]), span);
    }

    private OperandId TypeInfoMember(string name, ITypeSymbol result, IOperation described, SourceSpan span)
    {
        TypeId type = frontend.Types.Map(result, described.Syntax.GetLocation());
        string intrinsic = name switch
        {
            "TypeArguments" => IrTyper.TypeInfoTypeArgumentsIntrinsic,
            "DeclaringType" => IrTyper.TypeInfoDeclaringIntrinsic,
            _ => IrTyper.TypeInfoPrefix + name.ToLowerInvariant(),
        };
        return Emit(type, _f.Intrinsic(intrinsic, [LowerValue(described)]), span);
    }

    private OperandId? LowerComptime(IInvocationOperation invocation, SourceSpan span)
    {
        Location location = invocation.Syntax.GetLocation();
        if (invocation.Arguments[0].Value is not IDelegateCreationOperation { Target: IFlowAnonymousFunctionOperation flow })
        {
            throw new UnsupportedConstructException("Comptime needs a lambda written in place", location);
        }

        DataFlowAnalysis analysis = _model.AnalyzeDataFlow(flow.Syntax)!;
        IParameterSymbol[] captures =
        [
            .. analysis.ReadInside.OfType<IParameterSymbol>()
                .Where(parameter => !SymbolEqualityComparer.Default.Equals(parameter.ContainingSymbol, flow.Symbol)
                    && parameter.GetAttributes().Any(item => item.AttributeClass?.ToDisplayString() == "CDelta.ComptimeAttribute"))
                .OrderBy(parameter => parameter.Ordinal),
        ];
        IMethodSymbol owner = region?.Owner ?? method;
        string within = region?.Key ?? (initialized is null ? frontend.KeyOf(method) : frontend.KeyFor(initialized) + "/init");
        string key = within + "/comptime" + _lambdaCount++;
        var declared = new ComptimeRegion(flow.Symbol, _cfg.GetAnonymousFunctionControlFlowGraph(flow), captures, owner, key);
        IReadOnlyList<string> typeParameters = CSharpFrontend.TypeParameterNames(owner);
        FunctionId function = frontend.DeclareRegion(declared, key, typeParameters, location);
        frontend.CopyCompilerAttributes(owner, function);
        RvalueId value = _f.Comptime(
            function,
            [.. captures.Select(captured => _f.Copy(_f.LocalPlace(_locals[captured])))],
            [.. typeParameters.Select(_builder.ParamType)]);
        TypeId result = _module.Functions[function.Index].Return;
        OperandId produced = Emit(result, value, span);
        return flow.Symbol.ReturnsVoid ? null : produced;
    }

    private bool IsInlinedLambda(SyntaxNode node) =>
        node is AnonymousFunctionExpressionSyntax
        && node.Parent?.Parent?.Parent is InvocationExpressionSyntax invocation
        && _model.GetSymbolInfo(invocation).Symbol is IMethodSymbol { ContainingType: { Name: "Intrinsics", ContainingNamespace.Name: "CDelta" } };

    private IEnumerable<ISymbol> CapturedBy(SyntaxNode nested)
    {
        DataFlowAnalysis analysis = _model.AnalyzeDataFlow(nested)!;
        return analysis.ReadInside.Concat(analysis.WrittenInside)
            .Where(symbol => symbol is ILocalSymbol or IParameterSymbol && SymbolEqualityComparer.Default.Equals(symbol.ContainingSymbol, method)
                && !symbol.DeclaringSyntaxReferences.Any(reference => nested.Span.Contains(reference.Span)));
    }

    private FrameInfo? CapturedFrame(SyntaxNode syntax, IMethodSymbol nested, string key)
    {
        if (HandleCaptures.Held(_model, syntax) is { } held)
        {
            return frontend.Closures.TryOuter(nested, out FrameInfo known) ? known : HandleFrame(held, key, nested.Locations[0]);
        }

        DataFlowAnalysis analysis = _model.AnalyzeDataFlow(syntax)!;
        ISymbol[] referenced = [.. analysis.ReadInside.Concat(analysis.WrittenInside)];
        if (_ownFrame is not null && referenced.Any(_ownFrame.Index.ContainsKey))
        {
            return _ownFrame;
        }

        return _outerFrame is not null && referenced.Any(_outerFrame.Reaches) ? _outerFrame : null;
    }

    private void RegisterLocalFunction(IMethodSymbol localFunction, Location location)
    {
        if (frontend.Closures.TryGraph(localFunction, out _))
        {
            return;
        }

        string key = frontend.KeyOf(method) + "/" + localFunction.Name;
        FrameInfo? frame = CapturedFrame(localFunction.DeclaringSyntaxReferences[0].GetSyntax(), localFunction, key);
        frontend.Closures.Lambda(localFunction, key, location, _cfg.GetLocalFunctionControlFlowGraph(localFunction), frame);
    }

    private OperandId ContextFor(IMethodSymbol nested, SourceSpan span, Location location)
    {
        if (!frontend.Closures.TryOuter(nested, out FrameInfo frame))
        {
            return _f.Const(_builder.NullConstant(frontend.Closures.ContextType()));
        }

        if (frame.Held is { } held)
        {
            return _f.Copy(CapturedPlace(held.Symbol) ?? _f.LocalPlace(held.Symbol is ILocalSymbol local ? LocalOf(local, span) : _locals[held.Symbol]));
        }

        if (ReferenceEquals(_ownFrame, frame))
        {
            TypeId pointer = _builder.Pointer(frame.Type, TypeFlags.None);
            return Emit(pointer, _f.Addr(_f.LocalPlace(_frameLocal), true), span);
        }

        if (_outerFrame is not null && Walk(candidate => ReferenceEquals(candidate, frame), span) is { } reached)
        {
            return _f.Copy(_f.LocalPlace(reached.Pointer));
        }

        throw new UnsupportedConstructException("a nested function is reached from outside the function that owns its captured variables", location);
    }

    private List<OperandId> DirectContext(OperandId context, SourceSpan span)
    {
        TypeId type = OperandType(context);
        if (_module.Types[type.Index].Kind != TypeKind.Struct)
        {
            return [context, _f.Const(_builder.IntConstant(_builder.Primitive(TypeKind.U64), 0))];
        }

        LocalId held = Spill(context, span);
        return
        [
            _f.Copy(_f.Project(_f.LocalPlace(held), ProjectionKind.Field, SlotField)),
            _f.Copy(_f.Project(_f.LocalPlace(held), ProjectionKind.Field, GenerationField)),
        ];
    }

    private FrameInfo HandleFrame(ISymbol symbol, string key, Location location)
    {
        ITypeSymbol type = symbol is ILocalSymbol local ? local.Type : ((IParameterSymbol)symbol).Type;
        TypeId handle = frontend.Types.Map(type, location);
        TypeId slot = _builder.Pointer(frontend.Types.Map(((INamedTypeSymbol)type).TypeArguments[0], location), TypeFlags.Nullable | TypeFlags.Many);
        string name = key + "/handle";
        var field = new FieldDecl(_module.Intern(symbol.Name), handle, IdRange.Empty, FieldDecl.NoBits, FieldDecl.NoOffset, FieldDecl.NoBitOffset);
        StructId frameStruct = _builder.DeclareStruct(name, name, frontend.SpanOf(location), Origin.FromSource(_module.Intern("csharp")), [field], StructLayoutKind.C, 0, 0, []);
        IReadOnlyList<string> generic = CSharpFrontend.EnclosingTypeParameterNames(method);
        if (generic.Count > 0)
        {
            _builder.SetStructTypeParams(frameStruct, generic);
        }

        TypeId frame = _builder.StructType(frameStruct, [.. generic.Select(_builder.ParamType)]);
        var index = new Dictionary<ISymbol, int>(SymbolEqualityComparer.Default) { [symbol] = 0 };
        return new FrameInfo(frame, index, null, new HeldHandle(symbol, handle, slot));
    }

    private void WriteHeldPrologue(SourceSpan span)
    {
        if (_outerFrame?.Held is not { } held)
        {
            return;
        }

        LocalId handle = NewTemp(held.Type);
        _f.Assign(_f.LocalPlace(handle), _f.Aggregate(held.Type, [_f.Copy(_f.LocalPlace(_ctxLocal)), _f.Copy(_f.LocalPlace(_wordLocal))]), span);
        LocalId frame = NewTemp(_outerFrame.Type);
        _f.Assign(_f.LocalPlace(frame), _f.Aggregate(_outerFrame.Type, [_f.Copy(_f.LocalPlace(handle))]), span);
        _ctxLocal = NewTemp(_builder.Pointer(_outerFrame.Type, TypeFlags.None));
        _f.Assign(_f.LocalPlace(_ctxLocal), _f.Addr(_f.LocalPlace(frame), true), span);
    }

    private (FrameInfo Frame, LocalId Pointer)? Walk(Func<FrameInfo, bool> wanted, SourceSpan span)
    {
        int steps = 0;
        FrameInfo? found = _outerFrame;
        while (found is not null && !wanted(found))
        {
            found = found.Enclosing;
            steps++;
        }

        if (found is null)
        {
            return null;
        }

        FrameInfo frame = _outerFrame!;
        LocalId pointer = _ctxLocal;
        for (; steps > 0; steps--)
        {
            frame = frame.Enclosing!;
            LocalId next = NewTemp(_builder.Pointer(frame.Type, TypeFlags.None));
            _f.Assign(_f.LocalPlace(next), _f.Use(_f.Copy(_f.Project(_f.DerefPlace(pointer), ProjectionKind.Field, FrameInfo.EnclosingField))), span);
            pointer = next;
        }

        return (frame, pointer);
    }

    private PlaceId? CapturedPlace(ISymbol symbol)
    {
        if (_ownFrame is not null && _ownFrame.Index.TryGetValue(symbol, out int own))
        {
            return _f.Project(_f.LocalPlace(_frameLocal), ProjectionKind.Field, own);
        }

        if (_outerFrame is not null && Walk(candidate => candidate.Index.ContainsKey(symbol), frontend.SpanOf(method.Locations[0])) is { } reached)
        {
            return _f.Project(_f.DerefPlace(reached.Pointer), ProjectionKind.Field, reached.Frame.Index[symbol]);
        }

        return null;
    }

    private void DeclareFrame(SyntaxNode syntax, SourceSpan span)
    {
        SyntaxNode? body = syntax switch
        {
            BaseMethodDeclarationSyntax declaration => (SyntaxNode?)declaration.Body ?? declaration.ExpressionBody?.Expression,
            AnonymousFunctionExpressionSyntax lambda => lambda.Body,
            LocalFunctionStatementSyntax local => (SyntaxNode?)local.Body ?? local.ExpressionBody?.Expression,
            _ => null,
        };
        if (body is null)
        {
            return;
        }

        foreach (SyntaxNode nested in body.DescendantNodes().Where(node => node is AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax && !IsInlinedLambda(node)
            && HandleCaptures.Held(_model, node) is null))
        {
            foreach (ISymbol symbol in CapturedBy(nested))
            {
                if (!_frameSymbols.Contains(symbol, SymbolEqualityComparer.Default))
                {
                    _frameSymbols.Add(symbol);
                }
            }
        }

        if (_frameSymbols.Count == 0)
        {
            return;
        }

        Location location = method.Locations[0];
        var fields = new List<FieldDecl>();
        var index = new Dictionary<ISymbol, int>(SymbolEqualityComparer.Default);
        if (_outerFrame is not null)
        {
            TypeId enclosing = _builder.Pointer(_outerFrame.Type, TypeFlags.None);
            fields.Add(new FieldDecl(_module.Intern(EnclosingName), enclosing, IdRange.Empty, FieldDecl.NoBits, FieldDecl.NoOffset, FieldDecl.NoBitOffset));
        }

        foreach (ISymbol symbol in _frameSymbols)
        {
            ITypeSymbol type = symbol is ILocalSymbol local ? local.Type : ((IParameterSymbol)symbol).Type;
            index[symbol] = fields.Count;
            fields.Add(new FieldDecl(_module.Intern(symbol.Name), frontend.Types.Map(type, location), IdRange.Empty, FieldDecl.NoBits, FieldDecl.NoOffset, FieldDecl.NoBitOffset));
        }

        string key = frontend.KeyOf(method) + "/frame";
        StructId frameStruct = _builder.DeclareStruct(key, key, span, Origin.FromSource(_module.Intern("csharp")), fields, StructLayoutKind.C, 0, 0, []);
        IReadOnlyList<string> generic = CSharpFrontend.EnclosingTypeParameterNames(method);
        if (generic.Count > 0)
        {
            _builder.SetStructTypeParams(frameStruct, generic);
        }

        _ownFrame = new FrameInfo(_builder.StructType(frameStruct, [.. generic.Select(_builder.ParamType)]), index, _outerFrame);
        _frameLocal = _f.NewLocal("frame", _ownFrame.Type, LocalKind.User, span);
    }

    private void WriteFramePrologue(SourceSpan span)
    {
        if (_ownFrame is null)
        {
            return;
        }

        _f.Assign(_f.LocalPlace(_frameLocal), _f.Use(Zero(_ownFrame.Type, span)), span);
        if (_ownFrame.Enclosing is not null)
        {
            _f.Assign(_f.Project(_f.LocalPlace(_frameLocal), ProjectionKind.Field, FrameInfo.EnclosingField), _f.Use(_f.Copy(_f.LocalPlace(_ctxLocal))), span);
        }

        foreach (ISymbol symbol in _frameSymbols)
        {
            if (symbol is IParameterSymbol parameter)
            {
                _f.Assign(CapturedPlace(parameter)!.Value, _f.Use(_f.Copy(_f.LocalPlace(_locals[parameter]))), span);
            }
        }
    }

    private OperandId LowerDynOf(IInvocationOperation invocation, IMethodSymbol target, SourceSpan span)
    {
        Location location = invocation.Syntax.GetLocation();
        OperandId self = LowerArgument(invocation.Arguments[0], span);
        ITypeSymbol concrete = target.TypeArguments[0];
        if (CTables.Of(target.ContainingType.TypeArguments[0]) is { } table)
        {
            return LowerTableOf(table, concrete, self, location, span);
        }

        TypeId interfaceType = frontend.Types.InterfaceType((INamedTypeSymbol)target.ContainingType.TypeArguments[0], location);
        TypeId dynType = _builder.DynOf(interfaceType);
        if (concrete is ITypeParameterSymbol parameter)
        {
            return Emit(dynType, _f.DynMakeConstrained(_builder.ConstrainedRef(parameter.Name, interfaceType, string.Empty), self, dynType), span);
        }

        frontend.Primitives.Ensure(concrete);
        frontend.EnsureClosedImpls(concrete);
        TypeId type = frontend.Types.Map(concrete, location);
        int impl = _module.Impls.FindIndex(candidate => candidate.Type == type && candidate.Interface == interfaceType);
        if (impl < 0)
        {
            throw new UnsupportedConstructException("no impl of " + target.ContainingType.TypeArguments[0].ToDisplayString() + " was found for " + concrete.ToDisplayString(), location);
        }

        return Emit(dynType, _f.DynMakeImpl(impl, self, dynType), span);
    }

    private OperandId LowerTableOf(CTableInfo table, ITypeSymbol concrete, OperandId self, Location location, SourceSpan span)
    {
        IMethodSymbol make = table.Bridge.GetMembers(CTables.OfMethod).OfType<IMethodSymbol>().First(method => method.IsStatic && method.TypeParameters.Length == 1).Construct(concrete);
        OperandId implemented = LowerImplementedMask(table, concrete, location, span);
        FunctionId callee = frontend.Declare(make);
        return Emit(CallReturnType(make), _f.CallDirect(callee, [self, implemented], TypeArguments(make)), span);
    }

    private OperandId LowerImplementedMask(CTableInfo table, ITypeSymbol concrete, Location location, SourceSpan span)
    {
        TypeId mask = _builder.Primitive(TypeKind.U64);
        if (concrete is not ITypeParameterSymbol)
        {
            return _f.Const(_builder.IntConstant(mask, CTables.ImplementedMask(table, concrete)));
        }

        TypeId interfaceType = frontend.Types.InterfaceType(table.Contract, location);
        string key = _module.Text(_module.Interfaces[_module.Types[interfaceType.Index].A].Key);
        TypeId pointer = _builder.Pointer(frontend.Types.Map(concrete, location), TypeFlags.None);
        return Emit(mask, _f.Intrinsic(IrTyper.ImplementedMaskPrefix + key, [_f.Undef(pointer)]), span);
    }

    private OperandId? LowerUnionCall(IOperation instance, IMethodSymbol target, IEnumerable<IArgumentOperation> callArguments, OperandId? assigned, SourceSpan span)
    {
        OperandId pointer = ReceiverAddress(instance, false, span);
        var arguments = callArguments.Select(argument => LowerArgument(argument, span)).ToList();
        AddAssigned(arguments, assigned);
        RvalueId call = _f.CallUnion(pointer, TypeMapper.ContractMethodIndex((INamedTypeSymbol)instance.Type!, target), arguments);
        TypeId returnType = CallReturnType(target);
        if (_module.Types[returnType.Index].Kind == TypeKind.Void)
        {
            _f.CallStatement(call, span);
            return null;
        }

        return Emit(returnType, call, span);
    }

    private OperandId? LowerDynCall(IOperation instance, IMethodSymbol target, IEnumerable<IArgumentOperation> callArguments, OperandId? assigned, SyntaxNode syntax, SourceSpan span)
    {
        OperandId dyn = Snapshot(LowerValue(instance), span);
        var arguments = callArguments.Select(argument => LowerArgument(argument, span)).ToList();
        AddAssigned(arguments, assigned);
        if (CTables.Of(instance.Type!) is { } table)
        {
            IMethodSymbol bridged = CTables.BridgeMethod(table, target)
                ?? throw new UnsupportedConstructException("the bridge of " + table.Contract.Name + " has no method " + target.Name, syntax.GetLocation());
            arguments.Insert(0, dyn);
            RvalueId forwarded = _f.CallDirect(frontend.Declare(bridged), arguments, TypeArguments(bridged));
            TypeId forwardedType = CallReturnType(bridged);
            if (_module.Types[forwardedType.Index].Kind == TypeKind.Void)
            {
                _f.CallStatement(forwarded, span);
                return null;
            }

            return Emit(forwardedType, forwarded, span);
        }

        RvalueId call = _f.CallDyn(dyn, TypeMapper.ContractMethodIndex((INamedTypeSymbol)instance.Type!, target), arguments);
        TypeId returnType = CallReturnType(target);
        if (_module.Types[returnType.Index].Kind == TypeKind.Void)
        {
            _f.CallStatement(call, span);
            return null;
        }

        return Emit(returnType, call, span);
    }

    private string? ConstrainedParameter(IOperation? instance, IMethodSymbol target, SyntaxNode syntax)
    {
        if (target.ContainingType.TypeKind != Microsoft.CodeAnalysis.TypeKind.Interface)
        {
            return null;
        }

        if (instance is IInstanceReferenceOperation { ReferenceKind: InstanceReferenceKind.ContainingTypeInstance } && CSharpFrontend.IsDefaultBody(method))
        {
            return TypeMapper.SelfParameter;
        }

        if (instance?.Type is ITypeParameterSymbol receiver)
        {
            return receiver.Name;
        }

        MemberAccessExpressionSyntax? access = syntax as MemberAccessExpressionSyntax ?? (syntax as InvocationExpressionSyntax)?.Expression as MemberAccessExpressionSyntax;
        return instance is null && target.IsStatic && access is not null
            ? (_model.GetTypeInfo(access.Expression).Type as ITypeParameterSymbol)?.Name
            : null;
    }

    private OperandId? LowerConstrainedCall(string parameter, IMethodSymbol target, IOperation? instance, IEnumerable<IArgumentOperation> callArguments, OperandId? assigned, SourceSpan span)
    {
        var arguments = new List<OperandId>();
        if (!target.IsStatic)
        {
            arguments.Add(ReceiverAddress(instance!, frontend.IsReadOnlyMember(target), span));
        }

        arguments.AddRange(LowerArguments(callArguments, span));
        AddAssigned(arguments, assigned);

        Location location = target.Locations.FirstOrDefault() ?? Location.None;
        TypeId contract = frontend.Types.InterfaceType(target.ContainingType, location);
        int reference = _builder.ConstrainedRef(parameter, contract, target.Name);
        RvalueId call = _f.CallConstrained(reference, arguments);
        TypeId returnType = CallReturnType(target);
        if (_module.Types[returnType.Index].Kind == TypeKind.Void)
        {
            _f.CallStatement(call, span);
            return null;
        }

        return Emit(returnType, call, span);
    }

    private OperandId? LowerDirectCall(IMethodSymbol target, IOperation? instance, IEnumerable<IArgumentOperation> callArguments, OperandId? assigned, SourceSpan span, Action? entering = null, Action? leaving = null)
    {
        var arguments = new List<OperandId>();
        int mark = _checked.Count;
        if (entering is null && CSharpFrontend.HasThis(target))
        {
            arguments.Add(ReceiverAddress(instance!, frontend.IsReadOnlyMember(target), span));
        }
        else if (entering is null && !target.IsStatic)
        {
            RefKind kind = target.ContainingType.ExtensionParameter!.RefKind;
            arguments.Add(kind == RefKind.None
                ? Snapshot(LowerValue(instance!), span)
                : ReceiverAddress(instance!, kind != RefKind.Ref, span));
        }

        PlaceId[] borrowed = [.. _checked.Skip(mark)];
        var evaluated = new List<(int Ordinal, List<OperandId> Values)>();
        foreach (IArgumentOperation argument in callArguments)
        {
            int ordinal = argument.Parameter?.Ordinal ?? evaluated.Count;
            if (target.IsVararg && argument.Value is { Kind: OperationKind.None, Syntax: InvocationExpressionSyntax arglist } && arglist.Expression.IsKind(SyntaxKind.ArgListExpression))
            {
                evaluated.Add((ordinal, [.. argument.Value.ChildOperations.Select(extra => Snapshot(LowerValue(extra), span))]));
                continue;
            }

            int before = _checked.Count;
            evaluated.Add((ordinal, [LowerArgument(argument, span)]));
            if (ordinal == 0 && target.IsExtensionMethod && argument.Parameter?.RefKind is not (null or RefKind.None))
            {
                borrowed = [.. borrowed, .. _checked.Skip(before)];
            }
        }

        arguments.AddRange(evaluated.OrderBy(item => item.Ordinal).SelectMany(item => item.Values));
        AddAssigned(arguments, assigned);

        FunctionId callee = frontend.Declare(target);
        FunctionDecl declaration = _module.Functions[callee.Index];
        if (declaration.Origin.Kind == OriginKind.CHeader && declaration.Linkage == LinkageKind.Extern)
        {
            return LowerImportedCall(target, callee, declaration, arguments, span);
        }

        LocalId[] slots = BorrowAll(borrowed, span);
        if (entering is not null)
        {
            entering();
            arguments.Insert(0, ReceiverAddress(instance!, frontend.IsReadOnlyMember(target), span));
        }

        RvalueId call = _f.CallDirect(callee, arguments, TypeArguments(target));
        TypeId returnType = CallReturnType(target);
        OperandId? result = null;
        if (_module.Types[returnType.Index].Kind == TypeKind.Void)
        {
            _f.CallStatement(call, span);
        }
        else
        {
            result = Emit(returnType, call, span);
        }

        leaving?.Invoke();
        ReturnAll(slots, span);
        return result;
    }

    private OperandId? LowerImportedCall(IMethodSymbol target, FunctionId callee, FunctionDecl declaration, List<OperandId> arguments, SourceSpan span)
    {
        for (int i = 0; i < arguments.Count && i < declaration.Params.Count; i++)
        {
            arguments[i] = Reconciled(arguments[i], _module.Params[declaration.Params.Start + i].Type, span);
        }

        RvalueId call = _f.CallDirect(callee, arguments, []);
        if (_module.Types[declaration.Return.Index].Kind == TypeKind.Void)
        {
            _f.CallStatement(call, span);
            return null;
        }

        return Reconciled(Emit(declaration.Return, call, span), CallReturnType(target), span);
    }

    private List<TypeId> TypeArguments(IMethodSymbol target)
    {
        Location location = target.Locations.FirstOrDefault() ?? Location.None;
        var arguments = new List<TypeId>();
        arguments.AddRange(TypeMapper.AllTypeArguments(target.ContainingType).Select(argument => frontend.Types.Map(argument, location)));
        arguments.AddRange(target.TypeArguments.Select(argument => frontend.Types.Map(argument, location)));
        foreach (ITypeSymbol argument in TypeMapper.AllTypeArguments(target.ContainingType).Concat(target.TypeArguments))
        {
            frontend.Primitives.Ensure(argument);
        }

        return arguments;
    }

    private TypeId CallReturnType(IMethodSymbol target) =>
        frontend.Types.ReferenceType(
            frontend.ReturnTypeOf(target, target.Locations.FirstOrDefault() ?? Location.None),
            target.RefKind);

    private OperandId TextEquals(OperandId left, OperandId right, SourceSpan span) =>
        Emit(_builder.Primitive(TypeKind.Bool), _f.Intrinsic(IrTyper.TextEqlIntrinsic, [left, right]), span);

    private OperandId LowerStringEnumerator(IInvocationOperation enumeration)
    {
        SourceSpan span = SpanOf(enumeration);
        TypeId type = frontend.Types.Map(enumeration.Type!, enumeration.Syntax.GetLocation());
        TypeId i32 = _builder.Primitive(TypeKind.I32);
        OperandId items = Snapshot(LowerValue(enumeration.Instance!), span);
        OperandId zero = _f.Const(_builder.IntConstant(i32, 0));
        return Emit(type, _f.Aggregate(type, [items, zero, zero]), span);
    }

    private OperandId LowerStringMoveNext(IInvocationOperation advance)
    {
        SourceSpan span = SpanOf(advance);
        TypeId boolean = _builder.Primitive(TypeKind.Bool);
        TypeId i32 = _builder.Primitive(TypeKind.I32);
        PlaceId enumerator = PlaceOf(advance.Instance!);
        PlaceId items = _f.Project(enumerator, ProjectionKind.Field, EnumeratorItems);
        PlaceId offset = _f.Project(enumerator, ProjectionKind.Field, EnumeratorIndex);
        PlaceId scalar = _f.Project(enumerator, ProjectionKind.Field, EnumeratorScalar);
        LocalId result = NewTemp(boolean);
        OperandId length = Emit(i32, _f.Len(items), span);
        OperandId more = Emit(boolean, _f.Binop(BinOp.Lt, ArithMode.Default, _f.Copy(offset), length), span);
        BlockId read = _f.NewBlock();
        BlockId done = _f.NewBlock();
        BlockId finished = _f.NewBlock();
        _f.Branch(more, read, finished, span);
        _f.SetBlock(read);
        OperandId next = Emit(i32, _f.Intrinsic(IrTyper.Utf8NextIntrinsic, [_f.Copy(items), Emit(_builder.Pointer(i32, TypeFlags.None), _f.Addr(offset, true), span)]), span);
        _f.Assign(scalar, _f.Use(next), span);
        _f.Assign(_f.LocalPlace(result), _f.Use(_f.Const(_builder.BoolConstant(boolean, true))), span);
        _f.Goto(done, span);
        _f.SetBlock(finished);
        _f.Assign(_f.LocalPlace(result), _f.Use(_f.Const(_builder.BoolConstant(boolean, false))), span);
        _f.Goto(done, span);
        _f.SetBlock(done);
        return _f.Copy(_f.LocalPlace(result));
    }

    private OperandId LowerRuneCurrent(IOperation enumerator, SourceSpan span)
    {
        TypeId rune = _builder.StructType(frontend.Types.RuneStruct());
        OperandId scalar = _f.Copy(_f.Project(PlaceOf(enumerator), ProjectionKind.Field, EnumeratorScalar));
        return Emit(rune, _f.Aggregate(rune, [scalar]), span);
    }

    private bool IsUserAccessor(IPropertySymbol property) =>
        frontend.IsSourceAssembly(property.ContainingAssembly)
        || property.IsStatic && property.ContainingType.TypeKind == Microsoft.CodeAnalysis.TypeKind.Interface;

    private OperandId LowerPropertyGet(IPropertyReferenceOperation property)
    {
        SourceSpan span = SpanOf(property);
        OperandId result = CallAccessor(property, property.Property.GetMethod!, null, null)!.Value;
        return property.Property.RefKind == RefKind.None ? result : _f.Copy(_f.DerefPlace(Spill(result, span)));
    }

    private LocalId Spill(OperandId operand, SourceSpan span)
    {
        LocalId held = NewTemp(OperandType(operand));
        _f.Assign(_f.LocalPlace(held), _f.Use(operand), span);
        return held;
    }

    private OperandId ReceiverAddress(IOperation instance, bool readOnly, SourceSpan span)
    {
        PlaceId place = PlaceOf(instance);
        TypeId pointee = IrTyper.OfPlace(_module, _body, place);
        TypeId pointer = _builder.Pointer(pointee, readOnly ? TypeFlags.Const : TypeFlags.None);
        return Emit(pointer, _f.Addr(place, !readOnly), span);
    }

    private OperandId LowerArgumentValue(IInvocationOperation invocation, TypeId requested, SourceSpan span)
    {
        frontend.Types.Map(invocation.TargetMethod.ContainingType, invocation.Syntax.GetLocation());
        PlaceId argument = PlaceOf(invocation.Instance!);
        OperandId declared = Snapshot(_f.Copy(_f.Project(argument, ProjectionKind.Field, ArgumentTypeField)), span);
        OperandId expected = _f.Const(_builder.TypeConstant(requested, TypeKind.ComptimeTypeInfo));
        OperandId same = Emit(_builder.Primitive(TypeKind.Bool), _f.Binop(BinOp.Eq, ArithMode.Default, declared, expected), span);
        BlockId read = _f.NewBlock();
        BlockId reject = _f.NewBlock();
        _f.Branch(same, read, reject, span);
        _f.SetBlock(reject);
        _f.IntrinsicStatement(_f.Intrinsic(IrTyper.CompileErrorIntrinsic, [_f.Const(_builder.TextConstant(MistypedAttributeArgument))]), span);
        _f.Unreachable(UnreachableMode.Default, span);
        _f.SetBlock(read);
        TypeId pointer = _builder.Pointer(requested, TypeFlags.Const);
        OperandId stored = _f.Copy(_f.Project(argument, ProjectionKind.Field, ArgumentConstantField));
        OperandId typed = Emit(pointer, _f.Cast(CastKind.PtrPtr, ArithMode.Default, stored, pointer), span);
        return Emit(requested, _f.Use(_f.Copy(_f.DerefPlace(new LocalId(_body.Places[_body.Operands[typed.Index].A].Id)))), span);
    }

    private OperandId? LowerUnsafe(IInvocationOperation invocation, IMethodSymbol target, SourceSpan span)
    {
        Location location = invocation.Syntax.GetLocation();
        if (target.Name == "SizeOf")
        {
            return Emit(_builder.Primitive(TypeKind.I32), _f.SizeOf(frontend.Types.Map(target.TypeArguments[0], location)), span);
        }

        if (target.Name == "NullRef")
        {
            TypeId pointee = frontend.Types.Map(target.TypeArguments[0], location);
            TypeId absent = _builder.Pointer(pointee, TypeFlags.Nullable);
            TypeId reference = _builder.Pointer(pointee, TypeFlags.None);
            return Emit(reference, _f.Cast(CastKind.PtrPtr, ArithMode.Default, _f.Const(_builder.NullConstant(absent)), reference), span);
        }

        if (target.Name == "IsNullRef")
        {
            TypeId address = _builder.Primitive(TypeKind.USize);
            OperandId held = Emit(address, _f.Cast(CastKind.PtrInt, ArithMode.Default, LowerArgument(invocation.Arguments[0], span), address), span);
            return Emit(_builder.Primitive(TypeKind.Bool), _f.Binop(BinOp.Eq, ArithMode.Default, held, _f.Const(_builder.IntConstant(address, 0))), span);
        }

        if (target.Name == "BitCast")
        {
            TypeId reinterpreted = frontend.Types.Map(target.TypeArguments[1], location);
            return Emit(reinterpreted, _f.Cast(CastKind.Bitcast, ArithMode.Default, LowerArgument(invocation.Arguments[0], span), reinterpreted), span);
        }

        if (target.Name == "AsPointer")
        {
            TypeId raw = frontend.Types.Map(target.ReturnType, location);
            return Emit(raw, _f.Cast(CastKind.PtrPtr, ArithMode.Default, LowerArgument(invocation.Arguments[0], span), raw), span);
        }

        if (target.Name is not ("As" or "AsRef" or "Add") || (target.Name == "As" && target.TypeArguments.Length != 2))
        {
            return null;
        }

        var arguments = new Dictionary<int, OperandId>();
        foreach (IArgumentOperation argument in invocation.Arguments)
        {
            arguments.Add(argument.Parameter!.Ordinal, LowerArgument(argument, span));
        }

        TypeId element = frontend.Types.Map(target.TypeArguments[target.TypeArguments.Length - 1], location);
        TypeId result = _builder.Pointer(element, TypeFlags.None);
        if (target.Name != "Add")
        {
            return Emit(result, _f.Cast(CastKind.PtrPtr, ArithMode.Default, arguments[0], result), span);
        }

        TypeId many = _builder.Pointer(element, TypeFlags.Many);
        OperandId first = Emit(many, _f.Cast(CastKind.PtrPtr, ArithMode.Default, arguments[0], many), span);
        OperandId moved = Emit(many, _f.Binop(BinOp.Add, ArithMode.Default, first, ToIndexType(arguments[1], span)), span);
        return Emit(result, _f.Cast(CastKind.PtrPtr, ArithMode.Default, moved, result), span);
    }

    private static bool IsCallerFilePath(IArgumentOperation argument) =>
        argument.ArgumentKind == ArgumentKind.DefaultValue
        && argument.Parameter!.GetAttributes().Any(attribute => attribute.AttributeClass?.ToDisplayString() == CallerFilePathType);

    private List<OperandId> LowerArguments(IEnumerable<IArgumentOperation> source, SourceSpan span)
    {
        var evaluated = new List<(int Ordinal, OperandId Value)>();
        foreach (IArgumentOperation argument in source)
        {
            evaluated.Add((argument.Parameter?.Ordinal ?? evaluated.Count, LowerArgument(argument, span)));
        }

        return [.. evaluated.OrderBy(item => item.Ordinal).Select(item => item.Value)];
    }

    private OperandId LowerArgument(IArgumentOperation argument, SourceSpan span)
    {
        if (IsCallerFilePath(argument))
        {
            string path = span.IsNone ? string.Empty : _module.Sources[span.File.Index].DisplayPath;
            TypeId text = frontend.Types.Map(argument.Parameter!.Type, argument.Syntax.GetLocation());
            return _f.Const(_builder.BytesConstant(text, new UTF8Encoding(false, true).GetBytes(path)));
        }

        RefKind kind = argument.Parameter?.RefKind ?? RefKind.None;
        if (kind == RefKind.None)
        {
            OperandId value = Snapshot(LowerValue(argument.Value), span);
            return _body.Operands[value.Index].Kind == OperandKind.FnRef && argument.Parameter is { } parameter
                ? Reconciled(value, frontend.Types.Map(parameter.Type, argument.Syntax.GetLocation()), span)
                : value;
        }

        PlaceId place = PlaceOf(argument.Value);
        bool mutable = kind is RefKind.Ref or RefKind.Out;
        TypeId pointee = IrTyper.OfPlace(_module, _body, place);
        TypeId pointer = _builder.Pointer(pointee, mutable ? TypeFlags.None : TypeFlags.Const);
        OperandId address = Emit(pointer, _f.Addr(place, mutable), span);
        TypeId viewed = ViewOf(argument.Value, place);
        return viewed == pointee ? address : Reconciled(address, _builder.Pointer(viewed, mutable ? TypeFlags.None : TypeFlags.Const), span);
    }

    private OperandId LowerWideBound(string name, TypeId type, bool signed, SourceSpan span)
    {
        OperandId Constant(int value) => _f.Const(frontend.Builder.IntConstant(type, value));
        if (name is "Zero")
        {
            return Constant(0);
        }

        if (name is "One")
        {
            return Constant(1);
        }

        if (name is "NegativeOne")
        {
            return Emit(type, _f.Binop(BinOp.Sub, ArithMode.Wrap, Constant(0), Constant(1)), span);
        }

        if (!signed)
        {
            return name is "MinValue" ? Constant(0) : Emit(type, _f.Binop(BinOp.Sub, ArithMode.Wrap, Constant(0), Constant(1)), span);
        }

        OperandId smallest = Emit(type, _f.Binop(BinOp.Shl, ArithMode.Wrap, Constant(1), Constant(WideSignBit)), span);
        return name is "MinValue" ? smallest : Emit(type, _f.Binop(BinOp.Sub, ArithMode.Wrap, smallest, Constant(1)), span);
    }

    private OperandId LowerWideCreation(IObjectCreationOperation creation, TypeId type, SourceSpan span)
    {
        var halves = new OperandId[WideHalves];
        foreach (IArgumentOperation argument in creation.Arguments)
        {
            halves[argument.Parameter!.Ordinal] = Emit(type, _f.Cast(CastKind.IntInt, ArithMode.Wrap, LowerValue(argument.Value), type), span);
        }

        OperandId distance = _f.Const(frontend.Builder.IntConstant(type, WideHalfBits));
        OperandId upper = Emit(type, _f.Binop(BinOp.Shl, ArithMode.Wrap, halves[0], distance), span);
        return Emit(type, _f.Binop(BinOp.Or, ArithMode.Wrap, upper, halves[1]), span);
    }

    private OperandId LowerObjectCreation(IObjectCreationOperation creation)
    {
        Location location = creation.Syntax.GetLocation();
        SourceSpan span = SpanOf(creation);
        TypeId type = frontend.Types.Map(creation.Type!, location);
        IMethodSymbol? constructor = creation.Constructor;
        if (constructor is not null && TypeMapper.IsSpanLike(constructor.ContainingType) && creation.Arguments.Length == 2)
        {
            return LowerSpanFromPointer(creation, type, span);
        }

        if (constructor is not null && TypeMapper.IsCLong(constructor.ContainingType) && creation.Arguments.Length == 1)
        {
            ITypeSymbol argumentType = creation.Arguments[0].Value.Type!;
            bool wide = argumentType.SpecialType is SpecialType.System_IntPtr or SpecialType.System_UIntPtr;
            return Emit(type, _f.Cast(CastKind.IntInt, wide ? ArithMode.Trap : ArithMode.Wrap, LowerValue(creation.Arguments[0].Value), type), span);
        }

        if (constructor is not null && TypeMapper.WideKind(constructor.ContainingType) is not null && creation.Arguments.Length == WideHalves)
        {
            return LowerWideCreation(creation, type, span);
        }

        if (constructor is not null && TypeMapper.IsNullable(constructor.ContainingType) && creation.Arguments.Length == 1)
        {
            return Emit(type, _f.OptionalSome(LowerValue(creation.Arguments[0].Value)), span);
        }

        if (constructor is null || constructor.IsImplicitlyDeclared)
        {
            if (creation.Type is not INamedTypeSymbol { TypeKind: Microsoft.CodeAnalysis.TypeKind.Struct } created
                || !created.GetMembers().OfType<IFieldSymbol>().Any(field => FixedArrays.HoldsElements(field) && !field.IsImplicitlyDeclared))
            {
                return Zero(type, span);
            }

            LocalId initialized = NewTemp(type);
            _f.Assign(_f.LocalPlace(initialized), _f.Use(Zero(type, span)), span);
            LowerInstanceInitializers(created, _f.LocalPlace(initialized), listedOnly: true);
            return _f.Copy(_f.LocalPlace(initialized));
        }

        PlaceId built = _f.LocalPlace(NewTemp(type));
        ConstructInPlace(creation, built);
        return _f.Copy(built);
    }

    private static bool BuildsInPlace(IOperation value) =>
        value is IObjectCreationOperation { Constructor: { IsImplicitlyDeclared: false } constructor, Type: INamedTypeSymbol { TypeKind: Microsoft.CodeAnalysis.TypeKind.Struct } created }
        && !TypeMapper.IsSpanLike(created) && !TypeMapper.IsCLong(created) && TypeMapper.WideKind(created) is null && !TypeMapper.IsNullable(created)
        && constructor.MethodKind == MethodKind.Constructor;

    private void ConstructInPlace(IObjectCreationOperation creation, PlaceId place)
    {
        SourceSpan span = SpanOf(creation);
        TypeId type = IrTyper.OfPlace(_module, _body, place);
        IMethodSymbol constructor = creation.Constructor!;
        List<OperandId> values = LowerArguments(creation.Arguments, span);
        _f.Assign(place, _f.Use(Zero(type, span)), span);
        var arguments = new List<OperandId> { Emit(_builder.Pointer(type, TypeFlags.None), _f.Addr(place, true), span) };
        arguments.AddRange(values);
        _f.CallStatement(_f.CallDirect(frontend.Declare(constructor), arguments, TypeArguments(constructor)), span);
    }

    private OperandId LowerSpanFromPointer(IObjectCreationOperation creation, TypeId type, SourceSpan span)
    {
        IOperation source = creation.Arguments[0].Value;
        while (source is IConversionOperation { Operand.Type: IPointerTypeSymbol } wrapped)
        {
            source = wrapped.Operand;
        }

        TypeNode slice = _module.Types[type.Index];
        TypeFlags flags = TypeFlags.Nullable | TypeFlags.Many | (slice.Flags & TypeFlags.Const);
        TypeId pointerType = _builder.Pointer(new TypeId(slice.A), flags);
        OperandId pointer = LowerValue(source);
        if (OperandType(pointer) != pointerType)
        {
            pointer = Emit(pointerType, _f.Cast(CastKind.PtrPtr, ArithMode.Default, pointer, pointerType), span);
        }

        OperandId length = Snapshot(LowerValue(creation.Arguments[1].Value), span);
        return Emit(type, _f.Aggregate(type, [pointer, length]), span);
    }

    private OperandId LowerSpanFromReference(IInvocationOperation invocation, SourceSpan span)
    {
        var arguments = new Dictionary<int, OperandId>();
        foreach (IArgumentOperation argument in invocation.Arguments)
        {
            arguments.Add(argument.Parameter!.Ordinal, LowerArgument(argument, span));
        }

        TypeId type = frontend.Types.Map(invocation.Type!, invocation.Syntax.GetLocation());
        TypeNode slice = _module.Types[type.Index];
        TypeId pointer = _builder.Pointer(new TypeId(slice.A), TypeFlags.Nullable | TypeFlags.Many | (slice.Flags & TypeFlags.Const));
        OperandId first = Emit(pointer, _f.Cast(CastKind.PtrPtr, ArithMode.Default, arguments[0], pointer), span);
        return Emit(type, _f.Aggregate(type, [first, arguments[1]]), span);
    }

    private OperandId LowerSlice(IInvocationOperation invocation, SourceSpan span)
    {
        TypeId type = frontend.Types.Map(invocation.Type!, invocation.Syntax.GetLocation());
        PlaceId place = PlaceOf(invocation.Instance!);
        TypeId i32 = _builder.Primitive(TypeKind.I32);
        OperandId start = Snapshot(LowerValue(invocation.Arguments[0].Value), span);
        OperandId end = invocation.Arguments.Length == 2
            ? Emit(i32, _f.Binop(BinOp.Add, ArithMode.Default, start, Snapshot(LowerValue(invocation.Arguments[1].Value), span)), span)
            : Emit(i32, _f.Len(place), span);
        return Emit(type, _f.Slice(place, start, end), span);
    }

    private OperandId LowerPinnableReference(IInvocationOperation invocation, IMethodSymbol target, SourceSpan span)
    {
        TypeId reference = CallReturnType(target);
        PlaceId items = PlaceOf(invocation.Instance!);
        TypeId i32 = _builder.Primitive(TypeKind.I32);
        OperandId length = Emit(i32, _f.Len(items), span);
        OperandId empty = Emit(_builder.Primitive(TypeKind.Bool), _f.Binop(BinOp.Eq, ArithMode.Default, length, _f.Const(_builder.IntConstant(i32, 0))), span);
        LocalId result = NewTemp(reference);
        BlockId none = _f.NewBlock();
        BlockId first = _f.NewBlock();
        BlockId done = _f.NewBlock();
        _f.Branch(empty, none, first, span);
        _f.SetBlock(none);
        TypeId absent = _builder.Pointer(new TypeId(_module.Types[reference.Index].A), TypeFlags.Nullable);
        _f.Assign(_f.LocalPlace(result), _f.Cast(CastKind.PtrPtr, ArithMode.Default, _f.Const(_builder.NullConstant(absent)), reference), span);
        _f.Goto(done, span);
        _f.SetBlock(first);
        _f.Assign(_f.LocalPlace(result), _f.Cast(CastKind.SlicePtr, ArithMode.Default, _f.Copy(items), reference), span);
        _f.Goto(done, span);
        _f.SetBlock(done);
        return _f.Copy(_f.LocalPlace(result));
    }

    private static bool IsRangeAccess(IOperation access) => access.ChildOperations.Last() is IRangeOperation;

    private PlaceId ImplicitElementPlace(IOperation access)
    {
        IOperation[] children = access.ChildOperations.ToArray();
        SourceSpan span = SpanOf(access);
        PlaceId container = PlaceOf(children[0]);
        OperandId position = FromEnd(children[1], container, span) ?? LowerValue(children[1]);
        return _f.Project(container, ProjectionKind.Index, position.Index);
    }

    private OperandId? FromEnd(IOperation index, PlaceId container, SourceSpan span)
    {
        if (index is IUnaryOperation { OperatorKind: UnaryOperatorKind.Hat } hat)
        {
            TypeId i32 = _builder.Primitive(TypeKind.I32);
            OperandId length = Emit(i32, _f.Len(container), span);
            return Emit(i32, _f.Binop(BinOp.Sub, ArithMode.Default, length, Snapshot(LowerValue(hat.Operand), span)), span);
        }

        return null;
    }

    private OperandId LowerRangeSlice(IOperation access)
    {
        IOperation[] children = access.ChildOperations.ToArray();
        SourceSpan span = SpanOf(access);
        var range = (IRangeOperation)children[1];
        PlaceId container = PlaceOf(children[0]);
        TypeId i32 = _builder.Primitive(TypeKind.I32);
        OperandId start = range.LeftOperand is null
            ? _f.Const(_builder.IntConstant(i32, 0))
            : RangeBound(range.LeftOperand, container, span);
        OperandId end = range.RightOperand is null
            ? Emit(i32, _f.Len(container), span)
            : RangeBound(range.RightOperand, container, span);
        TypeId type = frontend.Types.Map(access.Type!, access.Syntax.GetLocation());
        return Emit(type, _f.Slice(container, start, end), span);
    }

    private OperandId RangeBound(IOperation bound, PlaceId container, SourceSpan span)
    {
        IOperation inner = bound is IConversionOperation { Operand.Type.SpecialType: SpecialType.System_Int32 } conversion ? conversion.Operand : bound;
        return FromEnd(inner, container, span) ?? Snapshot(LowerValue(inner), span);
    }

    private static bool IsEnumeratorMember(INamedTypeSymbol type) =>
        type.Name == "IEnumerator" || type is { Name: "Enumerator", ContainingType: { } outer } && TypeMapper.IsSpanLike(outer);

    private OperandId LowerRangeEnumerator(IInvocationOperation enumeration)
    {
        SourceSpan span = SpanOf(enumeration);
        IOperation source = enumeration.Arguments[0].Value;
        while (source is IConversionOperation or IParenthesizedOperation)
        {
            source = source is IConversionOperation conversion ? conversion.Operand : ((IParenthesizedOperation)source).Operand;
        }

        if (source is not IRangeOperation range || range.LeftOperand is null || range.RightOperand is null)
        {
            throw new UnsupportedConstructException("foreach over a range needs a range with both bounds written", enumeration.Syntax.GetLocation());
        }

        TypeId i32 = _builder.Primitive(TypeKind.I32);
        OperandId start = Snapshot(LowerValue(BoundValue(range.LeftOperand)), span);
        OperandId end = Snapshot(LowerValue(BoundValue(range.RightOperand)), span);
        OperandId before = Emit(i32, _f.Binop(BinOp.Sub, ArithMode.Wrap, start, _f.Const(_builder.IntConstant(i32, 1))), span);
        TypeId type = frontend.Types.Map(enumeration.Type!, enumeration.Syntax.GetLocation());
        return Emit(type, _f.Aggregate(type, [before, end]), span);
    }

    private static IOperation BoundValue(IOperation bound)
    {
        if (bound is IUnaryOperation { OperatorKind: UnaryOperatorKind.Hat })
        {
            throw new UnsupportedConstructException("foreach over a range with a bound from the end is not supported", bound.Syntax.GetLocation());
        }

        return bound is IConversionOperation { Operand.Type.SpecialType: SpecialType.System_Int32 } conversion ? conversion.Operand : bound;
    }

    private OperandId LowerRangeMoveNext(IInvocationOperation advance)
    {
        SourceSpan span = SpanOf(advance);
        TypeId i32 = _builder.Primitive(TypeKind.I32);
        PlaceId enumerator = PlaceOf(advance.Instance!);
        PlaceId current = _f.Project(enumerator, ProjectionKind.Field, RangeCurrent);
        OperandId next = Emit(i32, _f.Binop(BinOp.Add, ArithMode.Wrap, _f.Copy(current), _f.Const(_builder.IntConstant(i32, 1))), span);
        _f.Assign(current, _f.Use(next), span);
        OperandId end = _f.Copy(_f.Project(enumerator, ProjectionKind.Field, RangeEnd));
        return Emit(_builder.Primitive(TypeKind.Bool), _f.Binop(BinOp.Lt, ArithMode.Default, next, end), span);
    }

    private OperandId LowerArrayEnumerator(IInvocationOperation enumeration)
    {
        SourceSpan span = SpanOf(enumeration);
        IOperation source = enumeration.Instance!;
        while (source is IConversionOperation conversion)
        {
            source = conversion.Operand;
        }

        PlaceId array = PlaceOf(source);
        TypeId arrayType = IrTyper.OfPlace(_module, _body, array);
        TypeId i32 = _builder.Primitive(TypeKind.I32);
        TypeId sliceType = _builder.SliceOf(new TypeId(_module.Types[arrayType.Index].A), false);
        OperandId items = Emit(sliceType, _f.Slice(array, _f.Const(_builder.IntConstant(i32, 0)), _f.Const(_builder.IntConstant(i32, _module.Types[arrayType.Index].B))), span);
        TypeId type = _builder.StructType(frontend.Types.EnumeratorOf(sliceType));
        return Emit(type, _f.Aggregate(type, [items, _f.Const(_builder.IntConstant(i32, -1))]), span);
    }

    private OperandId LowerFixedInitializer(IOperation initializer)
    {
        SourceSpan span = SpanOf(initializer);
        IOperation source = initializer.ChildOperations.FirstOrDefault() ?? throw new UnsupportedConstructException("a fixed initializer has no operand", initializer.Syntax.GetLocation());
        while (source is IConversionOperation conversion)
        {
            source = conversion.Operand;
        }

        TypeId pointerType = frontend.Types.Map(initializer.Type is IPointerTypeSymbol ? initializer.Type : throw new UnsupportedConstructException("a fixed initializer is not a pointer", initializer.Syntax.GetLocation()), initializer.Syntax.GetLocation());
        if (source.Type is IArrayTypeSymbol)
        {
            PlaceId array = PlaceOf(source);
            TypeId arrayType = IrTyper.OfPlace(_module, _body, array);
            return AddressOfFirst(array, new TypeId(_module.Types[arrayType.Index].A), pointerType, span);
        }

        OperandId pinned = LowerValue(source);
        if (source is IAddressOfOperation || IsPointer(pinned))
        {
            return Emit(pointerType, _f.Cast(CastKind.PtrPtr, ArithMode.Default, pinned, pointerType), span);
        }

        TypeNode held = _module.Types[OperandType(pinned).Index];
        TypeNode wanted = _module.Types[pointerType.Index];
        if (held.Kind != TypeKind.Slice || !held.Flags.HasFlag(TypeFlags.Const) || wanted.Flags.HasFlag(TypeFlags.Const))
        {
            return Emit(pointerType, _f.Cast(CastKind.SlicePtr, ArithMode.Default, pinned, pointerType), span);
        }

        TypeId view = _builder.Pointer(new TypeId(wanted.A), wanted.Flags | TypeFlags.Const);
        OperandId start = Emit(view, _f.Cast(CastKind.SlicePtr, ArithMode.Default, pinned, view), span);
        return Emit(pointerType, _f.Cast(CastKind.PtrPtr, ArithMode.Default, start, pointerType), span);
    }

    private OperandId LowerArrayValue(IOperation creation)
    {
        Location location = creation.Syntax.GetLocation();
        SourceSpan span = SpanOf(creation);
        int count = FixedArrays.LengthOf(creation);
        if (count == FixedArrays.NotConstant)
        {
            throw new UnsupportedConstructException("an array has a constant length", location);
        }

        TypeId element = frontend.Types.Map(((IArrayTypeSymbol)creation.Type!).ElementType, location);
        TypeId arrayType = _builder.ArrayOf(element, count);
        List<IOperation> elements = [.. FixedArrays.ElementsOf(creation)];
        if (elements.Count == 0)
        {
            return Zero(arrayType, span);
        }

        var values = new List<OperandId>();
        foreach (IOperation item in elements)
        {
            values.Add(Snapshot(LowerValue(item), span));
        }

        return Emit(arrayType, _f.Aggregate(arrayType, values), span);
    }

    private OperandId LowerCollectionExpression(ICollectionExpressionOperation collection)
    {
        SourceSpan span = SpanOf(collection);
        TypeId type = frontend.Types.Map(collection.Type!, collection.Syntax.GetLocation());
        if (collection.Elements.Length == 0 && TypeMapper.IsSpanLike(collection.Type!))
        {
            return _f.Const(ZeroConstant(type));
        }

        TypeNode slice = _module.Types[type.Index];
        TypeId arrayType = _builder.ArrayOf(new TypeId(slice.A), collection.Elements.Length);
        LocalId storage = NewTemp(arrayType);
        var values = new List<OperandId>();
        foreach (IOperation element in collection.Elements)
        {
            if (element is ISpreadOperation)
            {
                throw new UnsupportedConstructException("a spread element is not supported yet", element.Syntax.GetLocation());
            }

            values.Add(Snapshot(LowerValue(element), span));
        }

        _f.Assign(_f.LocalPlace(storage), _f.Aggregate(arrayType, values), span);
        TypeId i32 = _builder.Primitive(TypeKind.I32);
        OperandId start = _f.Const(_builder.IntConstant(i32, 0));
        OperandId end = _f.Const(_builder.IntConstant(i32, collection.Elements.Length));
        return Emit(type, _f.Slice(_f.LocalPlace(storage), start, end), span);
    }

    private OperandId LowerGetEnumerator(IInvocationOperation enumeration)
    {
        SourceSpan span = SpanOf(enumeration);
        TypeId type = frontend.Types.Map(enumeration.Type!, enumeration.Syntax.GetLocation());
        OperandId items = Snapshot(LowerValue(enumeration.Instance!), span);
        OperandId before = _f.Const(_builder.IntConstant(_builder.Primitive(TypeKind.I32), -1));
        return Emit(type, _f.Aggregate(type, [items, before]), span);
    }

    private OperandId LowerMoveNext(IInvocationOperation advance)
    {
        SourceSpan span = SpanOf(advance);
        TypeId i32 = _builder.Primitive(TypeKind.I32);
        PlaceId enumerator = PlaceOf(advance.Instance!);
        PlaceId index = _f.Project(enumerator, ProjectionKind.Field, EnumeratorIndex);
        OperandId next = Emit(i32, _f.Binop(BinOp.Add, ArithMode.Wrap, _f.Copy(index), _f.Const(_builder.IntConstant(i32, 1))), span);
        _f.Assign(index, _f.Use(next), span);
        OperandId length = Emit(i32, _f.Len(_f.Project(enumerator, ProjectionKind.Field, EnumeratorItems)), span);
        return Emit(_builder.Primitive(TypeKind.Bool), _f.Binop(BinOp.Lt, ArithMode.Default, next, length), span);
    }

    private OperandId LowerSliceOfWhole(IOperation source, TypeId type, SourceSpan span)
    {
        PlaceId place = PlaceOf(source);
        TypeId i32 = _builder.Primitive(TypeKind.I32);
        OperandId end = Emit(i32, _f.Len(place), span);
        TypeNode stored = _module.Types[IrTyper.OfPlace(_module, _body, place).Index];
        TypeNode wanted = _module.Types[type.Index];
        if (stored.Kind == TypeKind.Array && wanted.Kind == TypeKind.Slice && stored.A != wanted.A)
        {
            TypeId natural = _builder.SliceOf(new TypeId(stored.A), wanted.Flags.HasFlag(TypeFlags.Const));
            OperandId whole = Emit(natural, _f.Slice(place, _f.Const(_builder.IntConstant(i32, 0)), end), span);
            return Emit(type, _f.Cast(CastKind.Bitcast, ArithMode.Default, whole, type), span);
        }

        return Emit(type, _f.Slice(place, _f.Const(_builder.IntConstant(i32, 0)), end), span);
    }

    private const string SkipLocalsInitType = "System.Runtime.CompilerServices.SkipLocalsInitAttribute";

    private static IOperation Unparenthesized(IOperation operation)
    {
        while (operation is IParenthesizedOperation parenthesized)
        {
            operation = parenthesized.Operand;
        }

        return operation;
    }

    private OperandId LowerStackAlloc(IOperation operation)
    {
        Location location = operation.Syntax.GetLocation();
        TypeId pointerType = frontend.Types.Map(operation.Type!, location);
        TypeId element = IrTyper.Pointee(_module, pointerType);
        List<IOperation> children = [.. operation.ChildOperations];
        List<IOperation> elements = [.. children.Skip(1).SelectMany(child => child is IArrayInitializerOperation nested ? nested.ElementValues : [child])];
        return LowerStackMemory(children[0], elements, operation.Syntax, element, pointerType, StackInit(operation.Syntax), out _);
    }

    private OperandId LowerStackArrayAsSpan(IArrayCreationOperation creation, TypeId spanType)
    {
        SourceSpan span = SpanOf(creation);
        TypeNode slice = _module.Types[spanType.Index];
        TypeId element = new(slice.A);
        TypeFlags flags = TypeFlags.Nullable | TypeFlags.Many | (slice.Flags & TypeFlags.Const);
        TypeId pointerType = _builder.Pointer(element, flags);
        List<IOperation> elements = creation.Initializer is { } initializer ? [.. initializer.ElementValues] : [];
        IOperation? size = creation.DimensionSizes.Length == 1 && creation.DimensionSizes[0].ConstantValue is not { HasValue: true } ? creation.DimensionSizes[0] : null;
        int constantLength = creation.DimensionSizes.Length == 1 && creation.DimensionSizes[0].ConstantValue is { HasValue: true, Value: int declared } ? declared : elements.Count;
        OperandId pointer = LowerStackMemory(size, elements, creation.Syntax, element, pointerType, AllocaInit.Zero, out OperandId length, constantLength);
        return Emit(spanType, _f.Aggregate(spanType, [pointer, length]), span);
    }

    private OperandId LowerStackMemory(IOperation? size, List<IOperation> elements, SyntaxNode syntax, TypeId element, TypeId pointerType, AllocaInit init, out OperandId length, int? knownCount = null)
    {
        SourceSpan span = frontend.SpanOf(syntax.GetLocation());
        TypeId usize = _builder.Primitive(TypeKind.USize);
        TypeId i32 = _builder.Primitive(TypeKind.I32);
        int count = knownCount ?? elements.Count;
        if (size is not null && knownCount is null && size.ConstantValue is { HasValue: true, Value: int declared })
        {
            count = declared;
            size = null;
        }

        if (size is not null)
        {
            OperandId runtime = Snapshot(LowerValue(size), span);
            OperandId wide = Emit(usize, _f.Cast(CastKind.IntInt, ArithMode.Default, runtime, usize), span);
            length = runtime;
            return Emit(pointerType, _f.Alloca(element, wide, init), span);
        }

        length = _f.Const(_builder.IntConstant(i32, count));
        if (IsInLoop(syntax))
        {
            return LowerLoopStackAlloc(elements, element, pointerType, count, init, span);
        }

        TypeId arrayType = _builder.ArrayOf(element, count);
        LocalId storage = NewTemp(arrayType);
        if (elements.Count > 0)
        {
            var values = new List<OperandId>();
            foreach (IOperation item in elements)
            {
                values.Add(Snapshot(LowerValue(item), span));
            }

            _f.Assign(_f.LocalPlace(storage), _f.Aggregate(arrayType, values), span);
        }
        else
        {
            OperandId initial = init == AllocaInit.Undef ? _f.Undef(arrayType) : Zero(arrayType, span);
            _f.Assign(_f.LocalPlace(storage), _f.Use(initial), span);
        }

        return AddressOfFirst(storage, element, pointerType, span);
    }

    private AllocaInit StackInit(SyntaxNode node)
    {
        for (ISymbol? symbol = frontend.ModelOf(node.SyntaxTree).GetEnclosingSymbol(node.SpanStart); symbol is not null; symbol = symbol.ContainingSymbol)
        {
            if (SkipsLocalsInit(symbol) || symbol is IMethodSymbol { AssociatedSymbol: { } owner } && SkipsLocalsInit(owner))
            {
                return AllocaInit.Undef;
            }
        }

        return AllocaInit.Zero;
    }

    private static bool SkipsLocalsInit(ISymbol symbol) =>
        symbol.GetAttributes().Any(attribute => attribute.AttributeClass?.ToDisplayString() == SkipLocalsInitType);

    private static bool IsInLoop(SyntaxNode node)
    {
        foreach (SyntaxNode ancestor in node.Ancestors())
        {
            switch (ancestor)
            {
                case ForStatementSyntax or WhileStatementSyntax or DoStatementSyntax or CommonForEachStatementSyntax:
                    return true;
                case BaseMethodDeclarationSyntax or LocalFunctionStatementSyntax or AnonymousFunctionExpressionSyntax:
                    return false;
            }
        }

        return false;
    }

    private OperandId LowerLoopStackAlloc(List<IOperation> elements, TypeId element, TypeId pointerType, int count, AllocaInit init, SourceSpan span)
    {
        TypeId usize = _builder.Primitive(TypeKind.USize);
        OperandId memory = Emit(pointerType, _f.Alloca(element, _f.Const(_builder.IntConstant(usize, count)), init), span);
        if (elements.Count == 0)
        {
            return memory;
        }

        LocalId pointer = NewTemp(pointerType);
        _f.Assign(_f.LocalPlace(pointer), _f.Use(memory), span);
        int index = 0;
        foreach (IOperation item in elements)
        {
            OperandId value = Snapshot(LowerValue(item), span);
            OperandId offset = ToIndexType(_f.Const(_builder.IntConstant(_builder.Primitive(TypeKind.I32), index++)), span);
            OperandId slot = Emit(pointerType, _f.Binop(BinOp.Add, ArithMode.Default, _f.Copy(_f.LocalPlace(pointer)), offset), span);
            LocalId slotLocal = NewTemp(pointerType);
            _f.Assign(_f.LocalPlace(slotLocal), _f.Use(slot), span);
            _f.Assign(_f.DerefPlace(slotLocal), _f.Use(value), span);
        }

        return _f.Copy(_f.LocalPlace(pointer));
    }

    private OperandId AddressOfFirst(LocalId storage, TypeId element, TypeId pointerType, SourceSpan span) =>
        AddressOfFirst(_f.LocalPlace(storage), element, pointerType, span);

    private OperandId AddressOfFirst(PlaceId array, TypeId element, TypeId pointerType, SourceSpan span)
    {
        OperandId zero = _f.Const(_builder.IntConstant(_builder.Primitive(TypeKind.I32), 0));
        PlaceId first = _f.Project(array, ProjectionKind.Index, zero.Index);
        TypeId unique = _builder.Pointer(element, TypeFlags.None);
        OperandId address = Emit(unique, _f.Addr(first, true), span);
        return Emit(pointerType, _f.Cast(CastKind.PtrPtr, ArithMode.Default, address, pointerType), span);
    }

    private OperandId LowerIsNull(IIsNullOperation isNull)
    {
        SourceSpan span = SpanOf(isNull);
        TypeId boolean = _builder.Primitive(TypeKind.Bool);
        if (TypeMapper.IsNullable(isNull.Operand.Type))
        {
            OperandId present = Emit(boolean, _f.HasPayload(PlaceOf(isNull.Operand)), span);
            return Emit(boolean, _f.Unop(UnOp.Not, ArithMode.Default, present), span);
        }

        OperandId value = LowerValue(isNull.Operand);
        if (_module.Types[OperandType(value).Index].Kind is TypeKind.Dyn or TypeKind.Closure or TypeKind.Fn)
        {
            return Emit(boolean, _f.Intrinsic(IrTyper.DynIsNullIntrinsic, [value]), span);
        }

        return Emit(boolean, _f.Binop(BinOp.Eq, ArithMode.Default, value, _f.Const(_builder.NullConstant(OperandType(value)))), span);
    }

    private OperandId LowerNullableMember(IPropertyReferenceOperation member)
    {
        SourceSpan span = SpanOf(member);
        PlaceId place = PlaceOf(member.Instance!);
        if (member.Property.Name == "HasValue")
        {
            return Emit(_builder.Primitive(TypeKind.Bool), _f.HasPayload(place), span);
        }

        return _f.Copy(_f.Project(place, ProjectionKind.Payload, 0));
    }

    private OperandId LowerGetValueOrDefault(IInvocationOperation invocation, SourceSpan span)
    {
        TypeId payloadType = frontend.Types.Map(invocation.Type!, invocation.Syntax.GetLocation());
        PlaceId place = PlaceOf(invocation.Instance!);
        OperandId fallback = invocation.Arguments.Length == 1
            ? Snapshot(LowerValue(invocation.Arguments[0].Value), span)
            : Zero(payloadType, span);
        LocalId result = NewTemp(payloadType);
        OperandId present = Emit(_builder.Primitive(TypeKind.Bool), _f.HasPayload(place), span);
        BlockId has = _f.NewBlock();
        BlockId missing = _f.NewBlock();
        BlockId join = _f.NewBlock();
        _f.Branch(present, has, missing, span);
        _f.SetBlock(has);
        _f.Assign(_f.LocalPlace(result), _f.Use(_f.Copy(_f.Project(place, ProjectionKind.Payload, 0))), span);
        _f.Goto(join, span);
        _f.SetBlock(missing);
        _f.Assign(_f.LocalPlace(result), _f.Use(fallback), span);
        _f.Goto(join, span);
        _f.SetBlock(join);
        return _f.Copy(_f.LocalPlace(result));
    }

    private OperandId LowerTuple(ITupleOperation tuple)
    {
        SourceSpan span = SpanOf(tuple);
        var elements = new List<OperandId>();
        foreach (IOperation element in tuple.Elements)
        {
            elements.Add(Snapshot(LowerValue(element), span));
        }

        TypeId type = frontend.Types.Map(tuple.Type!, tuple.Syntax.GetLocation());
        return Emit(type, _f.Aggregate(type, elements), span);
    }

    private OperandId LowerDeconstruction(IDeconstructionAssignmentOperation deconstruction)
    {
        SourceSpan span = SpanOf(deconstruction);
        var accessed = new Dictionary<IOperation, Target>();
        foreach (IOperation element in LeavesOf(deconstruction.Target))
        {
            if (IsAccessorTarget(element))
            {
                accessed[element] = TargetOf(element);
            }
            else if (element is not (ILocalReferenceOperation or IParameterReferenceOperation or IDiscardOperation or IDeclarationExpressionOperation))
            {
                Target placed = TargetOf(element);
                accessed[element] = placed with { Place = Pinned(placed.Place, SpanOf(element)) };
            }
        }

        OperandId value = LowerValue(deconstruction.Value);
        LocalId held = NewTemp(OperandType(value));
        _f.Assign(_f.LocalPlace(held), _f.Use(value), span);
        OperandId parts = Split(_f.LocalPlace(held), TargetsOf(deconstruction.Target), DeconstructionOf(deconstruction), accessed, deconstruction.Type, span, out bool through);
        return through ? parts : _f.Copy(_f.LocalPlace(held));
    }

    private static IEnumerable<IOperation> LeavesOf(IOperation target) => target switch
    {
        ITupleOperation tuple => tuple.Elements.SelectMany(LeavesOf),
        IDeclarationExpressionOperation { Expression: ITupleOperation tuple } => LeavesOf(tuple),
        _ => [target],
    };

    private static ITupleOperation TargetsOf(IOperation target) => target switch
    {
        ITupleOperation tuple => tuple,
        IDeclarationExpressionOperation { Expression: ITupleOperation tuple } => tuple,
        _ => throw new UnsupportedConstructException("this deconstruction is not supported yet", target.Syntax.GetLocation()),
    };

    private DeconstructionInfo DeconstructionOf(IDeconstructionAssignmentOperation deconstruction)
    {
        SemanticModel model = frontend.ModelOf(deconstruction.Syntax.SyntaxTree);
        switch (deconstruction.Syntax.AncestorsAndSelf().FirstOrDefault(node => node is AssignmentExpressionSyntax or ForEachVariableStatementSyntax))
        {
            case AssignmentExpressionSyntax assignment:
                DeconstructionInfo found = model.GetDeconstructionInfo(assignment);
                return found.Nested.IsDefaultOrEmpty && found.Method is null ? Rebound(model, assignment) : found;
            case ForEachVariableStatementSyntax loop:
                return model.GetDeconstructionInfo(loop);
            default:
                throw new UnsupportedConstructException("this deconstruction is not supported yet", deconstruction.Syntax.GetLocation());
        }
    }

    private static DeconstructionInfo Rebound(SemanticModel model, AssignmentExpressionSyntax assignment)
    {
        StatementSyntax? enclosing = assignment.FirstAncestorOrSelf<StatementSyntax>();
        ExpressionStatementSyntax alone = SyntaxFactory.ExpressionStatement(assignment.WithoutTrivia());
        return enclosing is not null && model.TryGetSpeculativeSemanticModel(enclosing.SpanStart, alone, out SemanticModel? speculative)
            ? speculative.GetDeconstructionInfo((AssignmentExpressionSyntax)speculative.SyntaxTree.GetRoot().DescendantNodesAndSelf().First(node => node is AssignmentExpressionSyntax))
            : throw new UnsupportedConstructException("this deconstruction is not supported yet", assignment.GetLocation());
    }

    private OperandId Split(PlaceId source, ITupleOperation targets, DeconstructionInfo info, Dictionary<IOperation, Target> accessed, ITypeSymbol? produced, SourceSpan span, out bool rebuilt)
    {
        rebuilt = info.Method is not null;
        PlaceId[] parts = info.Method is { } method
            ? Deconstructed(method, source, targets.Syntax.GetLocation(), span)
            : [.. Enumerable.Range(0, targets.Elements.Length).Select(index => _f.Project(source, ProjectionKind.Field, index))];
        var values = new List<OperandId>();
        for (int i = 0; i < targets.Elements.Length; i++)
        {
            IOperation target = targets.Elements[i];
            if (target is ITupleOperation or IDeclarationExpressionOperation { Expression: ITupleOperation })
            {
                ITypeSymbol? inner = produced is INamedTypeSymbol { IsTupleType: true } tuple ? tuple.TupleElements[i].Type : null;
                values.Add(Split(parts[i], TargetsOf(target), info.Nested[i], accessed, inner, span, out bool nested));
                rebuilt |= nested;
                continue;
            }

            OperandId part = _f.Copy(parts[i]);
            if (info.Nested.Length > i && info.Nested[i].Conversion is { IsUserDefined: true } declared && UserOperator(declared.MethodSymbol) is { } converter)
            {
                part = CallOperator(converter, [Snapshot(part, span)], ArithMode.Default, span)!.Value;
                rebuilt = true;
            }

            if (accessed.TryGetValue(target, out Target through))
            {
                part = Widened(part, StoredType(through), span);
                Write(through, part, span);
                values.Add(part);
                continue;
            }

            PlaceId place = PlaceOf(target);
            part = Widened(part, IrTyper.OfPlace(_module, _body, place), span);
            _f.Assign(place, _f.Use(part), span);
            values.Add(part);
        }

        if (!rebuilt || produced is null)
        {
            return default;
        }

        TypeId aggregate = frontend.Types.Map(produced, targets.Syntax.GetLocation());
        return Emit(aggregate, _f.Aggregate(aggregate, values), span);
    }

    private PlaceId Copied(PlaceId place, SourceSpan span) => _f.LocalPlace(Spill(_f.Copy(place), span));

    private OperandId Widened(OperandId value, TypeId target, SourceSpan span)
    {
        TypeKind from = _module.Types[OperandType(value).Index].Kind;
        TypeKind to = _module.Types[target.Index].Kind;
        if (OperandType(value) == target)
        {
            return value;
        }

        if (IrTypes.IsInteger(from) && IrTypes.IsInteger(to))
        {
            return Emit(target, _f.Cast(CastKind.IntInt, ArithMode.Wrap, value, target), span);
        }

        if (IrTypes.IsInteger(from) && IrTypes.IsFloat(to))
        {
            return Emit(target, _f.Cast(CastKind.IntFloat, ArithMode.Default, value, target), span);
        }

        if (IrTypes.IsFloat(from) && IrTypes.IsFloat(to))
        {
            return Emit(target, _f.Cast(CastKind.FloatFloat, ArithMode.Default, value, target), span);
        }

        if (to == TypeKind.Optional && from != TypeKind.Optional)
        {
            return Emit(target, _f.OptionalSome(Widened(value, PayloadOf(target), span)), span);
        }

        return value;
    }

    private PlaceId[] Deconstructed(IMethodSymbol method, PlaceId source, Location use, SourceSpan span)
    {
        IMethodSymbol callee = method.GetConstructedReducedFrom() ?? method;
        bool classic = callee.IsExtensionMethod;
        Location location = method.Locations.FirstOrDefault() ?? Location.None;
        TypeId self = IrTyper.OfPlace(_module, _body, source);
        if (method.ContainingType.TypeKind == Microsoft.CodeAnalysis.TypeKind.Interface && _module.Types[self.Index].Kind != TypeKind.Param)
        {
            throw new UnsupportedConstructException("Deconstruct of an interface value is not supported yet", use);
        }

        RefKind kind = classic
            ? callee.Parameters[0].RefKind
            : method.ContainingType.IsExtension
                ? method.ContainingType.ExtensionParameter!.RefKind
                : frontend.IsReadOnlyMember(method) ? RefKind.In : RefKind.Ref;
        bool mutable = kind == RefKind.Ref;
        var arguments = new List<OperandId>
        {
            kind == RefKind.None
                ? Snapshot(_f.Copy(source), span)
                : Emit(_builder.Pointer(self, mutable ? TypeFlags.None : TypeFlags.Const), _f.Addr(source, mutable), span),
        };
        var parts = new List<PlaceId>();
        foreach (IParameterSymbol parameter in classic ? callee.Parameters.Skip(1) : method.Parameters)
        {
            PlaceId part = _f.LocalPlace(NewTemp(frontend.Types.Map(parameter.Type, location)));
            TypeId pointer = _builder.Pointer(IrTyper.OfPlace(_module, _body, part), TypeFlags.None);
            arguments.Add(Emit(pointer, _f.Addr(part, true), span));
            parts.Add(part);
        }

        if (_module.Types[self.Index].Kind == TypeKind.Param && method.ContainingType.TypeKind == Microsoft.CodeAnalysis.TypeKind.Interface)
        {
            TypeId contract = frontend.Types.InterfaceType(method.ContainingType, location);
            string name = _module.Text(new StringId(_module.Types[self.Index].A));
            _f.CallStatement(_f.CallConstrained(_builder.ConstrainedRef(name, contract, method.Name), arguments), span);
        }
        else
        {
            frontend.Referenced(callee, use);
            _f.CallStatement(_f.CallDirect(frontend.Declare(callee), arguments, TypeArguments(callee)), span);
        }

        return [.. parts];
    }

    private OperandId TestPattern(IPatternOperation pattern, PlaceId place, SourceSpan span)
    {
        TypeId boolean = _builder.Primitive(TypeKind.Bool);
        if (pattern.InputType is ITypeParameterSymbol parameter && pattern is IDeclarationPatternOperation or ITypePatternOperation)
        {
            return TestTypeParameter(pattern, parameter, place, span);
        }

        if (TypeMapper.IsUnion(pattern.InputType) && pattern is IDeclarationPatternOperation or ITypePatternOperation)
        {
            return TestUnion(pattern, place, span);
        }

        if (_module.Types[IrTyper.OfPlace(_module, _body, place).Index].Kind == TypeKind.Optional
            && pattern is not (IDiscardPatternOperation or INegatedPatternOperation or IBinaryPatternOperation))
        {
            if (pattern is IConstantPatternOperation nullTest && IsNullLiteral(nullTest.Value))
            {
                OperandId present = Emit(boolean, _f.HasPayload(place), span);
                return Emit(boolean, _f.Unop(UnOp.Not, ArithMode.Default, present), span);
            }

            return TestPayload(pattern, place, span);
        }

        if (pattern is IConstantPatternOperation absentTest && IsNullLiteral(absentTest.Value) && IsReferenceValue(IrTyper.OfPlace(_module, _body, place)))
        {
            return NullTest(_f.Copy(place), span);
        }

        switch (pattern)
        {
            case IConstantPatternOperation constant when TypeMapper.IsString(constant.Value.Type):
                return TextEquals(_f.Copy(place), LowerValue(constant.Value), span);
            case IConstantPatternOperation constant:
                return Emit(boolean, _f.Binop(BinOp.Eq, ArithMode.Default, _f.Copy(place), LowerValue(constant.Value)), span);
            case IRelationalPatternOperation relational:
                BinOp op = relational.OperatorKind switch
                {
                    BinaryOperatorKind.LessThan => BinOp.Lt,
                    BinaryOperatorKind.LessThanOrEqual => BinOp.Le,
                    BinaryOperatorKind.GreaterThan => BinOp.Gt,
                    BinaryOperatorKind.GreaterThanOrEqual => BinOp.Ge,
                    _ => throw new UnsupportedConstructException("the relational pattern is not supported yet", pattern.Syntax.GetLocation()),
                };
                return Emit(boolean, _f.Binop(op, ArithMode.Default, _f.Copy(place), LowerValue(relational.Value)), span);
            case IBinaryPatternOperation binary:
                OperandId left = TestPattern(binary.LeftPattern, place, span);
                OperandId right = TestPattern(binary.RightPattern, place, span);
                BinOp combine = binary.OperatorKind == BinaryOperatorKind.And ? BinOp.And : BinOp.Or;
                return Emit(boolean, _f.Binop(combine, ArithMode.Default, left, right), span);
            case INegatedPatternOperation negated:
                return Emit(boolean, _f.Unop(UnOp.Not, ArithMode.Default, TestPattern(negated.Pattern, place, span)), span);
            case IDiscardPatternOperation:
                return _f.Const(_builder.BoolConstant(boolean, true));
            case IDeclarationPatternOperation declaration:
                if (declaration.DeclaredSymbol is ILocalSymbol declared)
                {
                    _f.Assign(_f.LocalPlace(LocalOf(declared, span)), _f.Use(_f.Copy(place)), span);
                }

                return _f.Const(_builder.BoolConstant(boolean, true));
            case IRecursivePatternOperation recursive:
                return TestRecursive(recursive, place, span);
            case IListPatternOperation list:
                return TestList(list, place, span);
            default:
                throw new UnsupportedConstructException("the pattern " + pattern.Kind + " is not supported yet", pattern.Syntax.GetLocation());
        }
    }

    private OperandId TestUnion(IPatternOperation pattern, PlaceId place, SourceSpan span)
    {
        Location location = pattern.Syntax.GetLocation();
        ITypeSymbol matched = (pattern switch
        {
            IDeclarationPatternOperation declaration => declaration.MatchedType,
            ITypePatternOperation type => type.MatchedType,
            _ => null,
        }) ?? throw new UnsupportedConstructException("the pattern " + pattern.Kind + " is not supported on a union", location);
        if (matched.TypeKind == Microsoft.CodeAnalysis.TypeKind.Interface)
        {
            return TestUnionInterface(pattern, matched, place, location, span);
        }

        int member = frontend.Types.UnionMemberIndex((INamedTypeSymbol)pattern.InputType, matched, location);
        if (member < 0)
        {
            throw new UnsupportedConstructException(matched.ToDisplayString() + " is not a member of " + pattern.InputType.ToDisplayString(), location);
        }

        OperandId result = TestMember(member, place, span);
        if (pattern is IDeclarationPatternOperation { DeclaredSymbol: ILocalSymbol declared })
        {
            LocalId bound = LocalOf(declared, span);
            _f.Assign(_f.LocalPlace(bound), _f.Use(Zero(_body.Locals[bound.Index].Type, span)), span);
            BlockId bind = _f.NewBlock();
            BlockId join = _f.NewBlock();
            _f.Branch(result, bind, join, span);
            _f.SetBlock(bind);
            _f.Assign(_f.LocalPlace(bound), _f.Use(_f.Copy(_f.Project(place, ProjectionKind.Payload, member))), span);
            _f.Goto(join, span);
            _f.SetBlock(join);
        }

        return result;
    }

    private OperandId TestUnionInterface(IPatternOperation pattern, ITypeSymbol matched, PlaceId place, Location location, SourceSpan span)
    {
        var union = (INamedTypeSymbol)pattern.InputType;
        var declared = (pattern as IDeclarationPatternOperation)?.DeclaredSymbol as ILocalSymbol;
        if (declared is not null && !SymbolEqualityComparer.Default.Equals(matched, union))
        {
            throw new UnsupportedConstructException("a union value is not bound to a variable of " + matched.ToDisplayString(), location);
        }

        OperandId result = TestUnionType(union, matched, place, location, span);
        if (declared is not null)
        {
            LocalId bound = LocalOf(declared, span);
            _f.Assign(_f.LocalPlace(bound), _f.Use(Zero(_body.Locals[bound.Index].Type, span)), span);
            BlockId bind = _f.NewBlock();
            BlockId join = _f.NewBlock();
            _f.Branch(result, bind, join, span);
            _f.SetBlock(bind);
            _f.Assign(_f.LocalPlace(bound), _f.Use(_f.Copy(place)), span);
            _f.Goto(join, span);
            _f.SetBlock(join);
        }

        return result;
    }

    private OperandId TestUnionType(INamedTypeSymbol union, ITypeSymbol tested, PlaceId place, Location location, SourceSpan span)
    {
        if (tested.TypeKind == Microsoft.CodeAnalysis.TypeKind.Interface)
        {
            (List<int> implementing, int count) = frontend.Types.UnionMembersWhere(union, member => member.AllInterfaces.Contains(tested, SymbolEqualityComparer.Default), location);
            return TestMembers(implementing, count, place, span);
        }

        int index = frontend.Types.UnionMemberIndex(union, tested, location);
        return index < 0 ? False() : TestMember(index, place, span);
    }

    private OperandId False() => _f.Const(_builder.BoolConstant(_builder.Primitive(TypeKind.Bool), false));

    private OperandId TestMember(int member, PlaceId place, SourceSpan span) =>
        CompareTag(BinOp.Eq, UnionDecl.TagOf(member), place, span);

    private OperandId TestMembers(List<int> members, int count, PlaceId place, SourceSpan span)
    {
        if (members.Count == 0)
        {
            return False();
        }

        if (members.Count == count)
        {
            return CompareTag(BinOp.Ne, UnionDecl.NoMemberTag, place, span);
        }

        OperandId any = TestMember(members[0], place, span);
        foreach (int member in members.Skip(1))
        {
            any = Emit(_builder.Primitive(TypeKind.Bool), _f.Binop(BinOp.Or, ArithMode.Default, any, TestMember(member, place, span)), span);
        }

        return any;
    }

    private OperandId CompareTag(BinOp op, int value, PlaceId place, SourceSpan span)
    {
        TypeId tagType = _builder.Primitive(TypeKind.U32);
        OperandId tag = Emit(tagType, _f.Tag(place), span);
        LocalId result = NewTemp(_builder.Primitive(TypeKind.Bool));
        _f.Assign(_f.LocalPlace(result), _f.Binop(op, ArithMode.Default, tag, _f.Const(_builder.IntConstant(tagType, value))), span);
        return _f.Copy(_f.LocalPlace(result));
    }

    private static IOperation WithoutObjectConversion(IOperation operation) =>
        operation is IConversionOperation { Operand: { Type: { } inner } operand } && inner.ToDisplayString() == "System.Type" ? operand : operation;

    private OperandId TestTypeParameter(IPatternOperation pattern, ITypeParameterSymbol parameter, PlaceId place, SourceSpan span)
    {
        Location location = pattern.Syntax.GetLocation();
        ITypeSymbol tested = (pattern switch
        {
            IDeclarationPatternOperation declaration => declaration.MatchedType,
            ITypePatternOperation type => type.MatchedType,
            _ => null,
        }) ?? throw new UnsupportedConstructException("the pattern " + pattern.Kind + " is not supported on a type parameter", location);
        var declared = (pattern as IDeclarationPatternOperation)?.DeclaredSymbol as ILocalSymbol;
        return TestTypeParameter(tested, parameter, place, declared, location, span);
    }

    private OperandId TestTypeParameter(ITypeSymbol tested, ITypeParameterSymbol parameter, PlaceId place, ILocalSymbol? declared, Location location, SourceSpan span)
    {
        if (tested is ITypeParameterSymbol || tested.TypeKind == Microsoft.CodeAnalysis.TypeKind.Interface)
        {
            throw new UnsupportedConstructException("a type parameter is tested against a concrete type only", location);
        }

        TypeId boolean = _builder.Primitive(TypeKind.Bool);
        TypeId target = frontend.Types.Map(tested, location);
        OperandId parameterType = _f.Const(_builder.TypeConstant(frontend.Types.Map(parameter, location)));
        OperandId testedType = _f.Const(_builder.TypeConstant(target));
        LocalId result = NewTemp(boolean);
        _f.Assign(_f.LocalPlace(result), _f.Binop(BinOp.Eq, ArithMode.Default, parameterType, testedType), span);
        if (declared is not null)
        {
            BlockId bind = _f.NewBlock();
            BlockId join = _f.NewBlock();
            _f.Branch(_f.Copy(_f.LocalPlace(result)), bind, join, span);
            _f.SetBlock(bind);
            _f.Assign(_f.LocalPlace(LocalOf(declared, span)), _f.Cast(CastKind.Bitcast, ArithMode.Default, _f.Copy(place), target), span);
            _f.Goto(join, span);
            _f.SetBlock(join);
        }

        return _f.Copy(_f.LocalPlace(result));
    }

    private OperandId TestPayload(IPatternOperation pattern, PlaceId place, SourceSpan span)
    {
        TypeId boolean = _builder.Primitive(TypeKind.Bool);
        LocalId result = NewTemp(boolean);
        _f.Assign(_f.LocalPlace(result), _f.Use(_f.Const(_builder.BoolConstant(boolean, false))), span);
        foreach (IOperation node in pattern.DescendantsAndSelf())
        {
            ILocalSymbol? bound = node switch
            {
                IDeclarationPatternOperation declaration => declaration.DeclaredSymbol as ILocalSymbol,
                IRecursivePatternOperation recursive => recursive.DeclaredSymbol as ILocalSymbol,
                _ => null,
            };
            if (bound is not null)
            {
                LocalId local = LocalOf(bound, span);
                _f.Assign(_f.LocalPlace(local), _f.Use(Zero(_body.Locals[local.Index].Type, span)), span);
            }
        }

        OperandId present = Emit(boolean, _f.HasPayload(place), span);
        BlockId inner = _f.NewBlock();
        BlockId join = _f.NewBlock();
        _f.Branch(present, inner, join, span);
        _f.SetBlock(inner);
        OperandId matched = TestPattern(pattern, _f.Project(place, ProjectionKind.Payload, 0), span);
        _f.Assign(_f.LocalPlace(result), _f.Use(matched), span);
        _f.Goto(join, span);
        _f.SetBlock(join);
        return _f.Copy(_f.LocalPlace(result));
    }

    private OperandId TestRecursive(IRecursivePatternOperation pattern, PlaceId place, SourceSpan span)
    {
        TypeId boolean = _builder.Primitive(TypeKind.Bool);
        OperandId result = IsReferenceValue(IrTyper.OfPlace(_module, _body, place))
            ? Emit(boolean, _f.Unop(UnOp.Not, ArithMode.Default, NullTest(_f.Copy(place), span)), span)
            : _f.Const(_builder.BoolConstant(boolean, true));
        if (pattern.DeclaredSymbol is ILocalSymbol declared)
        {
            _f.Assign(_f.LocalPlace(LocalOf(declared, span)), _f.Use(_f.Copy(place)), span);
        }

        foreach (IPropertySubpatternOperation sub in pattern.PropertySubpatterns)
        {
            PlaceId subject = sub.Member switch
            {
                IFieldReferenceOperation member => _f.Project(place, ProjectionKind.Field, frontend.Types.FieldIndex((INamedTypeSymbol)member.Field.ContainingType, member.Field)),
                IPropertyReferenceOperation member => MatchedProperty(member, place, span),
                _ => throw new UnsupportedConstructException("a property pattern names something that is not a field or a property", sub.Syntax.GetLocation()),
            };
            OperandId test = TestPattern(sub.Pattern, subject, span);
            result = Emit(boolean, _f.Binop(BinOp.And, ArithMode.Default, result, test), span);
        }

        PlaceId[]? parts = pattern.DeconstructSymbol is IMethodSymbol deconstruct
            ? Deconstructed(deconstruct, Copied(place, span), pattern.Syntax.GetLocation(), span)
            : null;
        int position = 0;
        foreach (IPatternOperation sub in pattern.DeconstructionSubpatterns)
        {
            PlaceId part = parts is null ? _f.Project(place, ProjectionKind.Field, position) : parts[position];
            position++;
            OperandId test = TestPattern(sub, part, span);
            result = Emit(boolean, _f.Binop(BinOp.And, ArithMode.Default, result, test), span);
        }

        return result;
    }

    private OperandId TestList(IListPatternOperation pattern, PlaceId place, SourceSpan span)
    {
        ITypeSymbol subject = pattern.InputType;
        if (!TypeMapper.IsSpanLike(subject) && subject is not IArrayTypeSymbol && !TypeMapper.IsString(subject))
        {
            throw new UnsupportedConstructException("a list pattern needs a span, an array or a string", pattern.Syntax.GetLocation());
        }

        TypeId boolean = _builder.Primitive(TypeKind.Bool);
        TypeId i32 = _builder.Primitive(TypeKind.I32);
        foreach (IOperation node in pattern.DescendantsAndSelf())
        {
            ILocalSymbol? bound = node switch
            {
                IDeclarationPatternOperation declaration => declaration.DeclaredSymbol as ILocalSymbol,
                IRecursivePatternOperation recursive => recursive.DeclaredSymbol as ILocalSymbol,
                IListPatternOperation list => list.DeclaredSymbol as ILocalSymbol,
                _ => null,
            };
            if (bound is not null)
            {
                LocalId local = LocalOf(bound, span);
                _f.Assign(_f.LocalPlace(local), _f.Use(Zero(_body.Locals[local.Index].Type, span)), span);
            }
        }

        int sliceAt = -1;
        for (int i = 0; i < pattern.Patterns.Length; i++)
        {
            if (pattern.Patterns[i] is ISlicePatternOperation)
            {
                sliceAt = i;
            }
        }

        int count = pattern.Patterns.Length;
        OperandId length = Emit(i32, _f.Len(place), span);
        BinOp comparison = sliceAt < 0 ? BinOp.Eq : BinOp.Ge;
        int required = sliceAt < 0 ? count : count - 1;
        OperandId lengthMatches = Emit(boolean, _f.Binop(comparison, ArithMode.Default, length, _f.Const(_builder.IntConstant(i32, required))), span);

        LocalId result = NewTemp(boolean);
        _f.Assign(_f.LocalPlace(result), _f.Use(_f.Const(_builder.BoolConstant(boolean, false))), span);
        BlockId elements = _f.NewBlock();
        BlockId join = _f.NewBlock();
        _f.Branch(lengthMatches, elements, join, span);
        _f.SetBlock(elements);
        if (pattern.DeclaredSymbol is ILocalSymbol declared)
        {
            _f.Assign(_f.LocalPlace(LocalOf(declared, span)), _f.Use(_f.Copy(place)), span);
        }

        for (int i = 0; i < count; i++)
        {
            OperandId test;
            if (pattern.Patterns[i] is ISlicePatternOperation slice)
            {
                test = TestSlice(slice, place, length, sliceAt, count - sliceAt - 1, span);
            }
            else
            {
                OperandId position = sliceAt >= 0 && i > sliceAt
                    ? Emit(i32, _f.Binop(BinOp.Sub, ArithMode.Default, length, _f.Const(_builder.IntConstant(i32, count - i))), span)
                    : _f.Const(_builder.IntConstant(i32, i));
                test = TestPattern(pattern.Patterns[i], _f.Project(place, ProjectionKind.Index, position.Index), span);
            }

            BlockId next = _f.NewBlock();
            _f.Branch(test, next, join, span);
            _f.SetBlock(next);
        }

        _f.Assign(_f.LocalPlace(result), _f.Use(_f.Const(_builder.BoolConstant(boolean, true))), span);
        _f.Goto(join, span);
        _f.SetBlock(join);
        return _f.Copy(_f.LocalPlace(result));
    }

    private OperandId TestSlice(ISlicePatternOperation slice, PlaceId place, OperandId length, int start, int after, SourceSpan span)
    {
        if (slice.Pattern is null)
        {
            return _f.Const(_builder.BoolConstant(_builder.Primitive(TypeKind.Bool), true));
        }

        if (slice.Pattern.InputType is IArrayTypeSymbol)
        {
            throw new UnsupportedConstructException("a slice pattern with a subpattern is not supported on an array", slice.Syntax.GetLocation());
        }

        TypeId i32 = _builder.Primitive(TypeKind.I32);
        OperandId end = Emit(i32, _f.Binop(BinOp.Sub, ArithMode.Default, length, _f.Const(_builder.IntConstant(i32, after))), span);
        TypeId sliceType = frontend.Types.Map(slice.Pattern.InputType, slice.Syntax.GetLocation());
        OperandId part = Emit(sliceType, _f.Slice(place, _f.Const(_builder.IntConstant(i32, start)), end), span);
        return TestPattern(slice.Pattern, _f.LocalPlace(Spill(part, span)), span);
    }

    private OperandId ReferenceTo(IOperation operation, bool readOnly, SourceSpan span)
    {
        PlaceId place = PlaceOf(operation);
        TypeId pointee = IrTyper.OfPlace(_module, _body, place);
        TypeFlags flags = readOnly ? TypeFlags.Const : TypeFlags.None;
        OperandId address = Emit(_builder.Pointer(pointee, flags), _f.Addr(place, !readOnly), span);
        TypeId viewed = ViewOf(operation, place);
        return viewed == pointee ? address : Reconciled(address, _builder.Pointer(viewed, flags), span);
    }

    private OperandId LowerAddressOf(IAddressOfOperation address)
    {
        SourceSpan span = SpanOf(address);
        PlaceId place = PlaceOf(address.Reference);
        TypeId pointee = IrTyper.OfPlace(_module, _body, place);
        OperandId pointer = Emit(_builder.Pointer(pointee, TypeFlags.None), _f.Addr(place, true), span);
        TypeId target = frontend.Types.Map(address.Type!, address.Syntax.GetLocation());
        return Emit(target, _f.Cast(CastKind.PtrPtr, ArithMode.Default, pointer, target), span);
    }

    private OperandId LowerRefAssignment(ISimpleAssignmentOperation assignment)
    {
        SourceSpan span = SpanOf(assignment);
        PlaceId target = assignment.Target switch
        {
            ILocalReferenceOperation local => _f.LocalPlace(LocalOf(local.Local, span)),
            IParameterReferenceOperation parameter => _f.LocalPlace(_locals[parameter.Parameter]),
            IFieldReferenceOperation { Field.IsStatic: false } field => _f.Project(
                PlaceOf(field.Instance!),
                ProjectionKind.Field,
                frontend.Types.FieldIndex((INamedTypeSymbol)field.Field.ContainingType, field.Field)),
            _ => throw new UnsupportedConstructException("a ref assignment target is not supported yet", assignment.Syntax.GetLocation()),
        };
        PlaceId source = PlaceOf(assignment.Value);
        bool mutable = assignment.Target is ILocalReferenceOperation { Local.RefKind: RefKind.Ref } or IParameterReferenceOperation { Parameter.RefKind: RefKind.Ref }
            or IFieldReferenceOperation { Field.RefKind: RefKind.Ref };
        TypeId stored = IrTyper.OfPlace(_module, _body, source);
        TypeFlags flags = mutable ? TypeFlags.None : TypeFlags.Const;
        OperandId address = Emit(_builder.Pointer(stored, flags), _f.Addr(source, mutable), span);
        TypeId viewed = ViewOf(assignment.Value, source);
        _f.Assign(target, _f.Use(viewed == stored ? address : Reconciled(address, _builder.Pointer(viewed, flags), span)), span);
        return _f.Copy(target);
    }

    private OperandId Zero(TypeId type, SourceSpan span) => _f.Const(ZeroConstant(type));

    private ConstId ZeroConstant(TypeId type) => frontend.ZeroConstant(type);
}
