using CDelta.Core.Comptime;
using CDelta.Diagnostics;
using CDelta.Ir;

namespace CDelta.Core.Tests;

public sealed class ComptimeEvaluatorTests
{
    private const string Header = "module Sample stage instantiated target x86_64-linux-gnu\n\nsource 1 \"Program.cs\" \"Program.cs\"\n\n";

    private sealed class ModuleHost(Module module) : IComptimeHost
    {
        public bool IsConstructed(StructId structure) => false;

        public IReadOnlyList<Reference> References(TypeId type) => [];

        public IReadOnlyList<Reference> References(StructId declaring, int method) => [];

        public IReadOnlyList<ReflectedMethod> MethodsOf(StructId structure) => [];

        public IReadOnlyList<(int Index, ReflectedMethod Method)>? Implementation(TypeId type, TypeId contract) => null;

        public FunctionId Bind(StructId declaring, int method, TypeId delegateType, SourceSpan span) => FunctionId.None;

        public void Unbound(SourceSpan span)
        {
        }

        public IReadOnlyList<TypeId> TypeArgumentsOf(StructId structure) => [];

        public bool Constructs(StructId open, StructId made) => false;

        public Body? BodyOf(FunctionId function) => module.Bodies[function.Index];

        public void EnsureGlobal(GlobalId global)
        {
        }

        public GlobalId EmbeddedFile(string path, SourceSpan span) => GlobalId.None;
    }

    private static (string Result, DiagnosticBag Diagnostics) Evaluate(string functions, string entry = "Sample.Entry")
    {
        IrParseResult parsed = IrParser.Parse(Header + functions, _ => TargetTable.TryGet("x86_64-linux-gnu", out Target found) ? found : null);
        Assert.Null(parsed.Error);
        Module module = parsed.Module!;
        TargetTable.TryGet("x86_64-linux-gnu", out Target target);
        var bag = new DiagnosticBag();
        FunctionId id = module.FunctionsByKey[entry];
        ConstId? result = new ComptimeEvaluator(module, target, new ModuleHost(module), bag).Evaluate(id);
        return (result is { } constant ? IrPrinter.ConstantText(module, constant) : string.Empty, bag);
    }

    [Fact]
    public void AddsTwoConstants()
    {
        (string result, DiagnosticBag bag) = Evaluate("""
            fn Sample.Entry() -> i32 origin source(csharp) @1:1:1 {
              local %0: i32 temp
            bb0:
              %0 = binop add trap const i32 40, const i32 2  @1:1:1
              return copy %0  @1:1:1
            }
            """);

        Assert.False(bag.HasError);
        Assert.Equal("i32 42", result);
    }

    [Fact]
    public void OverflowIsIllegalBehavior()
    {
        (string _, DiagnosticBag bag) = Evaluate("""
            fn Sample.Entry() -> i8 origin source(csharp) @1:1:1 {
              local %0: i8 temp
            bb0:
              %0 = binop add trap const i8 127, const i8 1  @1:1:1
              return copy %0  @1:1:1
            }
            """);

        Assert.Contains(bag.Items, item => item.Code == DiagnosticCode.CD4007);
    }

    [Fact]
    public void LoopsAreCountedAgainstTheQuota()
    {
        (string _, DiagnosticBag bag) = Evaluate("""
            fn Sample.Entry() -> i32 origin source(csharp) @1:1:1 {
            bb0:
              goto bb0  @1:1:1
            }
            """);

        Assert.Contains(bag.Items, item => item.Code == DiagnosticCode.CD4002);
    }

    [Fact]
    public void RecursionRunsThroughCalls()
    {
        (string result, DiagnosticBag bag) = Evaluate("""
            fn Sample.Fib(n: i32) -> i32 origin source(csharp) @1:1:1 {
              local %0 n: i32 param
              local %1: bool temp
              local %2: i32 temp
              local %3: i32 temp
              local %4: i32 temp
              local %5: i32 temp
              local %6: i32 temp
            bb0:
              %1 = binop lt copy %0, const i32 2  @1:1:1
              branch copy %1 ? bb1 : bb2  @1:1:1
            bb1:
              return copy %0  @1:1:1
            bb2:
              %2 = binop sub trap copy %0, const i32 1  @1:1:1
              %3 = call direct Sample.Fib(copy %2)  @1:1:1
              %4 = binop sub trap copy %0, const i32 2  @1:1:1
              %5 = call direct Sample.Fib(copy %4)  @1:1:1
              %6 = binop add trap copy %3, copy %5  @1:1:1
              return copy %6  @1:1:1
            }

            fn Sample.Entry() -> i32 origin source(csharp) @1:1:1 {
              local %0: i32 temp
            bb0:
              %0 = call direct Sample.Fib(const i32 10)  @1:1:1
              return copy %0  @1:1:1
            }
            """);

        Assert.False(bag.HasError);
        Assert.Equal("i32 55", result);
    }

    [Fact]
    public void BuildsAnArrayTable()
    {
        (string result, DiagnosticBag bag) = Evaluate("""
            fn Sample.Entry() -> array<u8, 3> origin source(csharp) @1:1:1 {
              local %0: array<u8, 3> temp
              local %1: u8 temp
            bb0:
              %0 = aggregate array<u8, 3>(const u8 1, const u8 2, const u8 3)  @1:1:1
              %1 = binop add trap copy %0[const i32 1], const u8 5  @1:1:1
              %0[const i32 2] = copy %1  @1:1:1
              return copy %0  @1:1:1
            }
            """);

        Assert.False(bag.HasError);
        Assert.Equal("array<u8, 3> {1, 2, 7}", result);
    }
}
