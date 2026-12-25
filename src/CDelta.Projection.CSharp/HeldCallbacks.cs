using CDelta.Ir;

namespace CDelta.Projection.CSharp;

internal static class HeldCallbacks
{
    public static IEnumerable<ParamShape> Of(FunctionShape shape) =>
        shape.Params.Where(item => item.Role == ParamRole.Callback && item.Held && !item.Once);

    public static bool OnSlot(FunctionShape shape) =>
        Of(shape).Take(2).ToList() is [{ KeptRelease: null }];

    public static bool CanFree(ProjectionAnalysis analysis, FunctionShape shape)
    {
        Module module = analysis.Module;
        foreach (ParamShape item in Of(shape))
        {
            if (item.KeptRelease is null ? OwnerOf(analysis, shape) is null : !IsKey(module, shape.Params[item.KeptKey]))
            {
                return false;
            }
        }

        return true;
    }

    public static ParamShape? OwnerOf(ProjectionAnalysis analysis, FunctionShape shape)
    {
        bool Ends(int owner) => !analysis.Owners[owner].IsHandle;

        foreach (ParamShape item in shape.Params)
        {
            if (item.Role == ParamRole.Receiver && Ends(shape.Receiver))
            {
                return item;
            }
        }

        if (shape.Return == ReturnRole.Owned && Ends(shape.ReturnOwner))
        {
            return new ParamShape { Index = ParamShape.None, Role = ParamRole.Plain, Owner = shape.ReturnOwner };
        }

        List<ParamShape> written = [.. shape.Params.Where(item => item.Role == ParamRole.Out && item.Owner >= 0 && Ends(item.Owner))];
        return written.Count == 1 ? written[0] : null;
    }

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
