using CDelta.Ir;
using Microsoft.CodeAnalysis.Operations;

namespace CDelta.Frontend.CSharp;

internal sealed partial class BodyLowerer
{
    private bool LowerHookCall(IInvocationOperation invocation, SourceSpan span, out OperandId? result)
    {
        result = null;
        if (invocation.TargetMethod is not { ContainingType: { ContainingType: null, ContainingNamespace.Name: "CDelta" } owner } target)
        {
            return false;
        }

        string? intrinsic = (owner.Name, target.Name) switch
        {
            ("Compilation", "References") => IrTyper.CompilationReferencesIntrinsic,
            ("SourceOutput", "Add") => IrTyper.HookAddIntrinsic,
            ("DiagnosticOutput", "Report") => IrTyper.HookReportIntrinsic,
            ("InputInfo", "At") => IrTyper.InputAtIntrinsic,
            _ => null,
        };
        if (intrinsic is null)
        {
            return false;
        }

        List<OperandId> arguments = [.. invocation.Arguments.OrderBy(argument => argument.Parameter!.Ordinal).Select(argument => LowerValue(argument.Value))];
        if (intrinsic == IrTyper.InputAtIntrinsic)
        {
            arguments.Insert(0, LowerValue(invocation.Instance!));
        }

        if (intrinsic is IrTyper.CompilationReferencesIntrinsic or IrTyper.InputAtIntrinsic)
        {
            result = Emit(frontend.Types.Map(target.ReturnType, invocation.Syntax.GetLocation()), _f.Intrinsic(intrinsic, [.. arguments]), span);
        }
        else
        {
            _f.IntrinsicStatement(_f.Intrinsic(intrinsic, [.. arguments]), span);
        }

        return true;
    }
}
