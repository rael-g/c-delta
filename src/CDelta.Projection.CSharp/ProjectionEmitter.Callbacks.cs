using System.Globalization;
using System.Text;
using CDelta.Ir;

namespace CDelta.Projection.CSharp;

internal partial class ProjectionEmitter
{
    private const string StoredModifier = "[Stored] ";
    private const string CellSuffix = "Cell";
    private const string HeldSuffix = "Held";
    private const string OwnedSuffix = "Owned";
    protected const string OverSuffix = "Over";
    private const string CellHeader = "cdHeader";
    private const string CellLocal = "cdCell";
    private const string CellReference = "cdRef";
    private const string CellValue = "cdValue";
    private const string ChainLocal = "cdChain";
    private const string PreviousLocal = "cdPrevious";
    private const string OwnedLocal = "cdOwned";
    private const string PairLocal = "cdPair";
    private const string OwnerCells = "_callbacks";
    private const string AllocatorParameter = "allocator";
    private const string AllocatorFallback = "cdAllocator";

    private readonly Dictionary<int, string> _holderInitializers = [];
    private readonly List<(string Type, string Name, string Value)> _ownedResults = [];
    private string _returnedChain = string.Empty;
    private bool _allocates;
    private bool _signatureOnly;
    private bool _exportSignature;

    private List<ParamShape> SharingContext(FunctionShape shape, int context) =>
        [.. shape.Params.Where(item => item.Role == ParamRole.Callback && item.Context == context)];

    private bool Direct(FunctionShape shape, ParamShape item) =>
        item.Scope == CallbackScope.Call && SharingContext(shape, item.Context).Count == 1;

    private static bool OnHeap(CallbackScope scope) => scope is not (CallbackScope.Call or CallbackScope.Copied);

    private string CellName(FunctionShape shape, int context)
    {
        ParamShape first = SharingContext(shape, context)[0];
        return CallbackOwner(shape) + Capitalize(Analysis.ParameterName(shape.Key, first.Name, first.Index)) + CellSuffix;
    }

    private string CellField(FunctionShape shape, ParamShape item) =>
        Capitalize(Analysis.ParameterName(shape.Key, item.Name, item.Index));

    private static string ContextCell(int context) => CellLocal + context.ToString(CultureInfo.InvariantCulture);

    private static string ContextValue(int context) => CellValue + context.ToString(CultureInfo.InvariantCulture);

    protected virtual void CallbackParameter(FunctionShape shape, ParamShape item, string local, List<string> visible, List<string> pre, List<string> args, List<string> fixes)
    {
        string delegateName = EmitDelegateType(shape, item);
        string stored = item.Scope != CallbackScope.Call ? StoredModifier : string.Empty;
        visible.Add(stored + Spelled(delegateName, item) + " " + local);
        if (_exportSignature)
        {
            args.Add(local);
            return;
        }

        string trampoline;
        if (Direct(shape, item))
        {
            EmitDirectTrampoline(shape, item, delegateName);
            trampoline = "&" + ApiName + "." + delegateName + TrampolineSuffix + (item.TypedTableCallbackParams > 0 ? "<" + TypeParameter + ">" : string.Empty);
        }
        else
        {
            trampoline = "&" + ApiName + "." + EmitCellTrampoline(shape, item);
        }

        args.Add(item.Scope == CallbackScope.Replaced ? local + " == null ? null : (" + Raw(item.Type) + ")" + trampoline : trampoline);
    }

    protected static string Spelled(string name, ParamShape item) =>
        item.TypedTableCallbackParams > 0 ? name + "<" + TypeParameter + ">" : name;

    protected virtual string ContextArgument(FunctionShape shape, ParamShape item)
    {
        ParamShape called = shape.Params[item.Callback];
        if (Direct(shape, called))
        {
            return "Unsafe.AsPointer(ref " + Local(shape, called) + ")";
        }

        return OnHeap(called.Scope) ? ContextCell(item.Index) : "Unsafe.AsPointer(ref " + ContextValue(item.Index) + ")";
    }

    protected virtual string CopiedSize(FunctionShape shape, ParamShape item)
    {
        ParamShape called = shape.Params[item.Callback];
        string held = Direct(shape, called) ? CallbackName(shape, called) : CellName(shape, called.Context);
        return ToCount(Raw(item.Type), "Unsafe.SizeOf<" + held + ">()");
    }

    protected virtual void KeepCallbacks(FunctionShape shape, bool slot, List<string> visible, List<string> pre, List<string> onSuccess, List<string> onFailure)
    {
        List<int> contexts = [.. shape.Params.Where(item => item.Role == ParamRole.Callback && !Direct(shape, item)).Select(item => item.Context).Distinct()];
        if (_signatureOnly || contexts.Count == 0)
        {
            return;
        }

        var held = new Dictionary<int, List<int>>();
        string allocator = shape.Params.Exists(item => Local(shape, item) == AllocatorParameter) ? AllocatorFallback : AllocatorParameter;
        foreach (int context in contexts)
        {
            List<ParamShape> callbacks = SharingContext(shape, context);
            CallbackScope scope = callbacks[0].Scope;
            string cell = EmitCell(shape, context);
            if (!OnHeap(scope))
            {
                pre.Add(cell + " " + ContextValue(context) + " = default;");
                pre.AddRange(callbacks.Select(item => ContextValue(context) + "." + CellField(shape, item) + " = " + Local(shape, item) + ";"));
                continue;
            }

            if (!_allocates)
            {
                _allocates = true;
                visible.Insert(0, "IAllocator " + allocator);
            }

            string pointer = ContextCell(context);
            string reference = CellReference + context.ToString(CultureInfo.InvariantCulture);
            List<string> filled =
            [
                "ref " + cell + " " + reference + " = ref CallbackCells.Allocate<" + cell + ">(" + allocator + ");",
                .. callbacks.Select(item => reference + "." + CellField(shape, item) + " = " + Local(shape, item) + ";"),
            ];
            if (scope == CallbackScope.Replaced)
            {
                pre.Add("void* " + pointer + " = null;");
                pre.Add("if (" + string.Join(" || ", callbacks.Select(item => Local(shape, item) + " != null")) + ")");
                pre.Add("{");
                pre.AddRange(filled.Select(line => Indent + line));
                pre.Add(Indent + pointer + " = Unsafe.AsPointer(ref " + reference + ");");
                pre.Add("}");
            }
            else
            {
                pre.AddRange(filled);
                pre.Add("void* " + pointer + " = Unsafe.AsPointer(ref " + reference + ");");
            }

            if (slot)
            {
                onFailure.Add("CallbackCells.Free(" + pointer + ");");
                if (scope != CallbackScope.Once)
                {
                    KeepForCaller(shape, context, pointer);
                }
            }
            else if (scope == CallbackScope.Replaced)
            {
                Replace(shape, context, pointer, onSuccess, onFailure);
            }
            else if (scope == CallbackScope.Once)
            {
                onFailure.Add("CallbackCells.Free(" + pointer + ");");
            }
            else
            {
                int holder = callbacks[0].Holder;
                if (!held.TryGetValue(holder, out List<int>? cells))
                {
                    cells = [];
                    held[holder] = cells;
                }

                cells.Add(context);
            }
        }

        foreach ((int holder, List<int> cells) in held)
        {
            Hold(shape, holder, cells, pre, onSuccess, onFailure);
        }
    }

    private void Hold(FunctionShape shape, int holder, List<int> contexts, List<string> pre, List<string> onSuccess, List<string> onFailure)
    {
        string chain = ContextCell(contexts[0]);
        if (contexts.Count > 1)
        {
            chain = ChainLocal + contexts[0].ToString(CultureInfo.InvariantCulture);
            pre.Add("void* " + chain + " = null;");
            pre.AddRange(contexts.Select(context => "CallbackCells.Chain(ref " + chain + ", " + ContextCell(context) + ");"));
        }

        string free = contexts.Count > 1 ? "CallbackCells.FreeChain(ref " + chain + ");" : "CallbackCells.Free(" + chain + ");";
        if (holder == ParamShape.Returned)
        {
            _returnedChain = chain;
            onFailure.Add(free);
            return;
        }

        ParamShape owner = shape.Params[holder];
        if (owner.Role == ParamRole.Out)
        {
            _holderInitializers[holder] = ", " + OwnerCells + " = " + chain;
            if (!owner.Always)
            {
                onFailure.Add(free);
            }

            return;
        }

        string target = owner.Role == ParamRole.Receiver ? OwnerCells : Local(shape, owner) + "." + OwnerCells;
        onSuccess.Add("CallbackCells.Chain(ref " + target + ", " + chain + ");");
        onFailure.Add(free);
    }

    private void Replace(FunctionShape shape, int context, string pointer, List<string> onSuccess, List<string> onFailure)
    {
        int holder = SharingContext(shape, context)[0].Holder;
        string cell = CellName(shape, context);
        string target = holder == ParamShape.None ? ApiName + "." + cell + HeldSuffix : "_" + cell;
        if (holder == ParamShape.None && _helpers.Add(CellSuffix + ":" + cell + HeldSuffix))
        {
            _apiMembers.Add((shape.Key, Indent + Indent + "internal static void* " + cell + HeldSuffix + ";", string.Empty));
        }

        string previous = PreviousLocal + context.ToString(CultureInfo.InvariantCulture);
        onSuccess.Add("void* " + previous + " = " + target + ";");
        onSuccess.Add(target + " = " + pointer + ";");
        onSuccess.Add("CallbackCells.Free(" + previous + ");");
        onFailure.Add("CallbackCells.Free(" + pointer + ");");
    }

    private void KeepForCaller(FunctionShape shape, int context, string pointer)
    {
        ParamShape last = shape.Params[shape.Params[context].Callback];
        string delegateName = EmitDelegateType(shape, last);
        string owned = EmitOwned(shape, last, delegateName);
        string value = ApiName + "." + owned + "(" + pointer + ")";
        if (last.Scope == CallbackScope.Replaced)
        {
            value = pointer + " == null ? null : " + value;
        }

        _ownedResults.Add((delegateName, Local(shape, last) + HeldSuffix, value));
    }

    private string EmitCell(FunctionShape shape, int context)
    {
        string name = CellName(shape, context);
        if (!_helpers.Add(CellSuffix + ":" + name))
        {
            return name;
        }

        ProjectionTypeBlock block = Hidden("struct", name);
        block.Source.Add(Indent + "internal unsafe struct " + name);
        block.Source.Add(Indent + "{");
        if (OnHeap(SharingContext(shape, context)[0].Scope))
        {
            block.Source.Add(Indent + Indent + "public CallbackHeader " + CellHeader + ";");
        }

        foreach (ParamShape item in SharingContext(shape, context))
        {
            block.Source.Add(Indent + Indent + "public " + EmitDelegateType(shape, item) + " " + CellField(shape, item) + ";");
        }

        block.Source.Add(Indent + "}");
        return name;
    }

    private ProjectionTypeBlock Hidden(string kind, string name)
    {
        var block = new ProjectionTypeBlock(kind, name) { Surfaced = false };
        _blocks.Add(block);
        return block;
    }

    protected virtual string EmitDelegateType(FunctionShape shape, ParamShape item)
    {
        string name = CallbackName(shape, item);
        if (!_helpers.Add(DelegatePrefix + name))
        {
            return name;
        }

        CallbackSignature signature = SignatureOf(item);
        bool generic = item.TypedTableCallbackParams > 0;
        string declared = generic ? name + "<" + TypedTableMark + TypeParameter + ">" : name;
        var block = new ProjectionTypeBlock("delegate", Spelled(name, item));
        block.Source.Add(Indent + CallbackAttribute);
        block.Source.Add(Indent + Access + " unsafe delegate " + signature.ReturnType + " " + declared + "(" + string.Join(", ", signature.Visible) + ")" + (generic ? TypedTableConstraint : string.Empty) + ";");
        block.SurfaceLines.Add("Invoke(" + string.Join(", ", signature.Visible) + ") -> " + signature.ReturnType);
        _blocks.Add(block);
        return name;
    }

    private void EmitDirectTrampoline(FunctionShape shape, ParamShape item, string delegateName)
    {
        if (!_helpers.Add(TrampolineSuffix + ":" + delegateName))
        {
            return;
        }

        string spelled = Spelled(delegateName, item);
        EmitTrampoline(shape, item, delegateName + TrampolineSuffix, [spelled + " " + CallbackLocal + " = Unsafe.AsRef<" + spelled + ">(" + ContextLocal + ");"]);
    }

    private string EmitCellTrampoline(FunctionShape shape, ParamShape item)
    {
        string cell = CellName(shape, item.Context);
        string name = cell + CellField(shape, item) + TrampolineSuffix;
        if (!_helpers.Add(TrampolineSuffix + ":" + name))
        {
            return name;
        }

        string delegateName = EmitDelegateType(shape, item);
        List<string> prologue = [delegateName + " " + CallbackLocal + " = Unsafe.AsRef<" + cell + ">(" + ContextLocal + ")." + CellField(shape, item) + ";"];
        if (item.Scope == CallbackScope.Once && shape.Params[item.Context].Callback == item.Index)
        {
            prologue.Add("CallbackCells.Free(" + ContextLocal + ");");
        }

        EmitTrampoline(shape, item, name, prologue);
        return name;
    }

    private void EmitTrampoline(FunctionShape shape, ParamShape item, string name, List<string> prologue)
    {
        CallbackSignature signature = SignatureOf(item);
        bool generic = item.TypedTableCallbackParams > 0;
        string call = CallbackLocal + "(" + string.Join(", ", signature.Invoked) + ")";
        var text = new StringBuilder();
        text.Append(Indent).Append(Indent).Append("internal static ").Append(Raw(signature.Sig.Return)).Append(' ').Append(name).Append(generic ? "<" + TypedTableMark + TypeParameter + ">" : string.Empty).Append('(').Append(string.Join(", ", signature.TrampolineParameters)).Append(')').Append(generic ? TypedTableConstraint : string.Empty).Append('\n');
        text.Append(Indent).Append(Indent).Append("{\n");
        foreach (string line in prologue.Concat(CallbackLines(item, signature, call)))
        {
            text.Append(Indent).Append(Indent).Append(Indent).Append(line).Append('\n');
        }

        text.Append(Indent).Append(Indent).Append('}');
        _apiMembers.Add((shape.Key, text.ToString(), string.Empty));
    }

    private string EmitOwned(FunctionShape shape, ParamShape item, string delegateName)
    {
        string cell = EmitCell(shape, item.Context);
        string name = cell + CellField(shape, item) + OwnedSuffix;
        if (!_helpers.Add(OwnedSuffix + ":" + name))
        {
            return name;
        }

        CallbackSignature signature = SignatureOf(item);
        string member = Indent + Indent;
        string body = member + Indent;
        _apiMembers.Add((shape.Key, string.Join(
            "\n",
            [
                member + "internal static " + delegateName + " " + name + "(void* " + CellLocal + ")",
                member + "{",
                body + "Handle<CallbackHeader> " + OwnedLocal + " = CallbackCells.Owning(" + CellLocal + ");",
                body + "return (" + string.Join(", ", signature.Visible) + ") => Unsafe.AsRef<" + cell + ">(CallbackCells.First(" + OwnedLocal + "))." + CellField(shape, item) + "(" + string.Join(", ", signature.Names) + ");",
                member + "}",
            ]), string.Empty));
        return name;
    }

    private bool CanPassBack(ParamShape item)
    {
        SigNode sig = _module.Sigs[_module.Types[item.Type.Index].A];
        return item.TypedTableCallbackParams == 0 && Enumerable.Range(0, _module.TypeLists[sig.Params.Index].Length)
            .Where(i => i != item.ContextIndex)
            .All(i => item.CallbackParams![i].Role is CallbackParamRole.Plain or CallbackParamRole.Count or CallbackParamRole.Text or CallbackParamRole.StructRef or CallbackParamRole.Sequence or CallbackParamRole.Handle or CallbackParamRole.Typed);
    }

    private string EmitOver(FunctionShape shape, ParamShape item)
    {
        string delegateName = EmitDelegateType(shape, item);
        string name = delegateName + OverSuffix;
        if (!_helpers.Add(OverSuffix + ":" + name))
        {
            return name;
        }

        CallbackSignature signature = SignatureOf(item);
        int[] encoded = _module.TypeLists[signature.Sig.Params.Index];
        string[] arguments = new string[encoded.Length];
        int visible = 0;
        for (int i = 0; i < encoded.Length; i++)
        {
            TypeId type = SigParam.Decode(encoded[i]).Type;
            CallbackParamShape role = item.CallbackParams![i];
            if (i == item.ContextIndex)
            {
                arguments[i] = "(" + Raw(type) + ")CallbackCells.Second(" + PairLocal + ")";
            }
            else if (role.Role != CallbackParamRole.Count)
            {
                string passed = signature.Names[visible++];
                string value = passed[(passed.LastIndexOf(' ') + 1)..];
                arguments[i] = PassedBack(type, role, value);
                if (role.Role == CallbackParamRole.Sequence)
                {
                    TypeId counter = SigParam.Decode(encoded[role.Count]).Type;
                    arguments[role.Count] = ToCount(Raw(counter), value + ".Length");
                }
            }
        }

        string member = Indent + Indent;
        string body = member + Indent;
        string call = "((" + Raw(item.Type) + ")CallbackCells.First(" + PairLocal + "))(" + string.Join(", ", arguments) + ")";
        List<string> lines =
        [
            member + "internal static " + delegateName + " " + name + "(" + Raw(item.Type) + " function, void* context)",
            member + "{",
            body + "if (function == null)",
            body + "{",
            body + Indent + "return null;",
            body + "}",
            string.Empty,
            body + "Handle<CallbackHeader> " + PairLocal + " = CallbackCells.Pair((void*)function, context);",
        ];
        string parameters = "(" + string.Join(", ", signature.Visible) + ")";
        TypeId returned = signature.Sig.Return;
        bool voidReturn = _module.Types[returned.Index].Kind is TypeKind.Void or TypeKind.NoReturn;
        if (item.Stop.Length > 0)
        {
            lines.Add(body + "return " + parameters + " => " + (Raw(returned) == "bool" ? "!" + call : call + " == 0") + ";");
        }
        else if (voidReturn || !IsMappedValue(returned))
        {
            lines.Add(body + "return " + parameters + " => " + (!voidReturn && IsProjectedEnum(_module.Types[returned.Index]) ? "(" + Projected(returned) + ")" : string.Empty) + call + ";");
        }
        else
        {
            lines.Add(body + "return " + parameters + " =>");
            lines.Add(body + "{");
            lines.Add(body + Indent + Raw(returned) + " " + ResultLocal + " = " + call + ";");
            lines.Add(body + Indent + "return " + ToMapped(returned, ResultLocal) + ";");
            lines.Add(body + "};");
        }

        lines.Add(member + "}");
        _apiMembers.Add((shape.Key, string.Join("\n", lines), string.Empty));
        return name;
    }

    private string TextAddress(TypeId type, string value) =>
        (Raw(type) == "byte*" ? string.Empty : "(" + Raw(type) + ")") + CStringAddress(value);

    private string PassedBack(TypeId type, CallbackParamShape role, string value) => role.Role switch
    {
        CallbackParamRole.Text => role.Optional
            ? value + ".HasValue ? " + TextAddress(type, value + ".Value") + " : null"
            : TextAddress(type, value),
        CallbackParamRole.StructRef => "(" + Raw(type) + ")Unsafe.AsPointer(" + (role.ConstPointee ? "in " : "ref ") + value + ")",
        CallbackParamRole.Typed => "(" + Raw(type) + ")Unsafe.AsPointer(" + (role.ConstPointee ? "in " : "ref ") + value + ")",
        CallbackParamRole.Sequence => "(" + Raw(type) + ")Unsafe.AsPointer(in " + value + ".GetPinnableReference())",
        CallbackParamRole.Handle => role.Optional ? value + ".HasValue ? " + value + ".Value." + HandleName + " : null" : value + "." + HandleName,
        _ => IsMappedValue(type) ? ToRaw(type, value) : IsProjectedEnum(_module.Types[type.Index]) ? "(" + Raw(type) + ")" + value : value,
    };
}
