using System.Globalization;
using CDelta.Ir;

namespace CDelta.Projection.CSharp;

internal sealed partial class DotNetEmitter
{
    private const string FunctionArgument = "cdFunction";
    private const string DataArgument = "cdData";
    private const string AddressLocal = "cdAddress";
    private const string HeldDataLocal = "cdHeld";
    private const string PassedText = "cdText";
    private const string PassedPin = "cdPinned";

    internal static bool CanPassBackCallback(ParamShape item) =>
        item is { Scope: not CallbackScope.Copied, TypedTableCallbackParams: 0 }
        && Enumerable.Range(0, item.CallbackParams!.Count)
            .Where(i => i != item.ContextIndex)
            .Select(i => item.CallbackParams![i])
            .All(role => role.Role is CallbackParamRole.Plain or CallbackParamRole.Count or CallbackParamRole.Text or CallbackParamRole.StructRef
                || role is { Role: CallbackParamRole.Sequence, Table: < 0 });

    private string EmitDotNetOver(FunctionShape shape, ParamShape item)
    {
        string delegateName = EmitDelegateType(shape, item);
        string name = delegateName + OverSuffix;
        if (!_helpers.Add(OverSuffix + ":" + name))
        {
            return name;
        }

        EmitCalls();
        TrampolineShape trampoline = ShapeTrampoline(item);
        SigNode sig = _module.Sigs[_module.Types[item.Type.Index].A];
        int[] encoded = _module.TypeLists[sig.Params.Index];
        string[] arguments = new string[encoded.Length];
        var pins = new List<string>();
        var texts = new List<string>();
        int visible = 0;
        for (int i = 0; i < encoded.Length; i++)
        {
            TypeId type = SigParam.Decode(encoded[i]).Type;
            CallbackParamShape role = item.CallbackParams![i];
            if (i == item.ContextIndex)
            {
                arguments[i] = "(" + Raw(type) + ")" + HeldDataLocal;
                continue;
            }

            if (role.Role == CallbackParamRole.Count)
            {
                continue;
            }

            string declared = trampoline.Visible[visible++];
            string value = declared[(declared.LastIndexOf(' ') + 1)..];
            string number = i.ToString(CultureInfo.InvariantCulture);
            switch (role.Role)
            {
                case CallbackParamRole.Text:
                    texts.Add(value);
                    arguments[i] = "(" + Raw(type) + ")" + PassedText + (texts.Count - 1).ToString(CultureInfo.InvariantCulture);
                    break;
                case CallbackParamRole.StructRef:
                    pins.Add("fixed (" + Mapped(PointeeOf(type)) + "* " + PassedPin + number + " = &" + (role.ConstPointee ? "Unsafe.AsRef(in " + value + ")" : value) + ")");
                    arguments[i] = "(" + Raw(type) + ")" + PassedPin + number;
                    break;
                case CallbackParamRole.Sequence:
                    string element = declared[(declared.IndexOf('<', StringComparison.Ordinal) + 1)..declared.LastIndexOf('>')];
                    pins.Add("fixed (" + element + "* " + PassedPin + number + " = " + value + ")");
                    arguments[i] = "(" + Raw(type) + ")" + PassedPin + number;
                    arguments[role.Count] = ToCount(Raw(SigParam.Decode(encoded[role.Count]).Type), value + ".Length");
                    break;
                default:
                    arguments[i] = IsProjectedEnum(_module.Types[type.Index]) ? "(" + Raw(type) + ")" + value
                        : IsMappedValue(type) ? ToRaw(type, value) : value;
                    break;
            }
        }

        string member = Indent + Indent;
        string body = member + Indent;
        string inside = body + Indent;
        TypeId returned = sig.Return;
        bool voidReturn = _module.Types[returned.Index].Kind is TypeKind.Void or TypeKind.NoReturn;
        string call = "((" + Raw(item.Type) + ")" + AddressLocal + ")(" + string.Join(", ", arguments) + ")";
        string result = voidReturn ? string.Empty
            : item.Stop.Length > 0 ? (Raw(returned) == "bool" ? "!" + ResultLocal : ResultLocal + " == 0")
            : IsProjectedEnum(_module.Types[returned.Index]) ? "(" + Projected(returned) + ")" + ResultLocal
            : IsMappedValue(returned) ? ToMapped(returned, ResultLocal)
            : ResultLocal;
        List<string> invoke = [CallsName + ".Enter();"];
        invoke.Add((voidReturn ? string.Empty : Raw(returned) + " " + ResultLocal + " = ") + call + ";");
        invoke.Add(CallsName + ".Leave();");
        invoke.Add(CallsName + ".Rethrow();");
        if (!voidReturn)
        {
            invoke.Add("return " + result + ";");
        }

        List<string> block = invoke;
        foreach (string pin in Enumerable.Reverse(pins))
        {
            block = [pin, "{", .. block.Select(line => Indent + line), "}"];
        }

        if (texts.Count > 0)
        {
            block =
            [
                .. texts.Select((text, index) => "nint " + PassedText + index.ToString(CultureInfo.InvariantCulture) + " = Marshal.StringToCoTaskMemUTF8(" + text + ");"),
                "try",
                "{",
                .. block.Select(line => Indent + line),
                "}",
                "finally",
                "{",
                .. texts.Select((_, index) => Indent + "Marshal.FreeCoTaskMem(" + PassedText + index.ToString(CultureInfo.InvariantCulture) + ");"),
                "}",
            ];
        }

        List<string> lines =
        [
            member + "internal static " + delegateName + "? " + name + "(" + Raw(item.Type) + " " + FunctionArgument + ", void* " + DataArgument + ")",
            member + "{",
            body + "if (" + FunctionArgument + " == null)",
            body + "{",
            body + Indent + "return null;",
            body + "}",
            string.Empty,
            body + "nint " + AddressLocal + "Value = (nint)" + FunctionArgument + ";",
            body + "nint " + HeldDataLocal + "Value = (nint)" + DataArgument + ";",
            body + "return (" + string.Join(", ", trampoline.Visible) + ") =>",
            body + "{",
            inside + Raw(item.Type) + " " + AddressLocal + " = (" + Raw(item.Type) + ")" + AddressLocal + "Value;",
            inside + "void* " + HeldDataLocal + " = (void*)" + HeldDataLocal + "Value;",
            .. block.Select(line => inside + line),
            body + "};",
            member + "}",
        ];
        _apiMembers.Add((shape.Key, string.Join("\n", lines), string.Empty));
        return name;
    }
}
