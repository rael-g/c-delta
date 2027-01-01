using CDelta.Ir;

namespace CDelta.Projection.CSharp;

internal static class HeldCallbacks
{
    public static IEnumerable<ParamShape> Of(FunctionShape shape) =>
        shape.Params.Where(item => item.Role == ParamRole.Callback && item.Scope is CallbackScope.Owner or CallbackScope.Kept);

    public static bool OnSlot(FunctionShape shape) =>
        Of(shape).Take(2).ToList() is [{ KeptRelease: null }];

    public static bool CanFree(ProjectionAnalysis analysis, FunctionShape shape) =>
        Of(shape).All(item => item.KeptRelease is null ? item.Holder != ParamShape.None : IsKey(analysis.Module, shape.Params[item.KeptKey]));

    public static ParamShape HolderOf(FunctionShape shape, ParamShape item) =>
        item.Holder == ParamShape.Returned
            ? new ParamShape { Index = ParamShape.None, Role = ParamRole.Plain, Owner = shape.ReturnOwner }
            : shape.Params[item.Holder];

    public static bool IsKey(Module module, ParamShape item) => item.Role switch
    {
        ParamRole.Receiver => true,
        ParamRole.Out => item.Owner >= 0 || IsScalar(module, module.Types[module.Types[item.Type.Index].A].Kind),
        ParamRole.Plain => item.Owner >= 0 ? !item.Optional : IsScalar(module, module.Types[item.Type.Index].Kind),
        _ => false,
    };

    private static bool IsScalar(Module module, TypeKind kind) =>
        kind is not (TypeKind.Struct or TypeKind.Array or TypeKind.Fn or TypeKind.F32 or TypeKind.F64 or TypeKind.Void);
}
