using CDelta.Ir;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace CDelta.Frontend.CSharp;

internal sealed partial class BodyLowerer
{
    private const string ThreadingNamespace = "System.Threading";
    private const string InterlockedType = "Interlocked";
    private const string VolatileType = "Volatile";

    private static bool IsAtomicMember(IMethodSymbol target) =>
        target.ContainingType is { Name: InterlockedType or VolatileType } type && type.ContainingNamespace.ToDisplayString() == ThreadingNamespace;

    private OperandId? LowerAtomic(IInvocationOperation invocation, IMethodSymbol target, SourceSpan span)
    {
        List<OperandId> operands = LowerArguments(invocation.Arguments, span);
        if (target.Name is "Increment" or "Decrement")
        {
            TypeId counted = frontend.Types.Map(target.ReturnType, invocation.Syntax.GetLocation());
            operands.Add(_f.Const(_builder.IntConstant(counted, 1)));
        }

        string intrinsic = target.Name switch
        {
            "Read" => IrTyper.AtomicLoadIntrinsic,
            "Write" => IrTyper.AtomicStoreIntrinsic,
            "Exchange" => IrTyper.AtomicExchangeIntrinsic,
            "CompareExchange" => IrTyper.AtomicCompareExchangeIntrinsic,
            "Add" or "Increment" => IrTyper.AtomicAddIntrinsic,
            "Decrement" => IrTyper.AtomicSubtractIntrinsic,
            "And" => IrTyper.AtomicAndIntrinsic,
            "Or" => IrTyper.AtomicOrIntrinsic,
            "MemoryBarrier" => IrTyper.AtomicFenceIntrinsic,
            _ => throw new UnsupportedConstructException("the member " + target.Name + " is not supported", invocation.Syntax.GetLocation()),
        };
        if (target.ReturnsVoid)
        {
            _f.IntrinsicStatement(_f.Intrinsic(intrinsic, [.. operands]), span);
            return null;
        }

        return Emit(frontend.Types.Map(target.ReturnType, invocation.Syntax.GetLocation()), _f.Intrinsic(intrinsic, [.. operands]), span);
    }
}
