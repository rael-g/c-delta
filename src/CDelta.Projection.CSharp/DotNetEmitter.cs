using System.Globalization;
using System.Text;
using CDelta.Ir;

namespace CDelta.Projection.CSharp;

internal sealed partial class DotNetEmitter(ProjectionAnalysis analysis, ProjectionWriterOptions options) : ProjectionEmitter(analysis, options)
{
    private const string CallsName = "CdCalls";
    private const string KeptCallbackType = "KeptCallback";
    private const string KeptParameter = "kept";
    private const string TextName = "CdText";
    private const string TableValuesName = "CdTableValues";
    private const string TextsName = "CdTexts";
    private const string PointerListName = "CdPointers";
    private const string HandleTypeName = "CdHandle";
    private const string StackSuffix = "Stack";
    private const string PointersSuffix = "Pointers";
    private const string BytesSuffix = "Bytes";
    private const string PinSuffix = "Pin";
    private const string HandleSuffix = "Handle";
    private const string HeldSuffix = "Held";
    private const string PreviousSuffix = "Previous";
    private const string CopiedSuffix = "Copied";
    private const string LentSuffix = "Lent";
    private const string TextsSuffix = "Texts";
    private const string ExceptionSuffix = "Exception";
    private const string CallbackLocalName = "cdCallback";
    private const string BufferSuffix = "Buffer";
    private const int TextStackBytes = 256;
    private const int TextStackPointers = 16;
    private const string Unmanaged = "[UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]";

    private const string KeptName = "CdKept";
    private const string KeySuffix = "Key";

    private bool _callbacks;

    protected override string TypedConstraint => " where T : unmanaged";

    protected override string EmptiedResult(ParamShape item) => item.Table >= 0 || item.TypedTable ? "default!" : base.EmptiedResult(item);

    protected override string NullPanic(string message) => "throw new InvalidOperationException(\"" + message + "\");";

    protected override string TypedTableConstraint => " where T : class";

    protected override string TypedTableMark => string.Empty;

    protected override string TypedTablePointer(string expression)
    {
        EmitTableValues();
        return TableValuesName + ".To(" + expression + ")";
    }

    protected override string TypedTableValue(string pointer)
    {
        EmitTableValues();
        return TableValuesName + ".From<" + TypeParameter + ">(" + pointer + ")";
    }

    protected override void Emit()
    {
        IEnumerable<TableShape> tables = Analysis.Tables.Concat(Analysis.ContextTables);
        _callbacks = tables.Any(table => table.Implementable)
            || tables.SelectMany(table => table.Slots).Any(slot => TakesCallback(slot.Shape))
            || Analysis.Functions.Any(shape => shape.IsProjected && TakesCallback(shape))
            || Analysis.StructMethods.Any(set => set.Methods.Exists(slot => TakesCallback(slot.Shape)));
        base.Emit();
    }

    private static bool TakesCallback(FunctionShape shape) => shape.Params.Exists(item => item.Role == ParamRole.Callback);

    protected override IReadOnlyList<string> AfterRelease(OwnerInfo owner)
    {
        if (!Holds(owner))
        {
            return [];
        }

        EmitKept();
        return
        [
            KeptName + ".Release(\"\", cdReleased);",
            KeptName + ".Release(\"" + owner.Release + "\", cdReleased);",
        ];
    }

    private bool Holds(OwnerInfo owner)
    {
        foreach (FunctionShape shape in Analysis.Functions.Where(shape => shape.IsProjected))
        {
            foreach (ParamShape item in HeldCallbacks.Of(shape))
            {
                ParamShape? holder = item.KeptRelease is null ? item.Holder == ParamShape.None ? null : HeldCallbacks.HolderOf(shape, item) : item.KeptRelease == owner.Release ? shape.Params[item.KeptKey] : null;
                if (holder is { } held && (held.Role == ParamRole.Receiver ? shape.Receiver : held.Owner) is var index && index >= 0 && Analysis.Owners[index] == owner)
                {
                    return true;
                }
            }
        }

        return false;
    }

    protected override IEnumerable<string> EmptiedExtras(FunctionShape shape) =>
        HeldCallbacks.OnSlot(shape) ? [KeptParameter + " = new " + KeptCallbackType + "(0);"] : [];

    protected override void KeepCallbacks(FunctionShape shape, bool slot, List<string> visible, List<string> pre, List<string> onSuccess, List<string> onFailure)
    {
        if (slot && HeldCallbacks.OnSlot(shape))
        {
            KeepForCaller(shape, visible, onSuccess, onFailure);
            ReleaseKept(shape, pre, onSuccess);
            HandToLastCallback(shape, pre, onFailure);
            return;
        }

        foreach (ParamShape item in HeldCallbacks.Of(shape))
        {
            EmitKept();
            string handle = Local(shape, item) + HandleSuffix;
            if (item.KeptRelease is { } release)
            {
                KeepUntilReleased(shape, release, shape.Params[item.KeptKey], handle, pre, onSuccess, onFailure);
            }
            else
            {
                KeepForOwner(shape, HeldCallbacks.HolderOf(shape, item), handle, pre, onSuccess, onFailure);
            }
        }

        ReleaseKept(shape, pre, onSuccess);
        EndLoans(shape, pre, onFailure);
        HandToLastCallback(shape, pre, onFailure);
        CopyCallbacks(shape, pre, onFailure);
        ReplaceCallbacks(shape, pre, onSuccess, onFailure);
    }

    protected override bool LentSequence(ParamShape item, string local, List<string> visible, List<string> pre, List<string> args)
    {
        string element = ElementOf(item.Type);
        visible.Add((item.ConstPointee ? "ReadOnlyMemory<" : "Memory<") + element + "> " + local);
        pre.Add("System.Buffers.MemoryHandle " + local + PinSuffix + " = " + local + ".Pin();");
        args.Add(ElementsToRaw(item.Type, "(" + element + "*)" + local + PinSuffix + ".Pointer"));
        return true;
    }

    private void EndLoans(FunctionShape shape, List<string> pre, List<string> onFailure)
    {
        foreach (IGrouping<int, ParamShape> loans in shape.Params.Where(item => item.Lent).GroupBy(item => item.LentUntil))
        {
            ParamShape until = shape.Params[loans.Key];
            string callback = Local(shape, until);
            string lent = callback + LentSuffix;
            TrampolineShape declared = ShapeTrampoline(until);
            string[] passed = [.. declared.Visible.Select(Passing)];
            bool voidReturn = declared.ReturnType == "void";
            pre.Add(CallbackName(shape, until) + " " + lent + " = " + callback + ";");
            pre.Add(callback + " = (" + string.Join(", ", declared.Visible) + ") =>");
            pre.Add("{");
            pre.Add(Indent + "try");
            pre.Add(Indent + "{");
            pre.Add(Indent + Indent + (voidReturn ? string.Empty : "return ") + lent + "(" + string.Join(", ", passed) + ");");
            pre.Add(Indent + "}");
            pre.Add(Indent + "finally");
            pre.Add(Indent + "{");
            pre.AddRange(loans.Select(item => Indent + Indent + Local(shape, item) + PinSuffix + ".Dispose();"));
            pre.Add(Indent + "}");
            pre.Add("};");
            onFailure.AddRange(loans.Select(item => Local(shape, item) + PinSuffix + ".Dispose();"));
        }
    }

    private static string Passing(string declared)
    {
        string[] parts = declared.Split(' ');
        return parts[0] is "out" or "ref" or "in" ? parts[0] + " " + parts[^1] : parts[^1];
    }

    private void CopyCallbacks(FunctionShape shape, List<string> pre, List<string> onFailure)
    {
        foreach (ParamShape item in shape.Params.Where(item => item.Role == ParamRole.Callback && item.Scope == CallbackScope.Copied))
        {
            EmitKept();
            string handle = Local(shape, item) + HandleSuffix;
            pre.Add("nint " + handle + " = " + KeptName + ".Hold(" + Local(shape, item) + ");");
            onFailure.Add(KeptName + ".Free(" + handle + ");");
        }
    }

    private void ReplaceCallbacks(FunctionShape shape, List<string> pre, List<string> onSuccess, List<string> onFailure)
    {
        foreach (ParamShape item in shape.Params.Where(item => item.Role == ParamRole.Callback && item.Scope == CallbackScope.Replaced))
        {
            EmitKept();
            string local = Local(shape, item);
            string handle = local + HandleSuffix;
            string held = CallbackOwner(shape).Replace(".", string.Empty, StringComparison.Ordinal) + Capitalize(Analysis.ParameterName(shape.Key, item.Name, item.Index)) + HeldSuffix;
            if (_helpers.Add(HeldSuffix + ":" + held))
            {
                _apiMembers.Add((shape.Key, Indent + Indent + "internal static nint " + held + ";", string.Empty));
            }

            pre.Add("nint " + handle + " = " + local + " == null ? 0 : " + KeptName + ".Hold(" + local + ");");
            string previous = local + PreviousSuffix;
            onSuccess.Add("nint " + previous + " = System.Threading.Interlocked.Exchange(ref " + ApiName + "." + held + ", " + handle + ");");
            onSuccess.Add("if (" + previous + " != 0)");
            onSuccess.Add("{");
            onSuccess.Add(Indent + KeptName + ".Free(" + previous + ");");
            onSuccess.Add("}");
            onFailure.Add("if (" + handle + " != 0)");
            onFailure.Add("{");
            onFailure.Add(Indent + KeptName + ".Free(" + handle + ");");
            onFailure.Add("}");
        }
    }

    protected override bool ChainsInto(FunctionShape shape, ParamShape item) => false;

    protected override IEnumerable<string> CellFields(int owner) => [];

    protected override string CopiedSize(FunctionShape shape, ParamShape item) => "(" + Raw(item.Type) + ")sizeof(nint)";

    private void KeepForCaller(FunctionShape shape, List<string> visible, List<string> onSuccess, List<string> onFailure)
    {
        EmitKept();
        EmitKeptCallback();
        string handle = Local(shape, HeldCallbacks.Of(shape).Single()) + HandleSuffix;
        visible.Add("out " + KeptCallbackType + " " + KeptParameter);
        onSuccess.Add(KeptParameter + " = new " + KeptCallbackType + "(" + handle + ");");
        onFailure.Add(KeptName + ".Free(" + handle + ");");
    }

    private void EmitKeptCallback()
    {
        if (!_helpers.Add(KeptCallbackType))
        {
            return;
        }

        var block = new ProjectionTypeBlock("class", KeptCallbackType);
        string member = Indent + Indent;
        string body = member + Indent;
        block.Source.AddRange(
        [
            Indent + Access + " sealed class " + KeptCallbackType + " : IDisposable",
            Indent + "{",
            member + "private nint _handle;",
            string.Empty,
            member + "internal " + KeptCallbackType + "(nint handle)",
            member + "{",
            body + "_handle = handle;",
            member + "}",
            string.Empty,
            member + "public void Dispose()",
            member + "{",
            body + "nint handle = System.Threading.Interlocked.Exchange(ref _handle, 0);",
            body + "if (handle != 0)",
            body + "{",
            body + Indent + "GCHandle.FromIntPtr(handle).Free();",
            body + "}",
            member + "}",
            Indent + "}",
        ]);
        _blocks.Add(block);
    }

    private void HandToLastCallback(FunctionShape shape, List<string> pre, List<string> onFailure)
    {
        IEnumerable<ParamShape> contexts = shape.Params.Where(item =>
            item.Role == ParamRole.Context && shape.Params[item.Callback].Scope == CallbackScope.Once);
        foreach (ParamShape context in contexts)
        {
            string handle = Local(shape, shape.Params[context.Callback]) + HandleSuffix;
            List<string> delegates =
                [.. OnceCallbacks(shape, context.Index).Select(callback => Local(shape, callback))];
            string target = delegates.Count == 1
                ? delegates[0]
                : "new object[] { " + string.Join(", ", delegates) + " }";
            pre.Add("nint " + handle + " = GCHandle.ToIntPtr(GCHandle.Alloc(" + target + "));");
            onFailure.Add("GCHandle.FromIntPtr(" + handle + ").Free();");
        }
    }

    private void KeepForOwner(FunctionShape shape, ParamShape owner, string handle, List<string> pre, List<string> onSuccess, List<string> onFailure)
    {
        if (owner.Role == ParamRole.Receiver)
        {
            pre.Add(Keep(string.Empty, KeyOf(shape, owner), handle, false));
            return;
        }

        string pointer = owner.Index == ParamShape.None ? RawLocal : Local(shape, owner) + "Raw";
        onSuccess.Add("if (" + pointer + " != null)");
        onSuccess.Add("{");
        onSuccess.Add(Indent + Keep(string.Empty, "(long)(nint)" + pointer, handle, false));
        onSuccess.Add("}");
        onSuccess.Add("else");
        onSuccess.Add("{");
        onSuccess.Add(Indent + KeptName + ".Free(" + handle + ");");
        onSuccess.Add("}");
        onFailure.Add(KeptName + ".Free(" + handle + ");");
    }

    private void KeepUntilReleased(FunctionShape shape, string release, ParamShape key, string handle, List<string> pre, List<string> onSuccess, List<string> onFailure)
    {
        bool replaces = release == shape.Key;
        if (!replaces && key.Role != ParamRole.Out)
        {
            pre.Add(Keep(release, KeyOf(shape, key), handle, false));
            return;
        }

        string local = handle + KeySuffix;
        if (key.Role == ParamRole.Out)
        {
            onSuccess.Add(Keep(release, KeyOf(shape, key), handle, replaces));
        }
        else
        {
            pre.Add("long " + local + " = " + KeyOf(shape, key) + ";");
            onSuccess.Add(Keep(release, local, handle, true));
        }

        onFailure.Add(KeptName + ".Free(" + handle + ");");
    }

    private void ReleaseKept(FunctionShape shape, List<string> pre, List<string> onSuccess)
    {
        var released = new HashSet<string>(StringComparer.Ordinal);
        foreach (FunctionShape holder in Analysis.Functions.Where(holder => holder.IsProjected && holder.Key != shape.Key))
        {
            foreach (ParamShape item in HeldCallbacks.Of(holder).Where(item => item.KeptRelease == shape.Key))
            {
                ParamShape kept = holder.Params[item.KeptKey];
                ParamShape? match = shape.Params.Where(param => HeldCallbacks.IsKey(_module, param) && param.Name == kept.Name)
                    .Concat(shape.Params.Where(param => HeldCallbacks.IsKey(_module, param) && param.Type == kept.Type))
                    .Select(param => (ParamShape?)param)
                    .FirstOrDefault();
                if (match is not { } key || !released.Add(key.Name))
                {
                    continue;
                }

                EmitKept();
                string local = Local(shape, key) + KeySuffix;
                pre.Add("long " + local + " = " + KeyOf(shape, key) + ";");
                onSuccess.Add(KeptName + ".Release(\"" + shape.Key + "\", " + local + ");");
            }
        }
    }

    private static string Keep(string release, string key, string handle, bool replace) =>
        KeptName + ".Keep(\"" + release + "\", " + key + ", " + handle + ", " + (replace ? "true" : "false") + ");";

    private string KeyOf(FunctionShape shape, ParamShape item)
    {
        if (item.Role == ParamRole.Receiver)
        {
            return "(long)(nint)" + HandleName;
        }

        string local = Local(shape, item);
        if (item.Role == ParamRole.Out)
        {
            local += "Raw";
        }
        else if (item.Owner >= 0)
        {
            local += "." + HandleName;
        }

        TypeId type = item.Role == ParamRole.Out ? PointeeOf(item.Type) : item.Type;
        if (item.Owner >= 0 || _module.Types[type.Index].Kind == TypeKind.Ptr)
        {
            return "(long)(nint)" + local;
        }

        return _module.Types[type.Index].Kind is TypeKind.CLong or TypeKind.CULong ? "(long)" + local + ".Value" : "(long)" + local;
    }

    private void EmitKept() => Helper(KeptName, """
        internal static class CdKept
        {
            private static readonly System.Collections.Generic.Dictionary<(string, long), System.Collections.Generic.List<GCHandle>> Held = new();

            public static nint Hold(object callback) => GCHandle.ToIntPtr(GCHandle.Alloc(callback));

            public static void Free(nint handle)
            {
                GCHandle.FromIntPtr(handle).Free();
            }

            public static void Keep(string release, long key, nint handle, bool replace)
            {
                lock (Held)
                {
                    if (replace)
                    {
                        Release(release, key);
                    }

                    if (!Held.TryGetValue((release, key), out System.Collections.Generic.List<GCHandle>? list))
                    {
                        list = new();
                        Held.Add((release, key), list);
                    }

                    list.Add(GCHandle.FromIntPtr(handle));
                }
            }

            public static void Release(string release, long key)
            {
                lock (Held)
                {
                    if (Held.Remove((release, key), out System.Collections.Generic.List<GCHandle>? list))
                    {
                        foreach (GCHandle handle in list)
                        {
                            handle.Free();
                        }
                    }
                }
            }
        }
        """);

    protected override string Header() =>
        "// <auto-generated> by cdc from C headers; changes are lost. </auto-generated>\n"
        + "#nullable enable\n#pragma warning disable CS0649, CS0169, CS8981, CS8909, CS1591\n"
        + "using System;\nusing System.Buffers;\nusing System.Runtime.CompilerServices;\nusing System.Runtime.ExceptionServices;\n"
        + "using System.Runtime.InteropServices;\nusing System.Text;\n";

    protected override IReadOnlyList<string> DocLines(string key)
    {
        IdRange attributes;
        if (_module.FunctionsByKey.TryGetValue(key, out FunctionId function))
        {
            attributes = _module.Functions[function.Index].Attributes;
        }
        else if (_module.StructsByKey.TryGetValue(key, out StructId structure))
        {
            attributes = _module.Structs[structure.Index].Attributes;
        }
        else if (_module.EnumsByKey.TryGetValue(key, out EnumId enumeration))
        {
            attributes = _module.Enums[enumeration.Index].Attributes;
        }
        else
        {
            return [];
        }

        if (ModuleBuilder.DocOf(_module, attributes) is not { } doc)
        {
            return [];
        }

        var lines = new List<string> { "/// <summary>" };
        foreach (string line in doc.Split('\n'))
        {
            string escaped = line.Replace("&", "&amp;", StringComparison.Ordinal).Replace("<", "&lt;", StringComparison.Ordinal).Replace(">", "&gt;", StringComparison.Ordinal);
            lines.Add("/// " + escaped);
        }

        lines.Add("/// </summary>");
        return lines;
    }

    protected override void EmitStatus(StatusType status)
    {
        base.EmitStatus(status);
        string name = status.Name + ExceptionSuffix;
        var block = new ProjectionTypeBlock("class", name);
        block.Source.Add(Indent + Access + " sealed class " + name + " : Exception");
        block.Source.Add(Indent + "{");
        block.Source.Add(Indent + Indent + "internal " + name + "(" + status.ErrorName + " error)");
        block.Source.Add(Indent + Indent + Indent + ": base(error.ToString())");
        block.Source.Add(Indent + Indent + "{");
        block.Source.Add(Indent + Indent + Indent + "Error = error;");
        block.Source.Add(Indent + Indent + "}");
        block.Source.Add(string.Empty);
        block.Source.Add(Indent + Indent + "public " + status.ErrorName + " Error { get; }");
        block.Source.Add(Indent + "}");
        _blocks.Add(block);
    }

    private string Throw(StatusType status) =>
        "throw new " + status.Name + ExceptionSuffix + "(" + ApiName + ".To" + status.ErrorName + "(" + MaskedStatus(status) + "));";

    protected override IEnumerable<ProjectionMember> CloseMembers(OwnerInfo owner, FunctionShape release, StatusType status, string extra)
    {
        var body = new List<string>
        {
            "if (" + HandleName + " == null)",
            "{",
            Indent + "return;",
            "}",
            string.Empty,
        };
        IReadOnlyList<string> released = AfterRelease(owner);
        if (released.Count > 0)
        {
            body.Add("long cdReleased = (long)(nint)" + HandleName + ";");
        }

        if (owner.SlotTable.Length > 0)
        {
            body.AddRange(["try", "{", Indent + ReleaseCall(owner, extra) + ";", "}", "finally", "{", Indent + HandleName + " = null;", "}"]);
        }
        else
        {
            CallLines(body, "long " + StatusLocal + " = (long)", ReleaseCall(owner, extra));
            body.Add(HandleName + " = null;");
            body.Add("if (!(" + SuccessCondition(release, status, StatusLocal) + "))");
            body.Add("{");
            body.Add(Indent + Throw(status));
            body.Add("}");
        }
        if (released.Count > 0)
        {
            body.Add(string.Empty);
            body.AddRange(released);
        }

        var dispose = new List<string>
        {
            "try",
            "{",
            Indent + "Close();",
            "}",
            "catch (" + status.Name + ExceptionSuffix + ")",
            "{",
            "}",
        };
        return
        [
            new ProjectionMember(ReleaseKey(owner), "Close", string.Empty, "void", body, true),
            new ProjectionMember(ReleaseKey(owner), "Dispose", string.Empty, "void", dispose, true),
        ];
    }

    protected override string StatusBody(List<string> body, StatusResult result)
    {
        body.Add("if (!(" + result.Condition + "))");
        body.Add("{");
        foreach (string line in result.OnFailure)
        {
            body.Add(Indent + line);
        }

        body.Add(Indent + Throw(result.Status));
        body.Add("}");
        body.Add(string.Empty);
        body.AddRange(result.OnSuccess);
        if (result.ValueType == "Void")
        {
            return "void";
        }

        body.Add("return " + result.Value + ";");
        return result.ValueType;
    }

    protected override void CallLines(List<string> body, string declaration, string call)
    {
        if (!_callbacks)
        {
            body.Add(declaration + call + ";");
            return;
        }

        EmitCalls();
        body.Add(CallsName + ".Enter();");
        body.Add(declaration + call + ";");
        body.Add(CallsName + ".Leave();");
        body.Add(CallsName + ".Rethrow();");
    }

    protected override string Raw(TypeId type)
    {
        TypeNode node = _module.Types[type.Index];
        if (node.Kind != TypeKind.Fn)
        {
            return base.Raw(type);
        }

        SigNode sig = _module.Sigs[node.A];
        var parts = new List<string>();
        foreach (int encoded in _module.TypeLists[sig.Params.Index])
        {
            parts.Add(Raw(SigParam.Decode(encoded).Type));
        }

        parts.Add(Raw(sig.Return));
        return "delegate* unmanaged[Cdecl]<" + string.Join(", ", parts) + ">";
    }

    protected override string TextHelper(bool optional)
    {
        string name = optional ? "ToOptionalText" : "ToText";
        if (_helpers.Add(name))
        {
            _helperText.Append('\n').Append(Indent).Append(Indent).Append(optional
                ? "internal static string? ToOptionalText(byte* pointer) => Marshal.PtrToStringUTF8((nint)pointer);\n"
                : "internal static string ToText(byte* pointer) => Marshal.PtrToStringUTF8((nint)pointer) ?? \"\";\n");
        }

        return name;
    }

    protected override void TextParameter(ParamShape item, string local, List<string> visible, List<string> pre, List<string> args, List<string> fixes)
    {
        if (item.Role == ParamRole.TextArray)
        {
            EmitTexts();
            string texts = local + TextsSuffix;
            visible.Add("ReadOnlySpan<string> " + local);
            pre.Add("Span<byte> " + local + StackSuffix + " = stackalloc byte[" + TextStackBytes + "];");
            pre.Add("Span<nint> " + local + PointersSuffix + " = stackalloc nint[" + TextStackPointers + "];");
            pre.Add("using " + TextsName + " " + texts + " = new(" + local + ", " + local + StackSuffix + ", " + local + PointersSuffix + ");");
            fixes.Add("fixed (byte* " + local + BytesSuffix + " = " + texts + ".Bytes)");
            fixes.Add("fixed (nint* " + local + PinSuffix + " = " + texts + ".Point(" + local + BytesSuffix + "))");
            args.Add("(" + Raw(item.Type) + ")" + local + PinSuffix);
            return;
        }

        EmitText();
        bool sequence = item.Role == ParamRole.TextSequence;
        string variable = local + (sequence ? BytesSuffix : "Text");
        visible.Add("string" + (item.Optional ? "?" : string.Empty) + " " + local);
        pre.Add("Span<byte> " + local + StackSuffix + " = stackalloc byte[" + TextStackBytes + "];");
        pre.Add("using " + TextName + " " + variable + " = new(" + local + ", " + local + StackSuffix + ", " + (sequence ? "false" : "true") + ");");
        fixes.Add("fixed (byte* " + local + PinSuffix + " = " + variable + ")");
        args.Add("(" + Raw(item.Type) + ")" + local + PinSuffix);
    }

    protected override void TableSequenceParameter(ParamShape item, string local, List<string> visible, List<string> pre, List<string> args, List<string> fixes)
    {
        EmitPointerList();
        TableShape element = Analysis.Tables[item.Table];
        string list = local + "List";
        visible.Add("ReadOnlySpan<" + element.InterfaceName + "> " + local);
        pre.Add("Span<nint> " + local + StackSuffix + " = stackalloc nint[" + TextStackPointers + "];");
        pre.Add("using " + PointerListName + " " + list + " = new(" + local + ".Length, " + local + StackSuffix + ");");
        pre.Add("for (int cdIndex = 0; cdIndex < " + local + ".Length; cdIndex++)");
        pre.Add("{");
        pre.Add(Indent + list + ".Slots[cdIndex] = (nint)" + element.BridgeName + ".RawSelf(" + local + "[cdIndex]);");
        pre.Add("}");
        pre.Add(string.Empty);
        fixes.Add("fixed (nint* " + local + PinSuffix + " = " + list + ".Slots)");
        args.Add("(" + Raw(item.Type) + ")" + local + PinSuffix);
    }

    private void EmitPointerList() => Helper(PointerListName, """
        internal ref struct CdPointers
        {
            private nint[]? rented;

            public CdPointers(int length, Span<nint> stack)
            {
                rented = null;
                if (length > stack.Length)
                {
                    rented = ArrayPool<nint>.Shared.Rent(length);
                    stack = rented;
                }

                Slots = stack.Slice(0, length);
            }

            public Span<nint> Slots { get; }

            public void Dispose()
            {
                if (rented != null)
                {
                    ArrayPool<nint>.Shared.Return(rented);
                    rented = null;
                }
            }
        }

    """);

    protected override void CallbackParameter(FunctionShape shape, ParamShape item, string local, List<string> visible, List<string> pre, List<string> args, List<string> fixes)
    {
        if (item.Scope == CallbackScope.Copied)
        {
            string copiedDelegate = EmitDelegate(shape, item);
            visible.Add(copiedDelegate + " " + local);
            args.Add("&" + ApiName + "." + EmitCopiedTrampoline(shape, item, copiedDelegate));
            return;
        }

        if (item.Scope == CallbackScope.Once)
        {
            string onceDelegate = EmitDelegate(shape, item);
            visible.Add(onceDelegate + " " + local);
            string trampoline = EmitOnceTrampoline(shape, item, onceDelegate);
            args.Add("&" + ApiName + "." + trampoline);
            return;
        }

        string delegateName = EmitCallback(shape, item);
        visible.Add(Spelled(delegateName, item) + " " + local);
        if (item.Scope == CallbackScope.Replaced)
        {
            args.Add(local + " == null ? null : (" + Raw(item.Type) + ")&" + ApiName + "." + delegateName + TrampolineSuffix);
            return;
        }

        if (item.KeptPastCall)
        {
            EmitKept();
            pre.Add("nint " + local + HandleSuffix + " = " + KeptName + ".Hold(" + local + ");");
        }
        else
        {
            EmitHandle();
            string target = item.TypedTableCallbackParams > 0 ? delegateName + ErasureSuffix + "(" + local + ")" : local;
            pre.Add("using " + HandleTypeName + " " + local + HandleSuffix + " = new(" + target + ");");
        }

        args.Add("&" + ApiName + "." + delegateName + TrampolineSuffix);
    }

    protected override string ContextArgument(FunctionShape shape, ParamShape item)
    {
        ParamShape called = shape.Params[item.Callback];
        if (called.Scope == CallbackScope.Copied)
        {
            return "&" + Local(shape, called) + HandleSuffix;
        }

        return called.KeptPastCall ? "(void*)" + Local(shape, called) + HandleSuffix : Local(shape, called) + HandleSuffix + ".Context";
    }

    protected override string StructAddress(TypeId pointer, string expression, string local, List<string> fixes)
    {
        fixes.Add("fixed (" + Mapped(PointeeOf(pointer)) + "* " + local + PinSuffix + " = &Unsafe.AsRef(in " + expression + "))");
        return "(" + Raw(pointer) + ")" + local + PinSuffix;
    }

    protected override string PinElements(TypeId pointer, string span, string local, bool readOnly, List<string> fixes)
    {
        string element = ElementOf(pointer);
        fixes.Add("fixed (" + element + "* " + local + PinSuffix + " = " + span + ")");
        return ElementsToRaw(pointer, local + PinSuffix);
    }

    private void Helper(string name, string source)
    {
        if (!_helpers.Add(name))
        {
            return;
        }

        var block = new ProjectionTypeBlock("class", name) { Surfaced = false };
        block.Source.AddRange(source.TrimEnd('\n').Split('\n').Select(line => line.Length == 0 ? line : Indent + line));
        _blocks.Add(block);
    }

    private void EmitCalls() => Helper(CallsName, """
        internal static class CdCalls
        {
            [ThreadStatic]
            private static int depth;

            [ThreadStatic]
            private static ExceptionDispatchInfo? pending;

            public static void Enter()
            {
                depth++;
            }

            public static void Leave()
            {
                depth--;
            }

            public static void Caught(Exception exception)
            {
                if (depth == 0)
                {
                    Environment.FailFast(exception.Message, exception);
                }

                pending ??= ExceptionDispatchInfo.Capture(exception);
            }

            public static void Rethrow()
            {
                ExceptionDispatchInfo? caught = pending;
                if (caught != null)
                {
                    pending = null;
                    caught.Throw();
                }
            }
        }
        """);

    private void EmitTableValues()
    {
        List<TableShape> chosen = [.. Analysis.Tables.Where(table => table.Form is TableForm.Self or TableForm.Object)];
        var source = new StringBuilder("internal static unsafe class " + TableValuesName + "\n{\n");
        const string refusal = "throw new ArgumentException(typeof(T).Name + \" is not a table of the self or object form\");";
        source.Append("    public static T From<T>(void* pointer) where T : class\n    {\n");
        foreach (TableShape table in chosen)
        {
            source.Append("        if (typeof(T) == typeof(" + table.InterfaceName + "))\n        {\n            return (T)(object)" + table.BridgeName + ".FromRaw(pointer);\n        }\n\n");
        }

        source.Append("        " + refusal + "\n    }\n\n");
        source.Append("    public static void* To<T>(T value) where T : class\n    {\n");
        foreach (TableShape table in chosen)
        {
            source.Append("        if (typeof(T) == typeof(" + table.InterfaceName + "))\n        {\n            return " + table.BridgeName + ".RawSelf((" + table.InterfaceName + ")(object)value!);\n        }\n\n");
        }

        source.Append("        " + refusal + "\n    }\n}");
        Helper(TableValuesName, source.ToString());
    }

    private void EmitText() => Helper(TextName, """
        internal ref struct CdText
        {
            private byte[]? rented;
            private readonly bool absent;

            public CdText(string? text, Span<byte> stack, bool terminated)
            {
                absent = text == null;
                int count = text == null ? 0 : Encoding.UTF8.GetByteCount(text);
                int room = count + 1;
                Span<byte> target = stack;
                rented = null;
                if (room > stack.Length)
                {
                    rented = ArrayPool<byte>.Shared.Rent(room);
                    target = rented;
                }

                if (text != null)
                {
                    Encoding.UTF8.GetBytes(text, target);
                }

                target[count] = 0;
                Length = terminated ? room : count;
                Buffer = target;
            }

            private Span<byte> Buffer { get; }

            public int Length { get; }

            public ref byte GetPinnableReference()
            {
                if (absent)
                {
                    return ref Unsafe.NullRef<byte>();
                }

                return ref MemoryMarshal.GetReference(Buffer);
            }

            public void Dispose()
            {
                if (rented != null)
                {
                    ArrayPool<byte>.Shared.Return(rented);
                    rented = null;
                }
            }
        }
        """);

    private void EmitTexts() => Helper(TextsName, """
        internal unsafe ref struct CdTexts
        {
            private byte[]? rented;
            private nint[]? rentedPointers;
            private readonly Span<nint> pointers;
            private readonly ReadOnlySpan<string> texts;

            public CdTexts(ReadOnlySpan<string> source, Span<byte> stack, Span<nint> stackPointers)
            {
                texts = source;
                long room = 1;
                foreach (string text in source)
                {
                    room += Encoding.UTF8.GetByteCount(text) + 1;
                }

                Span<byte> target = stack;
                rented = null;
                if (room > stack.Length)
                {
                    rented = ArrayPool<byte>.Shared.Rent(checked((int)room));
                    target = rented;
                }

                Span<nint> slots = stackPointers;
                rentedPointers = null;
                if (source.Length > stackPointers.Length)
                {
                    rentedPointers = ArrayPool<nint>.Shared.Rent(source.Length);
                    slots = rentedPointers;
                }

                int used = 0;
                foreach (string text in source)
                {
                    used += Encoding.UTF8.GetBytes(text, target.Slice(used));
                    target[used++] = 0;
                }

                Bytes = target;
                pointers = slots.Slice(0, source.Length);
            }

            public Span<byte> Bytes { get; }

            public Span<nint> Point(byte* bytes)
            {
                int used = 0;
                for (int i = 0; i < texts.Length; i++)
                {
                    pointers[i] = (nint)(bytes + used);
                    used += Encoding.UTF8.GetByteCount(texts[i]) + 1;
                }

                return pointers;
            }

            public void Dispose()
            {
                if (rented != null)
                {
                    ArrayPool<byte>.Shared.Return(rented);
                    rented = null;
                }

                if (rentedPointers != null)
                {
                    ArrayPool<nint>.Shared.Return(rentedPointers);
                    rentedPointers = null;
                }
            }
        }
        """);

    private void EmitHandle() => Helper(HandleTypeName, """
        internal unsafe struct CdHandle : IDisposable
        {
            private GCHandle handle;

            public CdHandle(object target)
            {
                handle = GCHandle.Alloc(target);
            }

            public readonly void* Context => (void*)GCHandle.ToIntPtr(handle);

            public void Dispose()
            {
                handle.Free();
            }
        }
        """);
}
