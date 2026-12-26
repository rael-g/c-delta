using System.Numerics;
using CDelta.Diagnostics;
using CDelta.Ir;

namespace CDelta.Core.Comptime;

internal sealed partial class Interpreter
{
    public const int DefaultQuota = 1_000_000;

    private const string QuotaExceeded = "the comptime branch quota was exceeded";
    private const string Unreachable = "reached unreachable code";
    private const string ExternCall = "comptime code cannot call an extern function";
    private const string MissingBody = "the function has no body to run at comptime";

    private readonly Module _module;
    private readonly Target _target;
    private readonly TypeLayouts _layouts;
    private readonly IComptimeHost _host;
    private readonly Memory _memory;
    private readonly Dictionary<int, Body> _checked = [];
    private readonly Dictionary<int, Allocation> _globals = [];
    private readonly Dictionary<int, Pointer> _byteConstants = [];
    private readonly Dictionary<int, Value> _scalarConstants = [];
    private int[] _sizes = [];
    private readonly Dictionary<string, int> _errorCodes = [];
    private readonly List<string> _errorNames = [];
    private readonly BuildFacts? _facts;
    private SafetyOverride _safety;
    private long _used;
    private long _limit;

    public Interpreter(Module module, Target target, TypeLayouts layouts, IComptimeHost host, int quota, BuildFacts? facts = null)
    {
        _facts = facts;
        _module = module;
        _target = target;
        _layouts = layouts;
        _host = host;
        _memory = new Memory(target.PointerSize);
        _limit = quota;
    }

    public Memory Memory => _memory;

    public Value Call(FunctionId function, IReadOnlyList<Value> arguments, SourceSpan site)
    {
        Charge(site);
        FunctionDecl declaration = _module.Functions[function.Index];
        _limit = Math.Max(_limit, IrTypes.ComptimeQuotaOf(_module, declaration) ?? 0);
        if (declaration.Linkage is LinkageKind.Extern or LinkageKind.CMacro)
        {
            throw new ComptimeError(DiagnosticCode.CD4001, ExternCall, site);
        }

        Body body = CheckedBody(function) ?? throw new ComptimeError(DiagnosticCode.CD4010, MissingBody, site);
        var frame = new Allocation[body.Locals.Count];
        int parameter = 0;
        for (int i = 0; i < frame.Length; i++)
        {
            frame[i] = _memory.Allocate(SizeOf(body.Locals[i].Type), AllocationKind.Frame);
            if (body.Locals[i].Kind == LocalKind.Param && parameter < arguments.Count)
            {
                _memory.Write(new Pointer(frame[i].Id, 0), arguments[parameter++], site);
            }
        }

        SafetyOverride caller = _safety;
        _safety = declaration.Safety;
        try
        {
            return Execute(body, frame);
        }
        catch (ComptimeError error) when (Hook is not null && Chain(error, site))
        {
            throw;
        }
        catch (ComptimeError error) when (error.Code == DiagnosticCode.CD4004 && IrTypes.ReportsCompileErrorsAtCaller(_module, declaration))
        {
            throw new ComptimeError(error.Code, error.Message, site) { Origin = error.Origin ?? error.Span, Target = error.Target };
        }
        finally
        {
            _safety = caller;
            foreach (Allocation local in frame)
            {
                _memory.Release(local);
            }
        }
    }

    private static bool Chain(ComptimeError error, SourceSpan site)
    {
        error.Chain.Add(site);
        return false;
    }

    public Value Pure(Body body, RvalueId rvalue, SafetyOverride safety, SourceSpan span) => Evaluate(body, [], rvalue, safety, span);

    public Value Evaluate(Body body, Allocation[] frame, RvalueId rvalue, SafetyOverride safety, SourceSpan span)
    {
        _safety = safety;
        return Rvalue(body, frame, rvalue, span);
    }

    public Value Read(Body body, Allocation[] frame, OperandId operand, SourceSpan span) => Operand(body, frame, operand, span);

    public Pointer Locate(Body body, Allocation[] frame, PlaceId place, SourceSpan span) => Place(body, frame, place, span).Address;

    public bool Holds(Value value, SourceSpan span) => Truth(value, span);

    public int CaseTarget(Body body, Allocation[] frame, Terminator terminator) => SwitchTarget(body, frame, terminator);

    public Allocation Slot(TypeId type) => _memory.Allocate(SizeOf(type), AllocationKind.Frame);

    public bool TryError(string name, out int code)
    {
        if (!_errorCodes.TryGetValue(name, out code))
        {
            _errorNames.Add(name);
            code = _errorNames.Count;
            _errorCodes.Add(name, code);
        }

        return true;
    }

    public string ErrorName(int code) => _errorNames[code - 1];

    private void Charge(SourceSpan site)
    {
        if (++_used > _limit)
        {
            throw new ComptimeError(DiagnosticCode.CD4002, QuotaExceeded, site);
        }
    }

    private Body? CheckedBody(FunctionId function)
    {
        if (_checked.TryGetValue(function.Index, out Body? existing))
        {
            return existing;
        }

        Body? source = _host.BodyOf(function);
        if (source is null)
        {
            return null;
        }

        Body clone = CloneBody(source);
        new FunctionSafety(_module, clone, _target, true, _module.Functions[function.Index]).Run();
        _checked.Add(function.Index, clone);
        return clone;
    }

    private static Body CloneBody(Body source)
    {
        var clone = new Body();
        clone.Locals.AddRange(source.Locals);
        foreach (Block block in source.Blocks)
        {
            clone.Blocks.Add(new Block(new List<StatementId>(block.Statements), block.Terminator));
        }

        clone.Statements.AddRange(source.Statements);
        clone.Places.AddRange(source.Places);
        clone.Projections.AddRange(source.Projections);
        clone.Operands.AddRange(source.Operands);
        clone.Rvalues.AddRange(source.Rvalues);
        clone.Args.AddRange(source.Args);
        clone.SwitchCases.AddRange(source.SwitchCases);
        return clone;
    }

    private Value Execute(Body body, Allocation[] frame)
    {
        DecodedBlock[] blocks = Decoded(body);
        int current = 0;
        while (true)
        {
            DecodedBlock decoded = blocks[current];
            Operation?[] steps = decoded.Steps;
            for (int i = 0; i < steps.Length; i++)
            {
                if (steps[i] is not { } fast || !fast(frame))
                {
                    ExecuteStatement(body, frame, decoded.Sources[i]);
                }
            }

            Terminator terminator = body.Blocks[current].Terminator ?? throw new ComptimeError(DiagnosticCode.CD4010, MissingBody, SourceSpan.None);
            int next = decoded.Next?.Invoke(frame) ?? NoTarget;
            if (next == NoTarget)
            {
                switch (terminator.Kind)
                {
                    case TermKind.Return:
                        return terminator.Operand.IsNone ? Value.Zero(0) : Operand(body, frame, terminator.Operand, terminator.Span);
                    case TermKind.Goto:
                        next = terminator.Then.Index;
                        break;
                    case TermKind.Branch:
                        next = Truth(Operand(body, frame, terminator.Operand, terminator.Span), terminator.Span) ? terminator.Then.Index : terminator.Else.Index;
                        break;
                    case TermKind.Switch:
                        next = SwitchTarget(body, frame, terminator);
                        break;
                    case TermKind.Unreachable:
                        throw new ComptimeError(DiagnosticCode.CD4007, Unreachable, terminator.Span);
                    default:
                        throw new ComptimeError(DiagnosticCode.CD4007, PanicText(body, frame, terminator), terminator.Span);
                }
            }

            if (next <= current)
            {
                Charge(terminator.Span);
            }

            current = next;
        }
    }

    private int SwitchTarget(Body body, Allocation[] frame, Terminator terminator)
    {
        Value subject = Operand(body, frame, terminator.Operand, terminator.Span);
        TypeId type = IrTyper.OfOperand(_module, body, terminator.Operand);
        BigInteger value = ReadInteger(subject, type, terminator.Span);
        for (int i = 0; i < terminator.Cases.Count; i++)
        {
            SwitchCase item = body.SwitchCases[terminator.Cases.Start + i];
            Value candidate = ConstantValue(item.Value);
            if (ReadInteger(candidate, type, terminator.Span) == value)
            {
                return item.Target.Index;
            }
        }

        return terminator.Else.Index;
    }

    private string PanicText(Body body, Allocation[] frame, Terminator terminator)
    {
        Value message = Operand(body, frame, terminator.Operand, terminator.Span);
        Pointer? start = _memory.Resolve(message, 0, terminator.Span);
        int length = (int)Scalars.Decode(message, _target.PointerSize, SliceLengthSize, true);
        return start is { } pointer ? System.Text.Encoding.UTF8.GetString(_memory.Read(pointer, length, terminator.Span).Bytes) : string.Empty;
    }

    private void ExecuteStatement(Body body, Allocation[] frame, Statement statement)
    {
        switch (statement.Kind)
        {
            case StatementKind.Assign:
                Value assigned = Rvalue(body, frame, statement.Rvalue, statement.Span);
                (Pointer destination, _) = Place(body, frame, statement.Place, statement.Span);
                _memory.Write(destination, assigned, statement.Span);
                break;
            case StatementKind.Call:
            case StatementKind.Intrinsic:
                Rvalue(body, frame, statement.Rvalue, statement.Span);
                break;
            case StatementKind.Check:
                if (!Truth(Operand(body, frame, statement.Operand, statement.Span), statement.Span))
                {
                    throw new ComptimeError(DiagnosticCode.CD4007, _module.Text(statement.Message), statement.Span);
                }

                break;
        }
    }

    private bool Truth(Value value, SourceSpan span)
    {
        RequireDefined(value, span);
        return value.Bytes[0] != 0;
    }

    private static void RequireDefined(Value value, SourceSpan span)
    {
        if (!value.IsFullyDefined())
        {
            throw new ComptimeError(DiagnosticCode.CD4007, "use of an undefined value", span);
        }
    }

    private TypeKind Kind(TypeId type) => _module.Types[type.Index].Kind;

    private int SizeOf(TypeId type)
    {
        if (type.Index >= _sizes.Length)
        {
            Array.Resize(ref _sizes, Math.Max(_module.Types.Count, type.Index + 1));
        }

        int known = _sizes[type.Index];
        if (known != 0)
        {
            return known - 1;
        }

        int size = _layouts.Of(type).Size;
        _sizes[type.Index] = size + 1;
        return size;
    }

    private int AlignOf(TypeId type) => _layouts.Of(type).Alignment;
}
