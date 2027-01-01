using System.Globalization;
using CDelta.Ir;
using CDelta.Projection;

namespace CDelta.Projection.Zig;

internal sealed partial class ZigEmitter
{
    private const string CallbackContextField = "context";
    private const string CallbackFunctionField = "function";
    private const string InvokeName = "invoke";

    private Dictionary<(string Key, int Index), string>? _callbackNames;

    private static bool TakesCallbackType(ParamShape item) =>
        item.Scope != CallbackScope.Copied && item.TypedTableCallbackParams == 0
        && item.CallbackParams!.TrueForAll(parameter => parameter.Role != CallbackParamRole.TypedTable && !IsTableSequence(parameter));

    private string CallbackType(FunctionShape shape, ParamShape item)
    {
        _callbackNames ??= NameCallbackTypes();
        return _callbackNames[(shape.Key, item.Index)];
    }

    private Dictionary<(string Key, int Index), string> NameCallbackTypes()
    {
        var callbacks = _analysis.Tables.Concat(_analysis.ContextTables)
            .SelectMany(table => table.Slots)
            .SelectMany(slot => slot.Shape.Params.Where(item => item.Role == ParamRole.Callback && TakesCallbackType(item)).Select(item => (slot.Shape, Item: item)))
            .Select(callback => (callback.Shape, callback.Item, Body: CallbackDefinition(callback.Item)))
            .ToList();
        var names = new Dictionary<(string Key, int Index), string>();
        var declared = new HashSet<string>(StringComparer.Ordinal);
        HashSet<string> unalike = [.. callbacks.Where(callback => SharesTypedefName(callback.Item))
            .GroupBy(callback => callback.Item.Typedef, StringComparer.Ordinal)
            .Where(group => group.Select(callback => string.Join('\n', callback.Body)).Distinct(StringComparer.Ordinal).Count() > 1)
            .Select(group => group.Key)];
        foreach ((FunctionShape shape, ParamShape item, List<string> body) in callbacks.OrderBy(callback => callback.Shape.Key, StringComparer.Ordinal).ThenBy(callback => callback.Item.Index))
        {
            bool typedef = SharesTypedefName(item) && !unalike.Contains(item.Typedef);
            string name = ZigNames.Of(typedef ? _analysis.TypeName(item.Typedef) : _analysis.CallbackOwner(shape) + ProjectionAnalysis.Capitalized(_analysis.ParameterName(shape.Key, item.Name, item.Index)));
            names[(shape.Key, item.Index)] = name;
            if (declared.Add(name))
            {
                _topNames.Add(ZigNames.Bare(name));
                _types.Add((name, Block(["pub const " + name + " = struct {", .. body.Select(line => line.Replace("@This()", name, StringComparison.Ordinal)), "};"], 0)));
            }
        }

        return names;
    }

    private static bool SharesTypedefName(ParamShape item) => item.Typedef.Length > 0 && !item.Annotated;

    private List<string> CallbackDefinition(ParamShape item)
    {
        SigNode sig = _module.Sigs[Node(item.Type).A];
        int[] encoded = _module.TypeLists[sig.Params.Index];
        TypeId returned = sig.Return;
        bool voidReturn = Node(returned).Kind is TypeKind.Void or TypeKind.NoReturn;
        var scope = new HashSet<string>(StringComparer.Ordinal) { SelfName };
        var raw = new List<string>();
        var visible = new List<string> { SelfName + ": @This()" };
        string[] arguments = new string[encoded.Length];
        for (int i = 0; i < encoded.Length; i++)
        {
            TypeId type = SigParam.Decode(encoded[i]).Type;
            CallbackParamShape role = item.CallbackParams![i];
            raw.Add(_raw.SpellParameter(type, RawPrefix));
            if (i == item.ContextIndex)
            {
                arguments[i] = "@ptrCast(" + SelfName + "." + CallbackContextField + ")";
                continue;
            }

            if (role.Role == CallbackParamRole.Count)
            {
                continue;
            }

            string name = Unique(_analysis.CallbackParameterName(role, i), scope);
            (string declared, string passed) = InvokedParameter(type, role, name);
            visible.Add(name + ": " + declared);
            arguments[i] = passed;
            if (role.Role is CallbackParamRole.Sequence or CallbackParamRole.TextSpan)
            {
                TypeId counter = SigParam.Decode(encoded[role.Count]).Type;
                arguments[role.Count] = Node(counter).Kind == TypeKind.Ptr ? "@constCast(&" + name + ".len)" : "@intCast(" + name + ".len)";
            }
        }

        string call = SelfName + "." + CallbackFunctionField + "(" + string.Join(", ", arguments) + ")";
        bool stops = item.Stop.Length > 0;
        string result = stops ? "bool" : voidReturn ? "void" : Projected(returned);
        string body;
        if (stops)
        {
            bool whenZero = item.Stop == StopWhenZero;
            body = Node(returned).Kind == TypeKind.Bool
                ? "return " + (whenZero ? string.Empty : "!") + call + ";"
                : "return " + call + (whenZero ? " != 0;" : " == 0;");
        }
        else if (voidReturn)
        {
            body = call + ";";
        }
        else
        {
            string enumeration = ProjectedEnumOf(returned);
            body = enumeration.Length > 0
                ? "return " + FromRawScalar(call, returned, enumeration) + ";"
                : IsStructType(returned) ? "const cd_result = " + call + "; return @as(*const " + Projected(returned) + ", @ptrCast(&cd_result)).*;"
                : "return " + call + ";";
        }

        List<string> invoke = Function("pub fn " + InvokeName + "(" + string.Join(", ", visible) + ") " + result, [body]);
        return
        [
            Indent + CallbackContextField + ": ?*anyopaque,",
            Indent + CallbackFunctionField + ": *const fn (" + string.Join(", ", raw) + ") callconv(.c) " + Raw(returned) + ",",
            string.Empty,
            .. invoke.Select(line => line.Length == 0 ? line : Indent + line),
        ];
    }

    private (string Declared, string Passed) InvokedParameter(TypeId type, CallbackParamShape role, string name)
    {
        string optional = role.Optional ? "?" : string.Empty;
        switch (role.Role)
        {
            case CallbackParamRole.Text:
                return (optional + "[:0]const u8", role.Optional ? "if (" + name + ") |cd_v| @ptrCast(cd_v.ptr) else null" : "@ptrCast(" + name + ".ptr)");
            case CallbackParamRole.TextSpan:
                return ("[]const ?[*:0]const u8", "@ptrCast(@constCast(" + name + ".ptr))");
            case CallbackParamRole.StructRef:
                return ((role.ConstPointee ? "*const " : "*") + Projected(PointeeOf(type)), "@ptrCast(" + name + ")");
            case CallbackParamRole.Sequence:
                return ((role.ConstPointee ? "[]const " : "[]") + ElementOf(type), "@ptrCast(" + name + ".ptr)");
            case CallbackParamRole.Out:
                TypeId pointee = PointeeOf(type);
                string written = role.Owner >= 0 ? OwnerName(role.Owner)
                    : role.Table >= 0 ? ZigNames.Of(_analysis.Tables[role.Table].Name)
                    : role.Pointer ? optional + StructPointer(pointee)
                    : Projected(pointee);
                return (optional + "*" + written, "@ptrCast(" + name + ")");
            case CallbackParamRole.Handle:
                string handle = OwnerName(role.Owner);
                return (optional + handle, role.Optional ? "if (" + name + ") |cd_h| cd_h." + HandleName + " else null" : name + "." + HandleName);
            case CallbackParamRole.Table:
                TableShape passed = _analysis.Tables[role.Table];
                string held = passed.Form == TableForm.Context ? VtableName : PointerName;
                return (optional + ZigNames.Of(passed.Name), role.Optional
                    ? "if (" + name + ") |cd_t| @ptrCast(@alignCast(cd_t." + held + ")) else null"
                    : "@ptrCast(@alignCast(" + name + "." + held + "))");
            case CallbackParamRole.Typed:
                return (optional + (role.ConstPointee ? "*const u8" : "*u8"), "@ptrCast(" + name + ")");
            default:
                string enumeration = ProjectedEnumOf(type);
                if (enumeration.Length > 0)
                {
                    return (Projected(type), ToRawScalar(name, type, enumeration, _flagsEnums.Contains(enumeration)));
                }

                return (Projected(type), IsStructType(type) ? "@as(*const " + Raw(type) + ", @ptrCast(&" + name + ")).*" : name);
        }
    }

    private void PassedCallback(FunctionShape shape, ParamShape item, string name, Draft draft)
    {
        bool replaced = item.Scope == CallbackScope.Replaced;
        draft.Parameters.Add((item.Index, 1, name + ": " + (replaced ? "?" : string.Empty) + CallbackType(shape, item)));
        draft.Arguments.Add(replaced
            ? "if (" + name + ") |cd_cb| @ptrCast(cd_cb." + CallbackFunctionField + ") else null"
            : "@ptrCast(" + name + "." + CallbackFunctionField + ")");
    }

    private void PassedContext(FunctionShape shape, ParamShape item, Dictionary<int, string> names, Draft draft)
    {
        List<ParamShape> sharing = [.. shape.Params.Where(callback => callback.Role == ParamRole.Callback && callback.Context == item.Index)];
        string first = names[sharing[0].Index];
        bool replaced = sharing[0].Scope == CallbackScope.Replaced;
        draft.Before.AddRange(sharing.Skip(1).Select(other => "std.debug.assert(" + first + "." + CallbackContextField + " == " + names[other.Index] + "." + CallbackContextField + ");"));
        draft.Arguments.Add(replaced
            ? "if (" + first + ") |cd_cb| cd_cb." + CallbackContextField + " else null"
            : "@ptrCast(" + first + "." + CallbackContextField + ")");
    }

    private string ImplementedCallback(FunctionShape shape, ParamShape item, string function, string context)
    {
        string made = CallbackType(shape, item) + "{ ." + CallbackContextField + " = @ptrCast(" + context + "), ." + CallbackFunctionField + " = @ptrCast(" + function + ".?) }";
        return item.Scope == CallbackScope.Replaced ? "if (" + function + " == null) null else " + made : made;
    }
}
