using System.Text;
using CDelta.Ir;

namespace CDelta.Core;

internal static class TestEntryPointPass
{
    private const string ExternPrefix = "synthetic:test.";
    private const string CLibrary = "c";
    private const string ListOption = "--list";
    private const string RunOption = "--run";
    private const string PassedPrefix = "ok ";
    private const string FailedPrefix = "fail ";
    private const string SummaryFormat = "%d passed, %d failed\n";
    private const int ListArguments = 2;
    private const int RunArguments = 3;
    private const int OptionPosition = 1;
    private const int NamePosition = 2;
    private const int Passed = 0;
    private const int Failed = 1;
    private const int Invalid = 2;

    public static void Run(Module module)
    {
        List<FunctionId> tests = [.. Enumerable.Range(0, module.Functions.Count)
            .Select(index => new FunctionId(index))
            .Where(id => RootsPass.HasAttribute(module, module.Functions[id.Index], RootsPass.TestAttribute))];
        tests.Sort((a, b) => string.CompareOrdinal(module.Text(module.Functions[a.Index].Name), module.Text(module.Functions[b.Index].Name)));
        new Emitter(module).Emit(tests);
    }

    private sealed class Emitter
    {
        private readonly Module _module;
        private readonly ModuleBuilder _builder;
        private readonly Body _body = new();
        private readonly FunctionBuilder _f;
        private readonly TypeId _int;
        private readonly TypeId _bool;
        private readonly TypeId _text;
        private readonly TypeId _arguments;
        private readonly TypeId _stream;

        public Emitter(Module module)
        {
            _module = module;
            _builder = new ModuleBuilder(module);
            _f = new FunctionBuilder(module, _body);
            _int = _builder.Primitive(TypeKind.CInt);
            _bool = _builder.Primitive(TypeKind.Bool);
            _text = _builder.Pointer(_builder.Primitive(TypeKind.CChar), TypeFlags.Nullable | TypeFlags.Many | TypeFlags.Const);
            _arguments = _builder.Pointer(
                _builder.Pointer(_builder.Primitive(TypeKind.CChar), TypeFlags.Nullable | TypeFlags.Many),
                TypeFlags.Nullable | TypeFlags.Many);
            _stream = _builder.Pointer(_builder.Primitive(TypeKind.Void), TypeFlags.Nullable | TypeFlags.Many);
        }

        public void Emit(List<FunctionId> tests)
        {
            FunctionId main = _builder.DeclareFunction(
                EntryPointPass.MainKey,
                EntryPointPass.MainName,
                SourceSpan.None,
                Origin.Synthetic,
                [new ParamDecl(_module.Intern("argc"), _int, ParamMode.Value), new ParamDecl(_module.Intern("argv"), _arguments, ParamMode.Value)],
                false,
                _int,
                CallConv.Default,
                LinkageKind.Export,
                EntryPointPass.MainName,
                []);
            LocalId count = _f.NewLocal("argc", _int, LocalKind.Param, SourceSpan.None);
            LocalId values = _f.NewLocal("argv", _arguments, LocalKind.Param, SourceSpan.None);
            _f.SetBlock(_f.NewBlock());

            BlockId all = _f.NewBlock();
            BlockId chosen = _f.NewBlock();
            Branch(Compare(BinOp.Lt, Copy(count), Number(ListArguments)), all, chosen);

            _f.SetBlock(chosen);
            BlockId list = _f.NewBlock();
            BlockId notList = _f.NewBlock();
            Branch(Compare(BinOp.Eq, Copy(count), Number(ListArguments)), list, notList);

            _f.SetBlock(list);
            BlockId listed = _f.NewBlock();
            BlockId invalid = _f.NewBlock();
            Branch(Matches(Argument(values, OptionPosition), Literal(ListOption)), listed, invalid);
            _f.SetBlock(listed);
            foreach (FunctionId test in tests)
            {
                Print(NameOf(test));
            }

            Exit(Passed);

            _f.SetBlock(notList);
            BlockId three = _f.NewBlock();
            Branch(Compare(BinOp.Eq, Copy(count), Number(RunArguments)), three, invalid);
            _f.SetBlock(three);
            BlockId run = _f.NewBlock();
            Branch(Matches(Argument(values, OptionPosition), Literal(RunOption)), run, invalid);
            _f.SetBlock(run);
            OperandId wanted = Argument(values, NamePosition);
            foreach (FunctionId test in tests)
            {
                BlockId selected = _f.NewBlock();
                BlockId next = _f.NewBlock();
                Branch(Matches(wanted, Literal(NameOf(test))), selected, next);
                _f.SetBlock(selected);
                RunOne(test);
                _f.SetBlock(next);
            }

            Exit(Invalid);
            _f.SetBlock(invalid);
            Exit(Invalid);

            _f.SetBlock(all);
            RunAll(tests);
            _builder.SetBody(main, _body);
        }

        private void RunOne(FunctionId test)
        {
            LocalId? result = Call(test);
            if (result is not { } value)
            {
                Exit(Passed);
                return;
            }

            BlockId passed = _f.NewBlock();
            BlockId failed = _f.NewBlock();
            Branch(Succeeded(value), passed, failed);
            _f.SetBlock(passed);
            Exit(Passed);
            _f.SetBlock(failed);
            Flush();
            Report(value);
            Exit(Failed);
        }

        private void RunAll(List<FunctionId> tests)
        {
            LocalId passed = Temp(_int);
            LocalId failed = Temp(_int);
            _f.Assign(_f.LocalPlace(passed), _f.Use(Number(0)), SourceSpan.None);
            _f.Assign(_f.LocalPlace(failed), _f.Use(Number(0)), SourceSpan.None);
            foreach (FunctionId test in tests)
            {
                LocalId? result = Call(test);
                if (result is not { } value)
                {
                    Print(PassedPrefix + NameOf(test));
                    Increment(passed);
                    continue;
                }

                BlockId good = _f.NewBlock();
                BlockId bad = _f.NewBlock();
                BlockId done = _f.NewBlock();
                Branch(Succeeded(value), good, bad);
                _f.SetBlock(good);
                Print(PassedPrefix + NameOf(test));
                Increment(passed);
                _f.Goto(done, SourceSpan.None);
                _f.SetBlock(bad);
                Print(FailedPrefix + NameOf(test));
                Report(value);
                Increment(failed);
                _f.Goto(done, SourceSpan.None);
                _f.SetBlock(done);
            }

            FunctionId format = External("printf", [_text], true, _int);
            Discard(format, [Passing(format, 0, Literal(SummaryFormat)), Copy(passed), Copy(failed)]);
            BlockId none = _f.NewBlock();
            BlockId some = _f.NewBlock();
            Branch(Compare(BinOp.Eq, Copy(failed), Number(0)), none, some);
            _f.SetBlock(none);
            Exit(Passed);
            _f.SetBlock(some);
            Exit(Failed);
        }

        private LocalId? Call(FunctionId test)
        {
            TypeId result = _module.Functions[test.Index].Return;
            RvalueId call = _f.CallDirect(test, []);
            if (_module.Types[result.Index].Kind != TypeKind.Result)
            {
                _f.CallStatement(call, SourceSpan.None);
                return null;
            }

            LocalId value = Temp(result);
            _f.Assign(_f.LocalPlace(value), call, SourceSpan.None);
            return value;
        }

        private OperandId Succeeded(LocalId result) => Compute(_bool, _f.HasPayload(_f.LocalPlace(result)));

        private void Report(LocalId result) => EntryPointPass.EmitReport(_module, _builder, _f, result, _body.Locals[result.Index].Type);

        private string NameOf(FunctionId test) => _module.Text(_module.Functions[test.Index].Name);

        private void Print(string line)
        {
            FunctionId print = External("puts", [_text], false, _int);
            Discard(print, [Passing(print, 0, Literal(line))]);
            Flush();
        }

        private void Flush()
        {
            FunctionId flush = External("fflush", [_stream], false, _int);
            Discard(flush, [_f.Const(_builder.NullConstant(_module.Params[_module.Functions[flush.Index].Params.Start].Type))]);
        }

        private OperandId Matches(OperandId left, OperandId right)
        {
            FunctionId compare = External("strcmp", [_text, _text], false, _int);
            LocalId difference = Temp(_module.Functions[compare.Index].Return);
            _f.Assign(_f.LocalPlace(difference), _f.CallDirect(compare, [Passing(compare, 0, left), Passing(compare, 1, right)]), SourceSpan.None);
            return Compare(BinOp.Eq, Copy(difference), _f.Const(_builder.IntConstant(_body.Locals[difference.Index].Type, 0)));
        }

        private OperandId Argument(LocalId values, int position)
        {
            OperandId offset = _f.Const(_builder.IntConstant(_builder.Primitive(TypeKind.ISize), position));
            LocalId slot = Temp(_arguments);
            _f.Assign(_f.LocalPlace(slot), _f.Binop(BinOp.Add, ArithMode.Wrap, Copy(values), offset), SourceSpan.None);
            var element = new TypeId(_module.Types[_arguments.Index].A);
            OperandId raw = Compute(element, _f.Use(_f.Copy(_f.DerefPlace(slot))));
            return Compute(_text, _f.Cast(CastKind.PtrPtr, ArithMode.Default, raw, _text));
        }

        private OperandId Passing(FunctionId function, int parameter, OperandId value)
        {
            TypeId expected = _module.Params[_module.Functions[function.Index].Params.Start + parameter].Type;
            return IrTyper.OfOperand(_module, _body, value) == expected
                ? value
                : Compute(expected, _f.Cast(CastKind.PtrPtr, ArithMode.Default, value, expected));
        }

        private FunctionId External(string name, IReadOnlyList<TypeId> parameters, bool variadic, TypeId result)
        {
            for (int i = 0; i < _module.Functions.Count; i++)
            {
                FunctionDecl declared = _module.Functions[i];
                if (declared.Linkage == LinkageKind.Extern && !declared.Origin.CName.IsNone && _module.Text(declared.Origin.CName) == name)
                {
                    return new FunctionId(i);
                }
            }

            var origin = Origin.FromLibrary(_module.Intern(CLibrary), _module.Intern(name));
            List<ParamDecl> declarations = [.. parameters.Select((type, i) => new ParamDecl(_module.Intern("a" + i), type, ParamMode.Value))];
            return _builder.DeclareFunction(ExternPrefix + name, name, SourceSpan.None, origin, declarations, variadic, result, CallConv.Default, LinkageKind.Extern, name, []);
        }

        private void Discard(FunctionId function, IReadOnlyList<OperandId> arguments)
        {
            LocalId ignored = Temp(_module.Functions[function.Index].Return);
            _f.Assign(_f.LocalPlace(ignored), _f.CallDirect(function, arguments), SourceSpan.None);
        }

        private OperandId Literal(string text) => _f.Const(_builder.BytesConstant(_text, Encoding.UTF8.GetBytes(text)));

        private OperandId Number(int value) => _f.Const(_builder.IntConstant(_int, value));

        private OperandId Copy(LocalId local) => _f.Copy(_f.LocalPlace(local));

        private LocalId Temp(TypeId type) => _f.NewLocal(null, type, LocalKind.Temp, SourceSpan.None);

        private OperandId Compute(TypeId type, RvalueId rvalue)
        {
            LocalId local = Temp(type);
            _f.Assign(_f.LocalPlace(local), rvalue, SourceSpan.None);
            return Copy(local);
        }

        private OperandId Compare(BinOp op, OperandId left, OperandId right) => Compute(_bool, _f.Binop(op, ArithMode.Default, left, right));

        private void Increment(LocalId counter) =>
            _f.Assign(_f.LocalPlace(counter), _f.Binop(BinOp.Add, ArithMode.Wrap, Copy(counter), Number(1)), SourceSpan.None);

        private void Branch(OperandId condition, BlockId then, BlockId otherwise) => _f.Branch(condition, then, otherwise, SourceSpan.None);

        private void Exit(int status) => _f.Return(Number(status), SourceSpan.None);
    }
}
