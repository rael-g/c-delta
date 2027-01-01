using CDelta.Ir;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;
using TypeKind = CDelta.Ir.TypeKind;

namespace CDelta.Frontend.CSharp;

internal sealed partial class BodyLowerer
{
    private const string CallbackCellsName = "Std.CallbackCells";
    private const string BindMethod = "Bind";

    private OperandId WithCFunction(IDelegateCreationOperation creation, OperandId closure, FunctionId function, List<TypeId> arguments, SourceSpan span)
    {
        if (creation.Type is not INamedTypeSymbol delegateType
            || CCallbacks.TrampolineOf(delegateType) is not { } trampoline
            || CompilationOf(creation.Syntax).GetTypeByMetadataName(CallbackCellsName) is not { } cells)
        {
            return closure;
        }

        Location location = creation.Syntax.GetLocation();
        TypeId closureType = OperandType(closure);
        IReadOnlyList<string> enclosing = CSharpFrontend.EnclosingTypeParameterNames(method);
        FunctionId raw = frontend.Closures.CFunction(function, trampoline, enclosing, arguments, location);
        TypeId address = _builder.Pointer(_builder.Primitive(TypeKind.Void), TypeFlags.Nullable | TypeFlags.Many);
        OperandId pointer = Emit(address, _f.Cast(CastKind.PtrPtr, ArithMode.Default, _f.FnRef(raw, [.. enclosing.Select(_builder.ParamType)]), address), span);
        FunctionId bind = frontend.Declare(cells.GetMembers(BindMethod).OfType<IMethodSymbol>().Single());
        return Emit(closureType, _f.CallDirect(bind, [closure, pointer], [closureType]), span);
    }
}
