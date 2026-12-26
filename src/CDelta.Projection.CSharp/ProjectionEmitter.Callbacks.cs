using CDelta.Ir;

namespace CDelta.Projection.CSharp;

internal partial class ProjectionEmitter
{
    protected const string HeldPrefix = "held:";
    protected const string BridgeSuffix = "Bridge";
    protected const string InvokeField = "invoke";
    private const string DirectField = "direct";
    private const string InvokeName = "Invoke";
    private const string EntrySuffix = "Entry";
    private const string SlotsSuffix = "Slots";
    private const string TablesSuffix = "Tables";

    protected string EmitHeldCallback(FunctionShape shape, ParamShape item)
    {
        string name = CallbackName(shape, item);
        if (!_helpers.Add(HeldPrefix + name))
        {
            return name;
        }

        CallbackSignature signature = SignatureOf(item);
        EmitBits();
        EmitHeldInterface(name, signature);
        EmitHeldEntry(name, signature);
        EmitHeldBridge(name, signature);
        EmitHeldSlots(name, item, signature);
        EmitHeldTables(name);
        return name;
    }

    private ProjectionTypeBlock Hidden(string kind, string name)
    {
        var block = new ProjectionTypeBlock(kind, name) { Surfaced = false };
        _blocks.Add(block);
        return block;
    }

    private const string OutModifier = "out ";
    private const string RefModifier = "ref ";

    private static string Passed(string parameter) =>
        parameter.StartsWith(OutModifier, StringComparison.Ordinal) ? RefModifier + parameter[OutModifier.Length..] : parameter;

    private static List<string> PassedTypes(CallbackSignature signature) =>
        [.. signature.Visible.Select(parameter => Passed(parameter)[..Passed(parameter).LastIndexOf(' ')])];

    private static List<string> Outputs(CallbackSignature signature) =>
        [.. signature.Visible.Where(parameter => parameter.StartsWith(OutModifier, StringComparison.Ordinal)).Select(parameter => parameter[(parameter.LastIndexOf(' ') + 1)..])];

    private void EmitHeldInterface(string name, CallbackSignature signature)
    {
        var block = new ProjectionTypeBlock("interface", "I" + name);
        block.Source.Add(Indent + "[" + AttributeTable + "(typeof(" + name + EntrySuffix + "), CTableForm.Context, typeof(" + name + BridgeSuffix + "))]");
        block.Source.Add(Indent + Access + " unsafe interface I" + name);
        block.Source.Add(Indent + "{");
        block.Source.Add(Indent + Indent + signature.ReturnType + " " + InvokeName + "(" + string.Join(", ", signature.Visible) + ");");
        block.Source.Add(Indent + "}");
        block.SurfaceLines.Add(InvokeName + "(" + string.Join(", ", signature.Visible) + ") -> " + signature.ReturnType);
        _blocks.Add(block);
    }

    private void EmitHeldEntry(string name, CallbackSignature signature)
    {
        List<string> raw = [.. signature.TrampolineParameters.Select(parameter => parameter[..parameter.LastIndexOf(' ')]), Raw(signature.Sig.Return)];
        List<string> direct = ["void*", .. PassedTypes(signature), signature.ReturnType];
        ProjectionTypeBlock block = Hidden("struct", name + EntrySuffix);
        block.Source.Add(Indent + Access + " unsafe struct " + name + EntrySuffix);
        block.Source.Add(Indent + "{");
        block.Source.Add(Indent + Indent + "public delegate*<" + string.Join(", ", raw) + "> " + InvokeField + ";");
        block.Source.Add(Indent + Indent + "public delegate*<" + string.Join(", ", direct) + "> " + DirectField + ";");
        block.Source.Add(Indent + "}");
    }

    private void EmitHeldBridge(string name, CallbackSignature signature)
    {
        string contract = "I" + name;
        string entry = name + EntrySuffix;
        string member = Indent + Indent;
        string body = member + Indent;
        bool voidReturn = signature.ReturnType == "void";
        ProjectionTypeBlock block = Hidden("class", name + BridgeSuffix);
        List<string> lines = block.Source;
        lines.Add(Indent + Access + " static unsafe class " + name + BridgeSuffix);
        lines.Add(Indent + "{");
        lines.Add(member + "public static " + contract + " FromRaw(" + entry + "* table, void* context)");
        lines.Add(member + "{");
        lines.Add(body + "return Unsafe.BitCast<" + BitsName + ", " + contract + ">(new " + BitsName + " { Self = context, Table = table });");
        lines.Add(member + "}");
        lines.Add(string.Empty);
        lines.Add(member + "public static void* RawSelf(" + contract + " value)");
        lines.Add(member + "{");
        lines.Add(body + "return Unsafe.BitCast<" + contract + ", " + BitsName + ">(value).Self;");
        lines.Add(member + "}");
        lines.Add(string.Empty);
        lines.Add(member + "public static " + entry + "* RawTable(" + contract + " value)");
        lines.Add(member + "{");
        lines.Add(body + "return (" + entry + "*)Unsafe.BitCast<" + contract + ", " + BitsName + ">(value).Table;");
        lines.Add(member + "}");
        lines.Add(string.Empty);
        string parameters = string.Join(", ", [contract + " " + BridgeSelf, .. signature.Visible]);
        string arguments = string.Join(", ", ["RawSelf(" + BridgeSelf + ")", .. signature.Names.Select(Passed)]);
        lines.Add(member + "public static " + signature.ReturnType + " " + InvokeName + "(" + parameters + ")");
        lines.Add(member + "{");
        lines.AddRange(Outputs(signature).Select(output => body + output + " = default;"));
        lines.Add(body + (voidReturn ? string.Empty : "return ") + "RawTable(" + BridgeSelf + ")->" + DirectField + "(" + arguments + ");");
        lines.Add(member + "}");
        lines.Add(string.Empty);
        lines.Add(member + "public static " + contract + " Of<T>(ref T " + ValueParameter + ", ulong " + ImplementedParameter + ") where T : struct, " + contract);
        lines.Add(member + "{");
        lines.Add(body + "return FromRaw((" + entry + "*)Unsafe.AsPointer(ref " + name + TablesSuffix + "<T>.Table), Unsafe.AsPointer(ref " + ValueParameter + "));");
        lines.Add(member + "}");
        lines.Add(Indent + "}");
    }

    private void EmitHeldSlots(string name, ParamShape item, CallbackSignature signature)
    {
        string member = Indent + Indent;
        string body = member + Indent;
        bool voidReturn = signature.ReturnType == "void";
        ProjectionTypeBlock block = Hidden("class", name + SlotsSuffix);
        List<string> lines = block.Source;
        lines.Add(Indent + Access + " static unsafe class " + name + SlotsSuffix + "<T> where T : struct, I" + name);
        lines.Add(Indent + "{");
        lines.Add(member + "internal static " + Raw(signature.Sig.Return) + " " + InvokeField + "(" + string.Join(", ", signature.TrampolineParameters) + ")");
        lines.Add(member + "{");
        lines.Add(body + "ref T " + ThisLocal + " = ref Unsafe.AsRef<T>(" + ContextLocal + ");");
        lines.AddRange(CallbackLines(item, signature, ThisLocal + "." + InvokeName + "(" + string.Join(", ", signature.Invoked) + ")").Select(line => body + line));
        lines.Add(member + "}");
        lines.Add(string.Empty);
        string receiver = signature.Visible.Any(parameter => parameter.EndsWith(" " + StructParameter, StringComparison.Ordinal)) ? BridgeSelf : StructParameter;
        lines.Add(member + "internal static " + signature.ReturnType + " " + DirectField + "(" + string.Join(", ", ["void* " + receiver, .. signature.Visible.Select(Passed)]) + ")");
        lines.Add(member + "{");
        lines.Add(body + "ref T " + ThisLocal + " = ref Unsafe.AsRef<T>(" + receiver + ");");
        lines.Add(body + (voidReturn ? string.Empty : "return ") + ThisLocal + "." + InvokeName + "(" + string.Join(", ", signature.Names) + ");");
        lines.Add(member + "}");
        lines.Add(Indent + "}");
    }

    private void EmitHeldTables(string name)
    {
        string entry = name + EntrySuffix;
        string member = Indent + Indent;
        string body = member + Indent;
        ProjectionTypeBlock block = Hidden("class", name + TablesSuffix);
        List<string> lines = block.Source;
        lines.Add(Indent + Access + " static unsafe class " + name + TablesSuffix + "<T> where T : struct, I" + name);
        lines.Add(Indent + "{");
        lines.Add(member + "internal static " + entry + " Table = Build();");
        lines.Add(string.Empty);
        lines.Add(member + "private static " + entry + " Build()");
        lines.Add(member + "{");
        lines.Add(body + entry + " " + TableLocal + " = default;");
        lines.Add(body + TableLocal + "." + InvokeField + " = &" + name + SlotsSuffix + "<T>." + InvokeField + ";");
        lines.Add(body + TableLocal + "." + DirectField + " = &" + name + SlotsSuffix + "<T>." + DirectField + ";");
        lines.Add(body + "return " + TableLocal + ";");
        lines.Add(member + "}");
        lines.Add(Indent + "}");
    }
}
