using System.Globalization;
using System.Text;
using CDelta.Ir;

namespace CDelta.Projection.CSharp;

internal partial class ProjectionEmitter(ProjectionAnalysis analysis, ProjectionWriterOptions options)
{
    protected const string Indent = "    ";
    protected const string ApiName = "Api";
    protected const string HandleName = "Handle";
    protected const string UnknownName = "Unknown";
    protected const string StatusLocal = "status";
    protected const string RawLocal = "raw";
    protected const string DelegatePrefix = "delegate:";
    protected const string TrampolineSuffix = "Trampoline";
    protected const string ValueResultName = "ToResult";
    protected const string ContextLocal = "context";
    protected const string CallbackLocal = "callback";
    private const string CallbackAttribute = "[CCallback]";
    protected const string ArgumentPrefix = "arg";
    protected const string TypeParameter = "T";
    protected const string OutPrefix = "cdOut";
    protected const string UnmanagedConstraint = " where T : unmanaged";
    protected const string AddressType = "nint";
    private const string SizedSuffix = "Sized";
    private const string SizedWriterPrefix = "CdWrite";
    private const string SizedReturnPrefix = "CdSized";
    private const string ViewSuffix = "Refs";
    private const string ReadOnlyViewPrefix = "ReadOnly";

    protected virtual string TypedConstraint => " where T : struct";
    protected virtual string TypedTableConstraint => string.Empty;
    protected virtual string TypedTableMark => "[CTableValue] ";

    protected readonly ProjectionAnalysis Analysis = analysis;
    protected readonly ProjectionWriterOptions Options = options;
    protected readonly Module _module = analysis.Module;
    protected readonly List<(string Key, string Text, string Surface)> _apiMembers = [];
    protected readonly List<ProjectionTypeBlock> _blocks = [];
    protected readonly HashSet<string> _helpers = [];
    private Dictionary<(string Key, int Index), string>? _unalikeCallbackNames;
    protected readonly HashSet<string> _emitted = [];
    protected readonly StringBuilder _helperText = new();
    protected readonly HashSet<string> _flagsEnums = [];

    public ProjectionOutput Run()
    {
        Emit();
        string exports = EmitExports();
        return new ProjectionOutput(Source(), Surface(), exports);
    }

    protected virtual void Emit()
    {
        CollectFlags();
        foreach (ProjectionConstant constant in Analysis.Constants)
        {
            if (!Analysis.Options.Skip.Contains(constant.Name))
            {
                string name = Analysis.ConstantName(constant.Name);
                string text = Indent + Indent + "public const " + IntegerType(constant.CType, constant.Value) + " " + name + " = " + constant.Value.ToString(CultureInfo.InvariantCulture) + ";";
                _apiMembers.Add((constant.Name, text, name + " = " + constant.Value.ToString(CultureInfo.InvariantCulture)));
            }
        }

        foreach (string key in Analysis.Enums)
        {
            if (!Analysis.Options.Skip.Contains(key) && !Analysis.Options.ExternalEnums.ContainsKey(key) && !Analysis.Options.Unavailable.ContainsKey(key))
            {
                EmitEnum(key);
            }
        }

        foreach (StatusType status in Analysis.StatusTypes)
        {
            EmitStatus(status);
        }

        for (int i = 0; i < Analysis.Owners.Count; i++)
        {
            if (!Analysis.Options.Skip.Contains(Analysis.Owners[i].Key))
            {
                EmitOwner(i);
            }
        }

        EmitTables();
        EmitStructs();
        EmitStructMethods();
        EmitFunctions();
        RequireEveryFunctionEmitted();
    }

    protected void RequireEveryFunctionEmitted()
    {
        foreach (FunctionShape shape in Analysis.Functions)
        {
            if (shape.IsProjected && !shape.Release && !_emitted.Contains(shape.Key))
            {
                throw new InvalidOperationException("the projected function " + shape.Key + " is neither in the surface nor refused");
            }
        }
    }

    protected void CollectFlags()
    {
        foreach (FunctionShape shape in Analysis.Functions)
        {
            if (shape.ReturnEnumFlags)
            {
                _flagsEnums.Add(shape.ReturnEnumKey);
            }

            foreach (ParamShape item in shape.Params)
            {
                if (item.EnumFlags)
                {
                    _flagsEnums.Add(item.EnumKey);
                }
            }
        }

        foreach (string key in Analysis.Enums)
        {
            EnumDecl declaration = _module.Enums[_module.EnumsByKey[key].Index];
            if (new AnnotationSet(_module, declaration.Attributes).Has("ann.flags"))
            {
                _flagsEnums.Add(key);
            }
        }
    }

    protected virtual string Header()
    {
        var text = new StringBuilder("// <auto-generated> by cdc from C headers; changes are lost. </auto-generated>\n");
        if (Analysis.Tables.Count > 0 || Analysis.ContextTables.Count > 0 || _helpers.Any(h => h.StartsWith(CellSuffix + ":", StringComparison.Ordinal)))
        {
            text.Append("#pragma warning disable CS0649, CS8909\n");
        }

        text.Append("using CDelta;\nusing Std;\nusing System;\n");
        if (Analysis.Tables.Count > 0 || Analysis.ContextTables.Count > 0 || Analysis.StructMethods.Count > 0 || Analysis.Structs.Count > 0 || Analysis.Functions.Any(shape => shape.IsProjected && (shape.IsTyped || shape.IsTypedTable || shape.Return is ReturnRole.Ref or ReturnRole.View || shape.Params.Exists(item => item.View) || shape.Params.Exists(item => item.Role is ParamRole.Text or ParamRole.OptionalRef or ParamRole.TableSequence or ParamRole.TextInOut))) || _helpers.Any(h => h.StartsWith(DelegatePrefix, StringComparison.Ordinal) || h.StartsWith(CellSuffix + ":", StringComparison.Ordinal)) || _helperText.ToString().Contains("Unsafe.", StringComparison.Ordinal))
        {
            text.Append("using System.Runtime.CompilerServices;\n");
        }

        return text.ToString();
    }

    protected virtual IReadOnlyList<string> DocLines(string key) => [];

    protected virtual string Source()
    {
        var text = new StringBuilder();
        text.Append(Header());
        text.Append('\n');
        text.Append("namespace ").Append(Analysis.Namespace).Append("\n{\n");
        var order = new List<ProjectionTypeBlock>(_blocks);
        order.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
        text.Append(Indent).Append(Access).Append(" static unsafe class ").Append(ApiName).Append("\n").Append(Indent).Append("{\n");
        var members = new List<(string Key, string Text, string Surface)>(_apiMembers);
        members.Sort((a, b) => a.Key == b.Key ? string.CompareOrdinal(a.Surface, b.Surface) : string.CompareOrdinal(a.Key, b.Key));
        bool previousConstant = true;
        bool first = true;
        foreach ((string _, string member, string _) in members)
        {
            bool constant = member.StartsWith(Indent + Indent + "public const", StringComparison.Ordinal);
            if (!first && !(constant && previousConstant))
            {
                text.Append('\n');
            }

            text.Append(member).Append('\n');
            previousConstant = constant;
            first = false;
        }

        text.Append(_helperText);
        text.Append(Indent).Append("}\n");
        foreach (ProjectionTypeBlock block in order)
        {
            text.Append('\n');
            foreach (string line in block.Source)
            {
                text.Append(line).Append('\n');
            }
        }

        text.Append("}\n");
        return text.ToString();
    }

    protected string Surface()
    {
        var blocks = new List<(string Name, string Kind, List<string> Lines)>();
        var apiLines = new List<(string Key, string Line)>();
        foreach ((string key, string _, string surface) in _apiMembers)
        {
            if (surface.Length > 0)
            {
                apiLines.Add((key, surface));
            }
        }

        apiLines.Sort((a, b) => a.Key == b.Key ? string.CompareOrdinal(a.Line, b.Line) : string.CompareOrdinal(a.Key, b.Key));
        var api = new List<string>();
        foreach ((string _, string line) in apiLines)
        {
            api.Add(line);
        }

        blocks.Add((ApiName, "class", api));
        foreach (ProjectionTypeBlock block in _blocks)
        {
            if (block.Surfaced)
            {
                blocks.Add((block.Name, block.Kind, block.SurfaceLines));
            }
        }

        blocks.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
        var text = new StringBuilder();
        foreach ((string name, string kind, List<string> lines) in blocks)
        {
            text.Append(kind).Append(' ').Append(name).Append('\n');
            foreach (string line in lines)
            {
                text.Append("  ").Append(line).Append('\n');
            }
        }

        foreach (Refusal refusal in Analysis.Refusals)
        {
            text.Append("skip ").Append(refusal.Key).Append(": ").Append(refusal.Reason).Append('\n');
        }

        foreach (TableShape table in Analysis.Tables.Concat(Analysis.ContextTables))
        {
            foreach (SlotShape slot in table.Slots)
            {
                if (slot.ReverseRefusal.Length > 0 && !slot.LeftNull)
                {
                    text.Append("no implementation ").Append(table.Key).Append('.').Append(slot.Field).Append(": ").Append(slot.ReverseRefusal).Append('\n');
                }
            }
        }

        return text.ToString();
    }

    protected virtual void EmitEnum(string key)
    {
        EnumDecl declaration = _module.Enums[_module.EnumsByKey[key].Index];
        string name = Analysis.TypeName(key);
        var block = new ProjectionTypeBlock("enum", name);
        block.Source.AddRange(DocLines(key).Select(line => Indent + line));
        if (_flagsEnums.Contains(key))
        {
            block.Source.Add(Indent + "[Flags]");
        }

        block.Source.Add(Indent + Access + " enum " + name + " : " + Primitive(_module.Types[declaration.Underlying.Index].Kind));
        block.Source.Add(Indent + "{");
        for (int i = 0; i < declaration.Members.Count; i++)
        {
            EnumMember member = _module.EnumMembers[declaration.Members.Start + i];
            string memberName = Analysis.MemberName(key, _module.Text(member.Name));
            string value = member.Value.ToString(CultureInfo.InvariantCulture);
            block.Source.Add(Indent + Indent + memberName + " = " + value + ",");
            block.SurfaceLines.Add(memberName + " = " + value);
        }

        block.Source.Add(Indent + "}");
        _blocks.Add(block);
    }

    protected virtual void EmitStatus(StatusType status)
    {
        string underlying = status.FromEnum ? Primitive(_module.Types[status.Underlying.Index].Kind) : IntegerType(status.UnderlyingCType, 0);
        if (!status.FromEnum)
        {
            var block = new ProjectionTypeBlock("enum", status.Name);
            block.Source.Add(Indent + Access + " enum " + status.Name + " : " + underlying);
            block.Source.Add(Indent + "{");
            foreach (StatusMember member in status.Members)
            {
                string value = member.Value.ToString(CultureInfo.InvariantCulture);
                block.Source.Add(Indent + Indent + member.Name + " = " + value + ",");
                block.SurfaceLines.Add(member.Name + " = " + value);
            }

            block.Source.Add(Indent + "}");
            _blocks.Add(block);
        }

        var errors = new ProjectionTypeBlock("enum", status.ErrorName);
        errors.Source.Add(Indent + Access + " enum " + status.ErrorName + " : " + underlying);
        errors.Source.Add(Indent + "{");
        var named = new List<StatusMember>();
        var seenValues = new HashSet<Int128>();
        foreach (StatusMember member in status.Members)
        {
            if (member.Success || !seenValues.Add(member.Value))
            {
                continue;
            }

            named.Add(member);
            string value = member.Value.ToString(CultureInfo.InvariantCulture);
            errors.Source.Add(Indent + Indent + member.Name + " = " + value + ",");
            errors.SurfaceLines.Add(member.Name + " = " + value);
        }

        string unknown = UnknownValue(status.Members, underlying).ToString(CultureInfo.InvariantCulture);
        errors.Source.Add(Indent + Indent + UnknownName + " = " + unknown + ",");
        errors.SurfaceLines.Add(UnknownName + " = " + unknown);
        errors.Source.Add(Indent + "}");
        _blocks.Add(errors);
        var helper = new StringBuilder();
        helper.Append('\n').Append(Indent).Append(Indent).Append("internal static ").Append(status.ErrorName).Append(" To").Append(status.ErrorName).Append("(long code)\n");
        helper.Append(Indent).Append(Indent).Append("{\n");
        helper.Append(Indent).Append(Indent).Append(Indent).Append("switch (code)\n").Append(Indent).Append(Indent).Append(Indent).Append("{\n");
        var labelled = new HashSet<Int128>();
        foreach (StatusMember member in named)
        {
            if (!labelled.Add(member.Value))
            {
                continue;
            }

            helper.Append(Indent).Append(Indent).Append(Indent).Append(Indent).Append("case ").Append(member.Value.ToString(CultureInfo.InvariantCulture)).Append("L:\n");
            helper.Append(Indent).Append(Indent).Append(Indent).Append(Indent).Append(Indent).Append("return ").Append(status.ErrorName).Append('.').Append(member.Name).Append(";\n");
        }

        helper.Append(Indent).Append(Indent).Append(Indent).Append(Indent).Append("default:\n");
        helper.Append(Indent).Append(Indent).Append(Indent).Append(Indent).Append(Indent).Append("return ").Append(status.ErrorName).Append('.').Append(UnknownName).Append(";\n");
        helper.Append(Indent).Append(Indent).Append(Indent).Append("}\n").Append(Indent).Append(Indent).Append("}\n");
        _helperText.Append(helper);
    }

    protected static Int128 UnknownValue(IReadOnlyList<StatusMember> members, string underlying)
    {
        Int128 highest = -1;
        var used = new HashSet<Int128>();
        foreach (StatusMember member in members)
        {
            used.Add(member.Value);
            if (member.Value > highest)
            {
                highest = member.Value;
            }
        }

        Int128 candidate = highest + 1;
        if (candidate <= MaximumOf(underlying))
        {
            return candidate;
        }

        candidate = 0;
        while (used.Contains(candidate))
        {
            candidate++;
        }

        return candidate;
    }

    protected static Int128 MaximumOf(string type) => type switch
    {
        "sbyte" => sbyte.MaxValue,
        "byte" => byte.MaxValue,
        "short" => short.MaxValue,
        "ushort" => ushort.MaxValue,
        "int" => int.MaxValue,
        "uint" => uint.MaxValue,
        "long" => long.MaxValue,
        _ => ulong.MaxValue,
    };

    protected string OwnerName(int owner) => Analysis.OwnerName(owner);

    protected string OwnerValue(int owner, string pointer, string initializer = "") =>
        "new " + OwnerName(owner) + " { " + HandleName + " = " + pointer + initializer + " }";

    protected string RawOwnerPointer(int owner) => Raw(Analysis.Owners[owner].Key) + "*";

    protected string Access => Options.Accessibility == ProjectionAccessibility.Internal ? "internal" : "public";

    protected string Raw(string key) => Options.RawClass + "." + Identifier(key);

    protected void EmitOwner(int index)
    {
        OwnerInfo owner = Analysis.Owners[index];
        if (owner.ValueOwner)
        {
            EmitValueOwner(owner);
            return;
        }

        string name = OwnerName(index);
        var block = new ProjectionTypeBlock("struct", name);
        List<string> lines = block.Source;
        lines.AddRange(DocLines(owner.Key).Select(line => Indent + line));
        lines.Add(Indent + Access + " unsafe struct " + name + (owner.IsHandle ? string.Empty : " : IDisposable"));
        lines.Add(Indent + "{");
        lines.Add(Indent + Indent + "public " + RawOwnerPointer(index) + " " + HandleName + ";");
        lines.AddRange(CellFields(index).Select(field => Indent + Indent + "internal void* " + field + ";"));
        if (owner.SlotTable.Length > 0)
        {
            lines.Add(Indent + Indent + "public " + SourceTable(owner).InterfaceName + " " + SourceName + ";");
        }

        var members = new List<ProjectionMember>();
        if (!owner.IsHandle)
        {
            members.AddRange(ReleaseMembers(owner));
        }

        foreach (FunctionShape shape in Analysis.Functions)
        {
            if (shape.IsProjected && !shape.Release && shape.Receiver == index)
            {
                members.AddRange(Methods(shape));
            }
        }

        var surface = new List<(string Key, string Line)>();
        foreach (ProjectionMember member in members)
        {
            lines.Add(string.Empty);
            lines.AddRange(DocLines(member.Key).Select(line => Indent + Indent + line));
            if (member.Allocates)
            {
                lines.Add(Indent + Indent + AllocationAttribute);
            }

            lines.Add(Indent + Indent + (owner.IsHandle ? "public readonly " : "public ") + member.Return + " " + Declared(member) + "(" + member.Parameters + ")" + member.Constraint);
            lines.Add(Indent + Indent + "{");
            foreach (string bodyLine in member.Body)
            {
                lines.Add(bodyLine.Length == 0 ? string.Empty : Indent + Indent + Indent + bodyLine);
            }

            lines.Add(Indent + Indent + "}");
            surface.Add((member.Key, member.Name + "(" + SurfaceParameters(member.Parameters) + ") -> " + member.Return));
        }

        surface.Sort((a, b) => a.Key == b.Key ? string.CompareOrdinal(a.Line, b.Line) : string.CompareOrdinal(a.Key, b.Key));
        foreach ((string _, string line) in surface)
        {
            block.SurfaceLines.Add(line);
        }

        lines.Add(Indent + "}");
        _blocks.Add(block);
    }

    private IEnumerable<(FunctionShape Shape, ParamShape Item)> HeldBy(int owner)
    {
        foreach (FunctionShape shape in Analysis.Functions.Where(shape => shape.IsProjected && !shape.Release))
        {
            foreach (ParamShape item in shape.Params.Where(item => item.Role == ParamRole.Callback && item.Holder != ParamShape.None))
            {
                int holding = item.Holder == ParamShape.Returned ? shape.ReturnOwner : shape.Params[item.Holder].Role == ParamRole.Receiver ? shape.Receiver : shape.Params[item.Holder].Owner;
                if (holding == owner)
                {
                    yield return (shape, item);
                }
            }
        }
    }

    protected virtual IEnumerable<string> CellFields(int owner)
    {
        List<(FunctionShape Shape, ParamShape Item)> held = [.. HeldBy(owner)];
        IEnumerable<string> replaced = held.Where(entry => entry.Item.Scope == CallbackScope.Replaced).Select(entry => "_" + CellName(entry.Shape, entry.Item.Context)).Distinct();
        return held.Exists(entry => entry.Item.Scope != CallbackScope.Replaced) ? [OwnerCells, .. replaced] : [.. replaced];
    }

    private List<string> FreedCells(OwnerInfo owner)
    {
        var lines = new List<string>();
        foreach (string field in CellFields(Analysis.Owners.IndexOf(owner)))
        {
            if (field == OwnerCells)
            {
                lines.Add("CallbackCells.FreeChain(ref " + field + ");");
            }
            else
            {
                lines.Add("CallbackCells.Free(" + field + ");");
                lines.Add(field + " = null;");
            }
        }

        return lines;
    }

    private List<ProjectionMember> ReleaseMembers(OwnerInfo owner)
    {
        FunctionShape release = ReleaseShape(owner);
        bool closes = release.Return == ReturnRole.Status;
        string extra = ReleaseArguments(release);
        var members = new List<ProjectionMember>();
        if (closes)
        {
            StatusType status = Analysis.StatusTypes[release.Status];
            members.AddRange(CloseMembers(owner, release, status, extra));
        }
        else
        {
            var body = new List<string>
            {
                "if (" + HandleName + " != null)",
                "{",
                Indent + ReleaseCall(owner, extra) + ";",
                Indent + HandleName + " = null;",
                "}",
            };
            IReadOnlyList<string> released = AfterRelease(owner);
            if (released.Count > 0)
            {
                body.Insert(2, Indent + "long cdReleased = (long)(nint)" + HandleName + ";");
                body.InsertRange(body.Count - 1, released.Select(line => Indent + line));
            }
            body.AddRange(FreedCells(owner));
            members.Add(new ProjectionMember(ReleaseKey(owner), "Dispose", string.Empty, "void", body, true));
        }

        return members;
    }

    protected virtual IEnumerable<ProjectionMember> CloseMembers(OwnerInfo owner, FunctionShape release, StatusType status, string extra)
    {
        List<string> body =
        [
            "if (" + HandleName + " == null)",
            "{",
            .. FreedCells(owner).Select(line => Indent + line),
            Indent + "return default;",
            "}",
            string.Empty,
        ];
        if (owner.SlotTable.Length > 0)
        {
            body.AddRange(
            [
                "var " + ResultLocal + " = " + ReleaseCall(owner, extra) + ";",
                HandleName + " = null;",
                .. FreedCells(owner),
                "if (" + ResultLocal + ".IsError)",
                "{",
                Indent + "return " + ResultLocal + ".Error;",
                "}",
                string.Empty,
                "return default;",
            ]);
        }
        else
        {
            body.AddRange(
            [
                "long " + StatusLocal + " = (long)" + ReleaseCall(owner, extra) + ";",
                HandleName + " = null;",
                .. FreedCells(owner),
                "if (" + SuccessCondition(release, status, StatusLocal) + ")",
                "{",
                Indent + "return default;",
                "}",
                string.Empty,
                "return " + ApiName + ".To" + status.ErrorName + "(" + MaskedStatus(status) + ");",
            ]);
        }

        return
        [
            new ProjectionMember(ReleaseKey(owner), "Close", string.Empty, "Result<Void, " + status.ErrorName + ">", body, true),
            new ProjectionMember(ReleaseKey(owner), "Dispose", string.Empty, "void", ["_ = Close();"], true),
        ];
    }

    protected void EmitValueOwner(OwnerInfo owner)
    {
        string raw = Raw(owner.Key);
        var text = new StringBuilder();
        text.Append(Indent).Append(Indent).Append("extension(").Append(raw).Append(" self)\n").Append(Indent).Append(Indent).Append("{\n");
        text.Append(Indent).Append(Indent).Append(Indent).Append("public void Dispose()\n").Append(Indent).Append(Indent).Append(Indent).Append("{\n");
        text.Append(Indent).Append(Indent).Append(Indent).Append(Indent).Append("self.").Append(Identifier(owner.Release)).Append("(self.").Append(Identifier(owner.ValueField)).Append(");\n");
        text.Append(Indent).Append(Indent).Append(Indent).Append("}\n").Append(Indent).Append(Indent).Append("}\n");
        _apiMembers.Add((owner.Key, text.ToString().TrimEnd('\n'), "Dispose(this " + raw + " value) -> void"));
    }

    protected const string AllocationAttribute = "[AllocationPanic]";

    protected const string SourceName = "Source";

    protected string SourceValue { get; set; } = string.Empty;

    private string SourceInitializer(int owner) => Analysis.Owners[owner].SlotTable.Length > 0 ? ", " + SourceName + " = " + SourceValue : string.Empty;

    protected TableShape SourceTable(OwnerInfo owner) => Analysis.Tables[Analysis.TableOf(owner.SlotTable)];

    private SlotShape ReleaseSlot(OwnerInfo owner) => SourceTable(owner).Slots.First(slot => slot.Field == owner.Release);

    protected FunctionShape ReleaseShape(OwnerInfo owner) => owner.SlotTable.Length > 0 ? ReleaseSlot(owner).Shape : ShapeOf(owner.Release);

    protected static string ReleaseKey(OwnerInfo owner) => owner.SlotTable.Length > 0 ? owner.SlotTable + "." + owner.Release : owner.Release;

    protected string ReleaseCall(OwnerInfo owner, string extra) => owner.SlotTable.Length > 0
        ? SourceName + "." + ReleaseSlot(owner).Method + "(this)"
        : Options.RawClass + "." + Identifier(owner.Release) + "(" + HandleName + extra + ")";

    protected string ReleaseArguments(FunctionShape release)
    {
        var text = new StringBuilder();
        for (int i = 1; i < release.Params.Count; i++)
        {
            text.Append(", default");
        }

        return text.ToString();
    }

    protected FunctionShape ShapeOf(string key)
    {
        foreach (FunctionShape shape in Analysis.Functions)
        {
            if (shape.Key == key)
            {
                return shape;
            }
        }

        throw new InvalidOperationException("the release function " + key + " is not in the analysis");
    }

    protected void EmitFunctions()
    {
        foreach (FunctionShape shape in Analysis.Functions)
        {
            if (!shape.IsProjected || shape.Release || shape.Receiver >= 0)
            {
                continue;
            }

            foreach (ProjectionMember member in Methods(shape))
            {
                var text = new StringBuilder();
                foreach (string line in DocLines(member.Key))
                {
                    text.Append(Indent).Append(Indent).Append(line).Append('\n');
                }

                if (member.Allocates)
                {
                    text.Append(Indent).Append(Indent).Append(AllocationAttribute).Append('\n');
                }

                text.Append(Indent).Append(Indent).Append("public static ").Append(member.Return).Append(' ').Append(Declared(member)).Append('(').Append(member.Parameters).Append(')').Append(member.Constraint).Append('\n');
                text.Append(Indent).Append(Indent).Append("{\n");
                foreach (string line in member.Body)
                {
                    text.Append(line.Length == 0 ? string.Empty : Indent + Indent + Indent + line).Append('\n');
                }

                text.Append(Indent).Append(Indent).Append('}');
                _apiMembers.Add((member.Key, text.ToString(), member.Name + "(" + SurfaceParameters(member.Parameters) + ") -> " + member.Return));
            }
        }
    }

    protected string Declared(ProjectionMember member) =>
        member.Name.EndsWith("<" + TypeParameter + ">", StringComparison.Ordinal) && member.Constraint == TypedTableConstraint
            ? member.Name[..^(TypeParameter.Length + 1)] + TypedTableMark + TypeParameter + ">"
            : member.Name;

    protected static string SurfaceParameters(string parameters)
    {
        var text = new StringBuilder();
        int depth = 0;
        int start = 0;
        var parts = new List<string>();
        for (int i = 0; i < parameters.Length; i++)
        {
            char c = parameters[i];
            if (c == '<')
            {
                depth++;
            }
            else if (c == '>')
            {
                depth--;
            }
            else if (c == ',' && depth == 0)
            {
                parts.Add(parameters[start..i].Trim());
                start = i + 1;
            }
        }

        if (parameters.Trim().Length > 0)
        {
            parts.Add(parameters[start..].Trim());
        }

        for (int i = 0; i < parts.Count; i++)
        {
            string part = parts[i];
            int equals = part.IndexOf(" = ", StringComparison.Ordinal);
            text.Append(i > 0 ? ", " : string.Empty).Append(equals >= 0 ? part[..equals] : part);
        }

        return text.ToString();
    }

    protected string MaskedStatus(StatusType status) =>
        status.HasMask ? "(" + StatusLocal + " & " + status.Mask.ToString(CultureInfo.InvariantCulture) + "L)" : StatusLocal;

    protected string SuccessCondition(FunctionShape shape, StatusType status, string local, Int128? extra = null) =>
        SuccessCondition(shape.Successes, shape.StatusNonNegative, status.HasMask ? status.Mask : null, local, extra);

    private static string SuccessCondition(IReadOnlyList<Int128> successes, bool nonNegative, Int128? mask, string local, Int128? extra)
    {
        string value = mask is { } bits ? "(" + local + " & " + bits.ToString(CultureInfo.InvariantCulture) + "L)" : local;
        var tests = new List<string>();
        foreach (Int128 success in successes)
        {
            tests.Add(value + " == " + success.ToString(CultureInfo.InvariantCulture) + "L");
        }

        if (extra is { } incomplete)
        {
            tests.Add(value + " == " + incomplete.ToString(CultureInfo.InvariantCulture) + "L");
        }

        if (nonNegative)
        {
            tests.Add(value + " >= 0L");
        }

        return tests.Count == 0 ? "false" : string.Join(" || ", tests);
    }

    protected string RawCall(FunctionShape shape, List<string> args) =>
        Options.RawClass + "." + Identifier(shape.Key) + "(" + string.Join(", ", args) + ")";

    protected virtual List<ProjectionMember> Methods(FunctionShape shape)
    {
        _emitted.Add(shape.Key);
        var result = new List<ProjectionMember>();
        string name = Analysis.FunctionName(shape.Key);
        if (shape.EnumerateCount >= 0)
        {
            result.Add(Build(shape, name + "Count", EnumerateMode.Count));
            result.Add(Build(shape, name, EnumerateMode.Items));
        }
        else
        {
            result.Add(Build(shape, name, EnumerateMode.None));
        }

        return result;
    }

    protected enum EnumerateMode
    {
        None,
        Count,
        Items,
    }

    protected virtual ProjectionMember Build(FunctionShape shape, string name, EnumerateMode mode, SlotCall? slot = null)
    {
        var pre = new List<string>();
        var fixes = new List<string>();
        var args = new List<string>();
        var visible = new List<string>();
        var afterCall = new List<string>();
        var onSuccess = new List<string>();
        var onFailure = new List<string>();
        _holderInitializers.Clear();
        _ownedResults.Clear();
        _returnedChain = string.Empty;
        _allocates = false;
        string? producedExpression = null;
        string? producedType = null;
        int foldedOut = -1;
        StatusType? status = shape.Return == ReturnRole.Status ? Analysis.StatusTypes[shape.Status] : null;
        bool oneSuccess = status is not null && shape.Successes.Count == 1 && !shape.StatusNonNegative;
        int outCount = 0;
        int outIndex = -1;
        foreach (ParamShape item in shape.Params)
        {
            if (item.Role == ParamRole.Out)
            {
                outCount++;
                outIndex = item.Index;
            }
        }

        if (oneSuccess && outCount == 1 && shape.EnumerateCount < 0 && !shape.Params[outIndex].PointerOut)
        {
            foldedOut = outIndex;
        }

        string? countType = null;
        string? itemType = null;
        foreach (ParamShape item in shape.Params)
        {
            string local = Local(shape, item);
            switch (item.Role)
            {
                case ParamRole.Receiver:
                    args.Add(HandleName);
                    if (item.Consumes)
                    {
                        afterCall.Add(HandleName + " = null;");
                    }

                    break;
                case ParamRole.Count when item.Index == shape.EnumerateCount:
                    countType = Raw(PointeeOf(item.Type));
                    pre.Add(countType + " " + local + "Raw = " + (mode == EnumerateMode.Items ? ToCount(countType, Local(shape, shape.Params[shape.EnumerateItems]) + ".Length") : ToCount(countType, "0")) + ";");
                    args.Add("&" + local + "Raw");
                    break;
                case ParamRole.Sequence when item.Index == shape.EnumerateItems:
                    itemType = ElementOf(item.Type);
                    if (mode == EnumerateMode.Items)
                    {
                        visible.Add("Span<" + itemType + "> " + local);
                        args.Add(PinElements(item.Type, local, local, false, fixes));
                    }
                    else
                    {
                        args.Add("null");
                    }

                    break;
                case ParamRole.Count:
                case ParamRole.Written:
                    SequenceCounter(shape, item, pre, args);
                    break;
                case ParamRole.ReturnCount:
                    pre.Add(Raw(PointeeOf(item.Type)) + " " + local + "Raw = default;");
                    args.Add("&" + local + "Raw");
                    break;
                case ParamRole.Plain when item.Sized:
                    visible.Add(Mapped(item.Type) + " " + local);
                    pre.Add(Raw(item.Type) + " " + local + SizedSuffix + " = " + ToRaw(item.Type, local) + ";");
                    pre.AddRange(SizeLines(item.Type, local + SizedSuffix, 0));
                    args.Add(local + SizedSuffix);
                    break;
                case ParamRole.Plain when ChainsInto(shape, item):
                    visible.Add("ref " + OwnerName(item.Owner) + " " + local);
                    args.Add(local + "." + HandleName);
                    break;
                case ParamRole.Plain:
                    PlainParam(shape, item, local, visible, args);
                    break;
                case ParamRole.Text or ParamRole.TextSequence or ParamRole.TextArray:
                    TextParameter(item, local, visible, pre, args, fixes);
                    break;
                case ParamRole.TableSequence:
                    TableSequenceParameter(item, local, visible, pre, args, fixes);
                    break;
                case ParamRole.Sequence when item.Lent && LentSequence(item, local, visible, pre, args):
                    break;
                case ParamRole.Sequence:
                    string element = ElementOf(item.Type);
                    bool readOnly = item.ConstPointee;
                    visible.Add((readOnly ? "ReadOnlySpan<" : "Span<") + element + "> " + local);
                    args.Add(PinElements(item.Type, local, local, readOnly, fixes));
                    ParamShape counter = shape.Params[item.Count];
                    if (counter.Type.Index >= 0 && _module.Types[counter.Type.Index].Kind == TypeKind.Ptr)
                    {
                        producedExpression = local + ".Slice(0, " + FromCount(Raw(PointeeOf(counter.Type)), Local(shape, counter) + "Raw") + ")";
                        producedType = (readOnly ? "ReadOnlySpan<" : "Span<") + element + ">";
                    }
                    else if (item.Written >= 0)
                    {
                        producedExpression = local + ".Slice(0, " + FromCount(Raw(PointeeOf(shape.Params[item.Written].Type)), Local(shape, shape.Params[item.Written]) + "Raw") + ")";
                        producedType = (readOnly ? "ReadOnlySpan<" : "Span<") + element + ">";
                    }

                    break;
                case ParamRole.InOut:
                    string inoutType = IsMappedValue(PointeeOf(item.Type)) ? Mapped(PointeeOf(item.Type)) : Projected(PointeeOf(item.Type));
                    visible.Add("ref " + inoutType + " " + local);
                    if (IsProjectedStruct(PointeeOf(item.Type)))
                    {
                        args.Add(StructAddress(item.Type, local, local, fixes));
                        break;
                    }

                    fixes.Add("fixed (" + (IsMappedValue(PointeeOf(item.Type)) ? inoutType : Raw(PointeeOf(item.Type))) + "* " + local + "Pin = &" + local + ")");
                    args.Add(ToRaw(item.Type, local + "Pin"));
                    break;
                case ParamRole.TextInOut:
                    visible.Add("ref CString " + local);
                    args.Add("(" + Raw(item.Type) + ")Unsafe.AsPointer(ref " + local + ")");
                    break;
                case ParamRole.Callback:
                    CallbackParameter(shape, item, local, visible, pre, args, fixes);
                    break;
                case ParamRole.Tagged:
                    string structType = Raw(PointeeOf(item.Type));
                    visible.Add("in " + Mapped(PointeeOf(item.Type)) + " " + local);
                    pre.Add(structType + " " + local + "Tagged = " + ToRaw(PointeeOf(item.Type), local) + ";");
                    pre.Add(local + "Tagged." + Identifier(item.TagField) + " = " + TagValue(PointeeOf(item.Type), item) + ";");
                    if (item.Sized)
                    {
                        pre.AddRange(SizeLines(PointeeOf(item.Type), local + "Tagged", 0));
                    }

                    args.Add("&" + local + "Tagged");
                    break;
                case ParamRole.Typed:
                    visible.Add((item.ConstPointee ? "in " : "ref ") + ChosenType(item) + " " + local);
                    args.Add("Unsafe.AsPointer(in " + local + ")");
                    break;
                case ParamRole.TypedTable:
                    visible.Add(TypeParameter + " " + local);
                    args.Add(TypedTablePointer(local));
                    break;
                case ParamRole.ConstRef when item.Sized:
                    visible.Add("in " + Mapped(PointeeOf(item.Type)) + " " + local);
                    pre.Add(Raw(PointeeOf(item.Type)) + " " + local + SizedSuffix + " = " + ToRaw(PointeeOf(item.Type), local) + ";");
                    pre.AddRange(SizeLines(PointeeOf(item.Type), local + SizedSuffix, 0));
                    args.Add("&" + local + SizedSuffix);
                    break;
                case ParamRole.OptionalRef when item.Sized:
                    string sizedStruct = Mapped(PointeeOf(item.Type));
                    visible.Add(sizedStruct + "? " + local + (item.Default is null ? string.Empty : " = default"));
                    pre.Add(Raw(PointeeOf(item.Type)) + " " + local + SizedSuffix + " = " + local + ".HasValue ? " + ToRaw(PointeeOf(item.Type), local + ".Value") + " : default;");
                    pre.AddRange(SizeLines(PointeeOf(item.Type), local + SizedSuffix, 0));
                    args.Add(local + ".HasValue ? &" + local + SizedSuffix + " : null");
                    break;
                case ParamRole.ConstRef:
                    string constStruct = Mapped(PointeeOf(item.Type));
                    visible.Add("in " + constStruct + " " + local);
                    if (IsProjectedStruct(PointeeOf(item.Type)))
                    {
                        args.Add(StructAddress(item.Type, local, local, fixes));
                        break;
                    }

                    fixes.Add("fixed (" + constStruct + "* " + local + "Pin = &" + local + ")");
                    args.Add(ToRaw(item.Type, local + "Pin"));
                    break;
                case ParamRole.OptionalRef:
                    string optionalStruct = Mapped(PointeeOf(item.Type));
                    string copy = local + "Copy";
                    visible.Add(optionalStruct + "? " + local + (item.Default is null ? string.Empty : " = default"));
                    pre.Add(optionalStruct + " " + copy + " = " + local + ".HasValue ? " + local + ".Value : default;");
                    args.Add(local + ".HasValue ? (" + Raw(item.Type) + ")Unsafe.AsPointer(ref " + copy + ") : null");
                    break;
                case ParamRole.Dropped:
                    args.Add(DefaultValue(item.Default!.Value, Raw(item.Type)));
                    break;
                case ParamRole.Context:
                    args.Add(ContextArgument(shape, item));
                    break;
                case ParamRole.ContextSize:
                    args.Add(CopiedSize(shape, item));
                    break;
                case ParamRole.Out:
                    OutParam(shape, item, local, item.Index == foldedOut, visible, pre, args, fixes, onSuccess, onFailure);
                    break;
                case ParamRole.Object:
                    args.Add(slot!.ObjectArgument(item));
                    break;
                case ParamRole.Table:
                    TableShape table = Analysis.Tables[item.Table];
                    visible.Add(table.InterfaceName + " " + local);
                    args.Add("(" + Raw(item.Type) + ")" + TableArgument(table, local));
                    break;
                case ParamRole.TableContext:
                    TableShape contextTable = Analysis.Tables[shape.Params[item.Callback].Table];
                    args.Add("(" + Raw(item.Type) + ")" + ContextSelf(contextTable, Local(shape, shape.Params[item.Callback])));
                    break;
            }
        }

        KeepCallbacks(shape, slot is not null, visible, pre, onSuccess, onFailure);
        var body = new List<string>();
        string call = slot is null ? RawCall(shape, args) : slot.Call(args);
        int folding = _ownedResults.Count == 1 && foldedOut < 0 && producedExpression is null && mode == EnumerateMode.None ? 0 : -1;
        bool plainVoid = _module.Types[shape.RawReturn.Index].Kind is TypeKind.Void or TypeKind.NoReturn;
        if (folding == 0 && (status is { } && oneSuccess || status is null && plainVoid))
        {
            producedExpression = _ownedResults[0].Value;
            producedType = _ownedResults[0].Type;
        }
        else
        {
            folding = -1;
        }

        for (int i = folding + 1; i < _ownedResults.Count; i++)
        {
            (string type, string owned, string value) = _ownedResults[i];
            visible.Add("out " + type + " " + owned);
            onSuccess.Add(owned + " = " + value + ";");
            onFailure.Add(owned + " = null;");
        }
        string rawReturn = Raw(shape.RawReturn);
        bool voidReturn = _module.Types[shape.RawReturn.Index].Kind is TypeKind.Void or TypeKind.NoReturn;
        string returnType;
        if (status is { } statusType)
        {
            string valueType;
            if (mode == EnumerateMode.Count)
            {
                valueType = countType!;
                producedExpression = Local(shape, shape.Params[shape.EnumerateCount]) + "Raw";
            }
            else if (mode == EnumerateMode.Items)
            {
                valueType = "Span<" + itemType + ">";
                producedExpression = Local(shape, shape.Params[shape.EnumerateItems]) + ".Slice(0, " + FromCount(countType!, Local(shape, shape.Params[shape.EnumerateCount]) + "Raw") + ")";
            }
            else if (!oneSuccess)
            {
                valueType = statusType.Name;
                producedExpression = "(" + statusType.Name + ")(" + Primitive(StatusUnderlying(statusType)) + ")" + StatusLocal;
            }
            else if (foldedOut >= 0)
            {
                valueType = OutType(shape.Params[foldedOut]);
                producedExpression = OutValue(shape, shape.Params[foldedOut]);
            }
            else if (producedExpression is not null)
            {
                valueType = producedType!;
            }
            else
            {
                valueType = "Void";
                producedExpression = "default";
            }

            string condition = SuccessCondition(shape, statusType, StatusLocal, mode == EnumerateMode.Items ? shape.EnumerateIncomplete : null);
            CallLines(body, rawReturn + " " + RawLocal + " = ", call);
            body.Add("long " + StatusLocal + " = (long)" + RawLocal + ";");
            body.AddRange(afterCall);
            returnType = StatusBody(body, new StatusResult(shape, statusType, condition, valueType, producedExpression!, foldedOut, onSuccess, onFailure));
        }
        else if (mode != EnumerateMode.None)
        {
            string count = Local(shape, shape.Params[shape.EnumerateCount]) + "Raw";
            returnType = mode == EnumerateMode.Count ? countType! : "Span<" + itemType + ">";
            CallLines(body, string.Empty, call);
            body.Add("return " + (mode == EnumerateMode.Count ? count : Local(shape, shape.Params[shape.EnumerateItems]) + ".Slice(0, " + FromCount(countType!, count) + ")") + ";");
        }
        else if (producedExpression is not null)
        {
            returnType = producedType!;
            CallLines(body, string.Empty, call);
            body.AddRange(afterCall);
            body.AddRange(onSuccess);
            body.Add("return " + producedExpression + ";");
        }
        else
        {
            returnType = ReturnType(shape, voidReturn);
            CallLines(body, voidReturn ? string.Empty : rawReturn + " " + RawLocal + " = ", call);
            body.AddRange(afterCall);
            body.AddRange(onSuccess);
            if (!voidReturn)
            {
                ReturnConversion(shape, body);
            }
        }

        var lines = new List<string>(pre);
        if (pre.Count > 0)
        {
            lines.Add(string.Empty);
        }

        int depth = 0;
        foreach (string fix in fixes)
        {
            lines.Add(new string(' ', depth * Indent.Length) + fix);
            lines.Add(new string(' ', depth * Indent.Length) + "{");
            depth++;
        }

        foreach (string line in body)
        {
            lines.Add(line.Length == 0 ? string.Empty : new string(' ', depth * Indent.Length) + line);
        }

        while (depth > 0)
        {
            depth--;
            lines.Add(new string(' ', depth * Indent.Length) + "}");
        }

        return new ProjectionMember(shape.Key, shape.IsTyped || shape.IsTypedTable ? name + "<" + TypeParameter + ">" : name, string.Join(", ", visible), returnType, lines, shape.Receiver >= 0, shape.Params.Exists(item => item.TypedOut && !item.Bytes) ? UnmanagedConstraint : shape.IsTyped ? TypedConstraint : shape.IsTypedTable ? TypedTableConstraint : string.Empty, _allocates);
    }

    protected virtual bool LentSequence(ParamShape item, string local, List<string> visible, List<string> pre, List<string> args) => false;

    protected virtual bool ChainsInto(FunctionShape shape, ParamShape item) =>
        shape.Params.Exists(callback => callback.Role == ParamRole.Callback && callback.Holder == item.Index && callback.Scope == CallbackScope.Kept);

    protected virtual IReadOnlyList<string> AfterRelease(OwnerInfo owner) => [];

    protected virtual void CallLines(List<string> body, string declaration, string call) => body.Add(declaration + call + ";");

    protected virtual string StatusBody(List<string> body, StatusResult result)
    {
        string error = result.Status.ErrorName;
        body.Add("if (" + result.Condition + ")");
        body.Add("{");
        foreach (string line in result.OnSuccess)
        {
            body.Add(Indent + line);
        }

        body.Add(Indent + "return " + (result.FoldedOut >= 0 && IsTableValue(result.Shape.Params[result.FoldedOut]) ? ValueResult(result.Value, result.ValueType, error) : result.Value) + ";");
        body.Add("}");
        body.Add(string.Empty);
        body.AddRange(result.OnFailure);
        body.Add("return " + ApiName + ".To" + error + "(" + MaskedStatus(result.Status) + ");");
        return "Result<" + result.ValueType + ", " + error + ">";
    }

    private static bool IsTableValue(ParamShape item) => item.Table >= 0 || item.TypedTable;

    protected virtual string TypedTablePointer(string expression) => "(void*)Unsafe.BitCast<" + TypeParameter + ", nint>(" + expression + ")";

    protected virtual string TypedTableValue(string pointer) => "Unsafe.BitCast<nint, " + TypeParameter + ">((nint)" + pointer + ")";

    protected string SequenceType(ParamShape item) =>
        (item.ConstPointee ? "ReadOnlySpan<" : "Span<") + Analysis.Tables[item.Table].InterfaceName + ">";

    protected virtual void TableSequenceParameter(ParamShape item, string local, List<string> visible, List<string> pre, List<string> args, List<string> fixes)
    {
        visible.Add(SequenceType(item) + " " + local);
        args.Add("(" + Raw(item.Type) + ")Unsafe.AsPointer(in " + local + ".GetPinnableReference())");
    }

    private static string CStringAddress(string value) => "(byte*)Unsafe.BitCast<CString, nint>(" + value + ")";

    private static string CStringValue(string address) => "Unsafe.BitCast<nint, CString>((nint)" + address + ")";

    protected virtual void TextParameter(ParamShape item, string local, List<string> visible, List<string> pre, List<string> args, List<string> fixes)
    {
        switch (item.Role)
        {
            case ParamRole.Text:
                string optionalText = item.Optional ? "?" : string.Empty;
                visible.Add("CString" + optionalText + " " + local);
                args.Add(item.Optional ? local + ".HasValue ? " + CStringAddress(local + ".Value") + " : null" : CStringAddress(local));
                break;
            case ParamRole.TextSequence:
                visible.Add("string " + local);
                pre.Add("ReadOnlySpan<byte> " + local + "Bytes = " + local + ";");
                fixes.Add("fixed (byte* " + local + "Pin = " + local + "Bytes)");
                args.Add(local + "Pin");
                break;
            default:
                visible.Add((item.ConstPointee ? "ReadOnlySpan<" : "Span<") + "CString> " + local);
                fixes.Add("fixed (CString* " + local + "Pin = " + local + ")");
                args.Add("(" + Raw(item.Type) + ")" + local + "Pin");
                break;
        }
    }

    protected string OptionalValue(ParamShape item, string name) =>
        name + " == null ? null : (" + Mapped(PointeeOf(item.Type)) + "?)*" + ToMapped(item.Type, name);

    protected string CallbackName(FunctionShape shape, ParamShape item)
    {
        if (!SharesTypedefName(item))
        {
            return UntypedCallbackName(shape, item);
        }

        _unalikeCallbackNames ??= NameUnalikeCallbacks();
        return _unalikeCallbackNames.GetValueOrDefault((shape.Key, item.Index)) ?? Analysis.TypeName(item.Typedef);
    }

    private static bool SharesTypedefName(ParamShape item) => item.Typedef.Length > 0 && !item.Annotated;

    private string UntypedCallbackName(FunctionShape shape, ParamShape item) =>
        CallbackOwner(shape) + Capitalize(Analysis.ParameterName(shape.Key, item.Name, item.Index));

    private Dictionary<(string Key, int Index), string> NameUnalikeCallbacks()
    {
        IEnumerable<FunctionShape> shapes = Analysis.Functions.Where(shape => shape.IsProjected && !shape.Release)
            .Concat(Analysis.Tables.Concat(Analysis.ContextTables).SelectMany(table => table.Slots).Select(slot => slot.Shape))
            .Concat(Analysis.StructMethods.SelectMany(set => set.Methods).Select(slot => slot.Shape));
        var names = new Dictionary<(string Key, int Index), string>();
        IEnumerable<IGrouping<string, (FunctionShape Shape, ParamShape Item)>> sharing = shapes
            .SelectMany(shape => shape.Params.Where(item => item.Role == ParamRole.Callback && SharesTypedefName(item)).Select(item => (Shape: shape, Item: item)))
            .GroupBy(callback => Analysis.TypeName(callback.Item.Typedef), StringComparer.Ordinal);
        foreach (IGrouping<string, (FunctionShape Shape, ParamShape Item)> group in sharing)
        {
            if (group.Select(callback => CallbackProjection(callback.Item)).Distinct(StringComparer.Ordinal).Count() == 1)
            {
                continue;
            }

            foreach ((FunctionShape shape, ParamShape item) in group)
            {
                names[(shape.Key, item.Index)] = UntypedCallbackName(shape, item);
            }
        }

        return names;
    }

    protected virtual string CallbackProjection(ParamShape item)
    {
        CallbackSignature signature = SignatureOf(item);
        return string.Join("\n", [signature.ReturnType, .. signature.Visible, .. signature.TrampolineParameters, .. CallbackLines(item, signature, CallbackLocal)]);
    }

    protected virtual string TableArgument(TableShape table, string local) => table.BridgeName + (table.Form == TableForm.Context ? ".RawTable(" : ".RawSelf(") + local + ")";

    protected virtual string ContextSelf(TableShape table, string local) => table.BridgeName + ".RawSelf(" + local + ")";

    protected virtual string StructAddress(TypeId pointer, string expression, string local, List<string> fixes) => "(" + Raw(pointer) + ")Unsafe.AsPointer(in " + expression + ")";

    private sealed record CallbackSignature(
        SigNode Sig,
        string ReturnType,
        List<string> Visible,
        List<string> Names,
        List<string> TrampolineParameters,
        List<string> Invoked,
        List<string> Before,
        List<string> After,
        List<string> Emptied);

    private CallbackSignature SignatureOf(ParamShape item)
    {
        SigNode sig = _module.Sigs[_module.Types[item.Type.Index].A];
        int[] encoded = _module.TypeLists[sig.Params.Index];
        TypeId returned = sig.Return;
        string returnType = item.Stop.Length > 0 ? "bool" : IsMappedValue(returned) ? Mapped(returned) : Projected(returned);
        var signature = new CallbackSignature(sig, returnType, [], [], [], [], [], [], []);
        for (int i = 0; i < encoded.Length; i++)
        {
            TypeId type = SigParam.Decode(encoded[i]).Type;
            string argument = ArgumentPrefix + i.ToString(CultureInfo.InvariantCulture);
            CallbackParamShape role = item.CallbackParams![i];
            if (i == item.ContextIndex)
            {
                signature.TrampolineParameters.Add("void* " + ContextLocal);
                continue;
            }

            signature.TrampolineParameters.Add(Raw(type) + " " + argument);
            if (role.Role == CallbackParamRole.Count)
            {
                continue;
            }

            string declared = DeclaredName(role, i);
            string name = declared;
            if (role.Role == CallbackParamRole.TextSpan)
            {
                string spanType = (role.ConstPointee ? "ReadOnlySpan<" : "Span<") + "CString>";
                signature.Visible.Add(spanType + " " + declared);
                signature.Invoked.Add("new " + spanType + "((CString*)" + argument + ", " + argument + " == null ? 0 : " + CallbackLength(sig, role) + ")");
            }
            else if (role.Role == CallbackParamRole.Text)
            {
                string text = "*(CString*)&" + argument;
                signature.Visible.Add("CString" + (role.Optional ? "?" : string.Empty) + " " + declared);
                signature.Invoked.Add(role.Optional ? argument + " == null ? null : (CString?)" + text : text);
            }
            else if (role.Role == CallbackParamRole.StructRef)
            {
                string modifier = role.ConstPointee ? "in " : "ref ";
                name = modifier + declared;
                signature.Visible.Add(modifier + Mapped(PointeeOf(type)) + " " + declared);
                signature.Invoked.Add(IsProjectedStruct(PointeeOf(type)) ? modifier + "Unsafe.AsRef<" + Mapped(PointeeOf(type)) + ">(" + argument + ")" : modifier + "*" + ToMapped(type, argument));
            }
            else if (role.Role == CallbackParamRole.Sequence)
            {
                string spanType = CallbackSpanType(type, role);
                signature.Visible.Add(spanType + " " + declared);
                signature.Invoked.Add(CallbackSpan(sig, type, role, argument));
            }
            else if (role.Role == CallbackParamRole.Out)
            {
                string outType = CallbackOutType(type, role);
                string local = OutPrefix + i.ToString(CultureInfo.InvariantCulture);
                name = "out " + declared;
                signature.Visible.Add("out " + outType + " " + declared);
                signature.Before.Add(outType + " " + local + " = default;");
                signature.Invoked.Add("out " + local);
                signature.After.AddRange(CallbackStore(type, role, argument, local));
                signature.Emptied.AddRange(CallbackEmptied(type, role, argument, local));
            }
            else if (role.Role == CallbackParamRole.Handle)
            {
                string handle = OwnerName(role.Owner) + (role.Optional ? "?" : string.Empty);
                signature.Visible.Add(handle + " " + declared);
                signature.Invoked.Add(CallbackHandle(role, argument));
            }
            else if (role.Role == CallbackParamRole.Table)
            {
                TableShape held = Analysis.Tables[role.Table];
                signature.Visible.Add(held.InterfaceName + " " + declared);
                signature.Invoked.Add(held.BridgeName + ".FromRaw(" + argument + ")");
            }
            else if (role.Role == CallbackParamRole.Typed)
            {
                string modifier = role.ConstPointee ? "in " : "ref ";
                name = modifier + declared;
                signature.Visible.Add(modifier + "byte " + declared);
                signature.Invoked.Add(modifier + "Unsafe.AsRef<byte>((void*)" + argument + ")");
            }
            else if (role.Role == CallbackParamRole.TypedTable)
            {
                signature.Visible.Add(TypeParameter + " " + declared);
                signature.Invoked.Add(TypedTableValue("(void*)" + argument));
            }
            else
            {
                signature.Visible.Add((IsMappedValue(type) ? Mapped(type) : Projected(type)) + " " + declared);
                signature.Invoked.Add(IsMappedValue(type) ? ToMapped(type, argument) : IsProjectedEnum(_module.Types[type.Index]) ? "(" + Projected(type) + ")" + argument : argument);
            }

            signature.Names.Add(name);
        }

        return signature;
    }

    protected string DeclaredName(CallbackParamShape parameter, int position) => Identifier(Analysis.CallbackParameterName(parameter, position));

    protected string CallbackSpanType(TypeId type, CallbackParamShape role) =>
        (role.ConstPointee ? "ReadOnlySpan<" : "Span<") + (role.Table >= 0 ? Analysis.Tables[role.Table].InterfaceName : ElementOf(type)) + ">";

    protected string CallbackLength(SigNode sig, CallbackParamShape role)
    {
        TypeId counter = SigParam.Decode(_module.TypeLists[sig.Params.Index][role.Count]).Type;
        string count = ArgumentPrefix + role.Count.ToString(CultureInfo.InvariantCulture);
        return "checked((int)" + count + (Raw(counter) is "CLong" or "CULong" ? ".Value)" : ")");
    }

    protected string CallbackSpan(SigNode sig, TypeId type, CallbackParamShape role, string argument)
    {
        string pointer = role.Table >= 0 ? "(void*)" : "(" + ElementOf(type) + "*)";
        return "new " + CallbackSpanType(type, role) + "(" + pointer + argument + ", " + argument + " == null ? 0 : " + CallbackLength(sig, role) + ")";
    }

    protected string CallbackOutType(TypeId type, CallbackParamShape role)
    {
        if (role.Table >= 0)
        {
            return Analysis.Tables[role.Table].InterfaceName;
        }

        if (role.Owner >= 0)
        {
            return OwnerName(role.Owner);
        }

        TypeId pointee = PointeeOf(type);
        if (role.Pointer)
        {
            return Mapped(PointeeOf(pointee)) + "*";
        }

        return IsMappedValue(pointee) ? Mapped(pointee) : Projected(pointee);
    }

    protected IEnumerable<string> CallbackStore(TypeId type, CallbackParamShape role, string argument, string local)
    {
        TypeId pointee = PointeeOf(type);
        string value = role.Table >= 0
            ? "(" + Raw(pointee) + ")" + Analysis.Tables[role.Table].BridgeName + ".RawSelf(" + local + ")"
            : role.Owner >= 0
                ? local + "." + HandleName
                : role.Pointer
                    ? "(" + Raw(pointee) + ")" + local
                    : VisibleToRaw(pointee, local);
        string store = Written(pointee, argument, value);
        if (role.Owned && role.Optional)
        {
            return [.. WrittenWhenPresent(argument, store), "else", "{", Indent + local + ".Dispose();", "}"];
        }

        return role.Optional ? WrittenWhenPresent(argument, store) : [store];
    }

    protected IEnumerable<string> CallbackEmptied(TypeId type, CallbackParamShape role, string argument, string local)
    {
        string store = Written(PointeeOf(type), argument, "default");
        if (role.Owned)
        {
            return [local + ".Dispose();", .. role.Optional ? WrittenWhenPresent(argument, store) : [store]];
        }

        return role.Optional ? WrittenWhenPresent(argument, store) : [store];
    }

    protected string CallbackHandle(CallbackParamShape role, string argument)
    {
        string value = OwnerValue(role.Owner, argument);
        return role.Optional ? argument + " == null ? null : (" + OwnerName(role.Owner) + "?)" + value : value;
    }

    protected static List<string> WrittenWhenPresent(string pointer, string store) =>
        ["if (" + pointer + " != null)", "{", Indent + store, "}"];

    protected static IEnumerable<string> FailedStatus(ParamShape item, IReadOnlyList<string> emptied, string failure)
    {
        if (item.Status is not { } status || item.Stop.Length > 0 || emptied.Count == 0)
        {
            return [];
        }

        string condition = SuccessCondition(status.Successes, status.NonNegative, status.Mask, "(long)" + ResultLocal, null);
        return ["if (!(" + condition + "))", "{", .. emptied.Select(line => Indent + line), Indent + failure, "}", string.Empty];
    }

    private List<string> CallbackLines(ParamShape item, CallbackSignature signature, string call)
    {
        var lines = new List<string>(signature.Before);
        if (signature.After.Count == 0)
        {
            lines.Add(CallbackBody(item, signature.Sig.Return, call));
            return lines;
        }

        bool voidReturn = _module.Types[signature.Sig.Return.Index].Kind is TypeKind.Void or TypeKind.NoReturn;
        lines.Add((voidReturn ? string.Empty : signature.ReturnType + " " + ResultLocal + " = ") + call + ";");
        if (!voidReturn)
        {
            lines.AddRange(FailedStatus(item, signature.Emptied, CallbackBody(item, signature.Sig.Return, ResultLocal)));
        }

        lines.AddRange(signature.After);
        if (!voidReturn)
        {
            lines.Add(CallbackBody(item, signature.Sig.Return, ResultLocal));
        }

        return lines;
    }

    private string CallbackBody(ParamShape item, TypeId returned, string call)
    {
        bool voidReturn = _module.Types[returned.Index].Kind is TypeKind.Void or TypeKind.NoReturn;
        string rawReturn = Raw(returned);
        if (item.Stop.Length > 0)
        {
            return "return " + (rawReturn == "bool" ? "!" + call : "(" + rawReturn + ")(" + call + " ? 0 : 1)") + ";";
        }

        if (voidReturn)
        {
            return call + ";";
        }

        if (IsMappedValue(returned))
        {
            return _module.Types[returned.Index].Kind == TypeKind.Ptr ? "return (" + rawReturn + ")" + call + ";" : IsProjectedStruct(returned) ? "return " + Sized(returned, ToRaw(returned, call)) + ";" : Mapped(returned) + " " + CallbackLocal + "Result = " + call + "; return " + Sized(returned, "*(" + rawReturn + "*)&" + CallbackLocal + "Result") + ";";
        }

        return "return " + (IsProjectedEnum(_module.Types[returned.Index]) ? "(" + rawReturn + ")" : string.Empty) + call + ";";
    }

    protected string ValueResult(string value, string valueType, string error)
    {
        if (_helpers.Add(ValueResultName))
        {
            _helperText.Append('\n').Append(Indent).Append(Indent).Append("internal static Result<T, E> ").Append(ValueResultName).Append("<T, E>(T value) where E : struct, Enum\n");
            _helperText.Append(Indent).Append(Indent).Append("{\n").Append(Indent).Append(Indent).Append(Indent).Append("return value;\n").Append(Indent).Append(Indent).Append("}\n");
        }

        return ApiName + "." + ValueResultName + "<" + valueType + ", " + error + ">(" + value + ")";
    }

    protected string CallbackOwner(FunctionShape shape) => Analysis.CallbackOwner(shape);

    protected string TagValue(TypeId structType, ParamShape item)
    {
        StructDecl declaration = _module.Structs[_module.Types[structType.Index].A];
        for (int i = 0; i < declaration.Fields.Count; i++)
        {
            FieldDecl field = _module.Fields[declaration.Fields.Start + i];
            if (_module.Text(field.Name) == item.TagField)
            {
                return "(" + Raw(field.Type) + ")" + item.TagValue.ToString(CultureInfo.InvariantCulture);
            }
        }

        throw new InvalidOperationException("the tag field " + item.TagField + " is not in the struct");
    }

    private List<string> SizeLines(TypeId structType, string target, int depth)
    {
        var lines = new List<string>();
        StructDecl declaration = _module.Structs[_module.Types[structType.Index].A];
        if (Analysis.SizeFields.TryGetValue(_module.Text(declaration.Key), out int size))
        {
            FieldDecl field = _module.Fields[declaration.Fields.Start + size];
            lines.Add(target + "." + Identifier(_module.Text(field.Name)) + " = " + ToCount(Raw(field.Type), "sizeof(" + Raw(structType) + ")") + ";");
        }

        for (int i = 0; i < declaration.Fields.Count; i++)
        {
            FieldDecl field = _module.Fields[declaration.Fields.Start + i];
            if (Analysis.HoldsSize(field.Type))
            {
                lines.AddRange(HeldSizeLines(field.Type, target + "." + Identifier(_module.Text(field.Name)), depth));
            }
        }

        return lines;
    }

    private List<string> HeldSizeLines(TypeId type, string target, int depth)
    {
        TypeNode node = _module.Types[type.Index];
        if (node.Kind != TypeKind.Array)
        {
            return SizeLines(type, target, depth);
        }

        string index = "cdIndex" + depth.ToString(CultureInfo.InvariantCulture);
        return
        [
            "for (int " + index + " = 0; " + index + " < " + node.B.ToString(CultureInfo.InvariantCulture) + "; " + index + "++)",
            "{",
            .. HeldSizeLines(new TypeId(node.A), target + "[" + index + "]", depth + 1).Select(line => Indent + line),
            "}",
        ];
    }

    private string EmitView(TypeId element)
    {
        TypeNode pointer = _module.Types[element.Index];
        var held = new TypeId(pointer.A);
        bool readOnly = pointer.Flags.HasFlag(TypeFlags.Const) || _module.Types[held.Index].Flags.HasFlag(TypeFlags.Const);
        string name = (readOnly ? ReadOnlyViewPrefix : string.Empty) + Analysis.TypeName(_module.Text(_module.Structs[_module.Types[held.Index].A].Key)) + ViewSuffix;
        if (!_helpers.Add(ViewSuffix + ":" + name))
        {
            return name;
        }

        string item = Mapped(held);
        string reference = (readOnly ? "ref readonly " : "ref ") + item;
        string member = Indent + Indent;
        var block = new ProjectionTypeBlock("struct", name);
        block.Source.AddRange(
        [
            Indent + Access + " unsafe readonly struct " + name,
            Indent + "{",
            member + "private readonly " + item + "** _items;",
            member + "private readonly int _length;",
            string.Empty,
            member + "internal " + name + "(" + item + "** items, int length)",
            member + "{",
            member + Indent + "_items = items;",
            member + Indent + "_length = length;",
            member + "}",
            string.Empty,
            member + "public int Length()",
            member + "{",
            member + Indent + "return _length;",
            member + "}",
            string.Empty,
            member + "public " + reference + " this[int index] => ref Unsafe.AsRef<" + item + ">((void*)new ReadOnlySpan<nint>((nint*)_items, _length)[index]);",
            Indent + "}",
        ]);
        block.SurfaceLines.Add("Length() -> int");
        block.SurfaceLines.Add("this[int index] -> " + reference);
        _blocks.Add(block);
        return name;
    }

    private string ViewValue(TypeId element, string pointer, string length)
    {
        string name = EmitView(element);
        return pointer + " == null ? default : new " + name + "((" + Mapped(PointeeOf(element)) + "**)" + pointer + ", " + length + ")";
    }

    protected static string Capitalize(string name) => name.Length == 0 ? name : char.ToUpperInvariant(name[0]) + name[1..];

    protected virtual string ReturnType(FunctionShape shape, bool voidReturn)
    {
        if (voidReturn)
        {
            return "void";
        }

        switch (shape.Return)
        {
            case ReturnRole.Owned:
                return OwnerName(shape.ReturnOwner) + (shape.ReturnOptional ? "?" : string.Empty);
            case ReturnRole.Text:
                return "string" + (shape.ReturnOptional ? "?" : string.Empty);
            case ReturnRole.Bool:
                return "bool";
            case ReturnRole.Enum:
                return EnumName(shape.ReturnEnumKey);
            case ReturnRole.Table:
                return Analysis.Tables[shape.ReturnTable].InterfaceName;
            case ReturnRole.Typed:
                return "ref " + ReturnedType(shape);
            case ReturnRole.Ref:
                return "ref " + (shape.ReturnConst ? "readonly " : string.Empty) + Mapped(PointeeOf(shape.RawReturn));
            case ReturnRole.TypedTable:
                return TypeParameter;
            case ReturnRole.Sequence:
                return ViewType(shape);
            case ReturnRole.View:
                return EmitView(PointeeOf(shape.RawReturn));
            default:
                return IsMappedValue(shape.RawReturn) ? Mapped(shape.RawReturn) : Projected(shape.RawReturn);
        }
    }

    protected static string ReturnedType(FunctionShape shape) => shape.ReturnBytes ? "byte" : TypeParameter;

    protected string ViewType(FunctionShape shape) =>
        (shape.ReturnConst ? "ReadOnlySpan<" : "Span<") + ElementOf(shape.RawReturn) + ">";

    private string ViewLength(FunctionShape shape, int index)
    {
        ParamShape count = shape.Params[index];
        bool output = count.Role == ParamRole.ReturnCount;
        string type = Raw(output ? PointeeOf(count.Type) : count.Type);
        string value = Local(shape, count) + (output ? "Raw" : string.Empty);
        return "checked((int)" + value + (type is "CLong" or "CULong" ? ".Value" : string.Empty) + ")";
    }

    protected bool IsMappedValue(TypeId type) => Mapped(type) != Raw(type);

    protected virtual void ReturnConversion(FunctionShape shape, List<string> body)
    {
        switch (shape.Return)
        {
            case ReturnRole.Owned:
                string owner = OwnerName(shape.ReturnOwner);
                if (shape.ReturnOptional)
                {
                    body.Add("if (" + RawLocal + " == null)");
                    body.Add("{");
                    if (_returnedChain.Length > 0)
                    {
                        body.Add(Indent + "CallbackCells.FreeChain(ref " + _returnedChain + ");");
                    }

                    body.Add(Indent + "return null;");
                    body.Add("}");
                    body.Add(string.Empty);
                }

                string cells = _returnedChain.Length > 0 ? ", " + OwnerCells + " = " + _returnedChain : string.Empty;
                body.Add("return " + OwnerValue(shape.ReturnOwner, RawLocal, SourceInitializer(shape.ReturnOwner) + cells) + ";");
                break;
            case ReturnRole.Text:
                body.Add("return " + ApiName + "." + TextHelper(shape.ReturnOptional) + "(" + RawLocal + ");");
                break;
            case ReturnRole.Bool:
                body.Add("return " + RawLocal + " != 0;");
                break;
            case ReturnRole.Enum:
                body.Add("return (" + EnumName(shape.ReturnEnumKey) + ")" + RawLocal + ";");
                break;
            case ReturnRole.Table:
                body.Add("return " + Analysis.Tables[shape.ReturnTable].BridgeName + ".FromRaw(" + RawLocal + ");");
                break;
            case ReturnRole.TypedTable:
                body.Add("return " + TypedTableValue(RawLocal) + ";");
                break;
            case ReturnRole.Typed:
                if (shape.ReturnOptional)
                {
                    body.Add("if (" + RawLocal + " == null)");
                    body.Add("{");
                    if (_returnedChain.Length > 0)
                    {
                        body.Add(Indent + "CallbackCells.FreeChain(ref " + _returnedChain + ");");
                    }

                    body.Add(Indent + "return ref Unsafe.NullRef<" + ReturnedType(shape) + ">();");
                    body.Add("}");
                    body.Add(string.Empty);
                }

                body.Add("return ref Unsafe.AsRef<" + ReturnedType(shape) + ">(" + RawLocal + ");");
                break;
            case ReturnRole.Ref:
                body.Add("return ref Unsafe.AsRef<" + Mapped(PointeeOf(shape.RawReturn)) + ">((void*)" + RawLocal + ");");
                break;
            case ReturnRole.Sequence:
                body.Add("return " + RawLocal + " == null ? default : new " + ViewType(shape) + "((" + ElementOf(shape.RawReturn) + "*)" + RawLocal + ", " + ViewLength(shape, shape.ReturnCount) + ");");
                break;
            case ReturnRole.View:
                body.Add("return " + ViewValue(PointeeOf(shape.RawReturn), RawLocal, ViewLength(shape, shape.ReturnCount)) + ";");
                break;
            default:
                TypeNode node = _module.Types[shape.RawReturn.Index];
                if (IsMappedValue(shape.RawReturn))
                {
                    TypeId returned = shape.RawReturn;
                    body.Add("return " + (node.Kind == TypeKind.Ptr ? "(" + Mapped(returned) + ")" + RawLocal : ToMapped(returned, RawLocal)) + ";");
                    break;
                }

                body.Add(node.Kind == TypeKind.Enum && IsProjectedEnum(node) ? "return (" + Projected(shape.RawReturn) + ")" + RawLocal + ";" : "return " + RawLocal + ";");
                break;
        }
    }

    protected virtual string TextHelper(bool optional)
    {
        string name = optional ? "ToOptionalText" : "ToText";
        if (!_helpers.Add(name))
        {
            return name;
        }

        if (optional)
        {
            _helperText.Append('\n').Append(Indent).Append(Indent).Append("internal static string? ToOptionalText(byte* pointer)\n").Append(Indent).Append(Indent).Append("{\n");
            _helperText.Append(Indent).Append(Indent).Append(Indent).Append("if (pointer == null)\n").Append(Indent).Append(Indent).Append(Indent).Append("{\n");
            _helperText.Append(Indent).Append(Indent).Append(Indent).Append(Indent).Append("return null;\n").Append(Indent).Append(Indent).Append(Indent).Append("}\n\n");
            _helperText.Append(Indent).Append(Indent).Append(Indent).Append("return ToText(pointer);\n").Append(Indent).Append(Indent).Append("}\n");
            TextHelper(false);
        }
        else
        {
            _helperText.Append('\n').Append(Indent).Append(Indent).Append("private struct TextView\n").Append(Indent).Append(Indent).Append("{\n");
            _helperText.Append(Indent).Append(Indent).Append(Indent).Append("public byte* Pointer;\n").Append(Indent).Append(Indent).Append(Indent).Append("public int Length;\n").Append(Indent).Append(Indent).Append("}\n");
            _helperText.Append('\n').Append(Indent).Append(Indent).Append("internal static string ToText(byte* pointer)\n").Append(Indent).Append(Indent).Append("{\n");
            _helperText.Append(Indent).Append(Indent).Append(Indent).Append("if (pointer == null)\n").Append(Indent).Append(Indent).Append(Indent).Append("{\n");
            _helperText.Append(Indent).Append(Indent).Append(Indent).Append(Indent).Append("return \"\";\n").Append(Indent).Append(Indent).Append(Indent).Append("}\n\n");
            _helperText.Append(Indent).Append(Indent).Append(Indent).Append("var view = new TextView { Pointer = pointer, Length = Unsafe.BitCast<nint, CString>((nint)pointer).AsSpan().Length };\n");
            _helperText.Append(Indent).Append(Indent).Append(Indent).Append("return *(string*)&view;\n").Append(Indent).Append(Indent).Append("}\n");
        }

        return name;
    }

    protected TypeKind StatusUnderlying(StatusType status) =>
        status.FromEnum ? _module.Types[status.Underlying.Index].Kind : TypeKind.CInt;

    protected string Local(FunctionShape shape, ParamShape item) =>
        NameRules.Escape(Analysis.ParameterName(shape.Key, item.Name, item.Index));

    protected void SequenceCounter(FunctionShape shape, ParamShape item, List<string> pre, List<string> args)
    {
        string local = Local(shape, item);
        foreach (ParamShape sequence in shape.Params)
        {
            if (sequence.Role is ParamRole.Sequence or ParamRole.TableSequence or ParamRole.TextSequence or ParamRole.TextArray && sequence.Index != shape.EnumerateItems && (sequence.Count == item.Index || sequence.Written == item.Index))
            {
                string countType = _module.Types[item.Type.Index].Kind == TypeKind.Ptr ? Raw(PointeeOf(item.Type)) : Raw(item.Type);
                string source = Local(shape, sequence) + (sequence.Role == ParamRole.TextSequence ? "Bytes" : string.Empty) + ".Length";
                if (sequence.Written == item.Index)
                {
                    pre.Add(countType + " " + local + "Raw = 0;");
                    args.Add("&" + local + "Raw");
                }
                else if (_module.Types[item.Type.Index].Kind == TypeKind.Ptr)
                {
                    pre.Add(countType + " " + local + "Raw = " + ToCount(countType, source) + ";");
                    args.Add("&" + local + "Raw");
                }
                else
                {
                    args.Add(ToCount(countType, source));
                }

                return;
            }
        }

        args.Add("default");
    }

    protected void PlainParam(FunctionShape shape, ParamShape item, string local, List<string> visible, List<string> args)
    {
        (string text, string argument) = PlainForm(item, local);
        string defaultText = item.Default is { } constant ? " = " + DefaultValue(constant, text) : string.Empty;
        visible.Add(text + " " + local + defaultText);
        args.Add(argument);
    }

    protected (string Text, string Argument) PlainForm(ParamShape item, string local)
    {
        TypeNode node = _module.Types[item.Type.Index];
        if (item.Owner >= 0)
        {
            string owner = OwnerName(item.Owner) + (item.Optional ? "?" : string.Empty);
            return (owner, item.Optional ? local + ".HasValue ? " + local + ".Value." + HandleName + " : null" : local + "." + HandleName);
        }

        if (item.Bool)
        {
            return ("bool", "(" + Raw(item.Type) + ")(" + local + " ? 1 : 0)");
        }

        if (item.EnumKey.Length > 0)
        {
            return (EnumName(item.EnumKey), "(" + Raw(item.Type) + ")" + local);
        }

        if (node.Kind == TypeKind.Enum && IsProjectedEnum(node))
        {
            return (Projected(item.Type), "(" + Raw(item.Type) + ")" + local);
        }

        return (Mapped(item.Type), ToRaw(item.Type, local));
    }

    protected static string DefaultValue(ConstNode constant, string type)
    {
        if (constant.Kind == ConstKind.Null)
        {
            return type.EndsWith('*') || type == "nint" || type == "nuint" ? "null" : "default";
        }

        if (constant.Kind == ConstKind.Float)
        {
            return FloatDefault(BitConverter.UInt64BitsToDouble((ulong)constant.Value), type);
        }

        string value = constant.Kind == ConstKind.Bool ? (constant.Value != 0 ? "true" : "false") : constant.Value.ToString(CultureInfo.InvariantCulture);
        return type is "bool" or "int" or "uint" or "long" or "ulong" or "short" or "ushort" or "byte" or "sbyte" or "nint" or "nuint" ? value : "(" + type + ")" + value;
    }

    protected static string FloatDefault(double value, string type)
    {
        bool single = type == "float";
        string owner = single ? "float" : "double";
        if (double.IsNaN(value))
        {
            return owner + ".NaN";
        }

        if (double.IsInfinity(value))
        {
            return owner + (value < 0 ? ".NegativeInfinity" : ".PositiveInfinity");
        }

        return single
            ? ((float)value).ToString("R", CultureInfo.InvariantCulture) + "f"
            : value.ToString("R", CultureInfo.InvariantCulture);
    }

    protected string ChosenType(ParamShape item) => item.Bytes ? "byte" : TypeParameter;

    protected string StructOutType(ParamShape item) => Mapped(PointeeOf(PointeeOf(item.Type))) + "*";

    protected virtual string NullPanic(string message) => "throw Intrinsics.Panic(\"" + message + "\"u8);";

    protected string OutType(ParamShape item)
    {
        if (item.View)
        {
            return EmitView(PointeeOf(PointeeOf(item.Type)));
        }

        if (item.TypedTable)
        {
            return TypeParameter;
        }

        if (item.TypedOut)
        {
            return ChosenType(item) + "*";
        }

        if (item.StructOut)
        {
            return StructOutType(item);
        }

        if (item.Table >= 0)
        {
            return Analysis.Tables[item.Table].InterfaceName;
        }

        if (item.Text)
        {
            return "string" + (item.Optional ? "?" : string.Empty);
        }

        if (item.Owner >= 0)
        {
            return OwnerName(item.Owner);
        }

        return IsMappedValue(PointeeOf(item.Type)) ? Mapped(PointeeOf(item.Type)) : Projected(PointeeOf(item.Type));
    }

    protected string OutValue(FunctionShape shape, ParamShape item)
    {
        string local = Local(shape, item);
        if (item.View)
        {
            return ViewValue(PointeeOf(PointeeOf(item.Type)), local + "Raw", ViewLength(shape, item.Count));
        }

        if (item.TypedTable)
        {
            return TypedTableValue(local + "Raw");
        }

        if (item.TypedOut)
        {
            return "(" + ChosenType(item) + "*)" + local + "Raw";
        }

        if (item.StructOut)
        {
            return "(" + StructOutType(item) + ")" + local + "Raw";
        }

        if (item.Table >= 0)
        {
            return Analysis.Tables[item.Table].BridgeName + ".FromRaw(" + local + "Raw)";
        }

        if (item.Owner >= 0)
        {
            return OwnerValue(item.Owner, local + "Raw", SourceInitializer(item.Owner) + _holderInitializers.GetValueOrDefault(item.Index, string.Empty));
        }

        if (item.Text)
        {
            return ApiName + "." + TextHelper(item.Optional) + "((byte*)" + local + "Raw)";
        }

        TypeNode node = _module.Types[PointeeOf(item.Type).Index];
        return node.Kind == TypeKind.Enum && IsProjectedEnum(node) ? "(" + OutType(item) + ")" + local + "Raw" : local + "Raw";
    }

    protected virtual string EmptiedResult(ParamShape item) => Emptied(item);

    protected void OutParam(FunctionShape shape, ParamShape item, string local, bool folded, List<string> visible, List<string> pre, List<string> args, List<string> fixes, List<string> onSuccess, List<string> onFailure)
    {
        string rawType = item.TypedTable || item.PointerOut || item.View ? "void*" : item.Owner >= 0 ? RawOwnerPointer(item.Owner) : Mapped(PointeeOf(item.Type));
        string emptied = EmptiedResult(item);
        pre.Add(rawType + " " + local + "Raw = default;");
        args.Add(item.TypedTable || item.StructOut || item.View ? "(" + Raw(item.Type) + ")&" + local + "Raw" : item.Owner >= 0 || item.TypedOut ? "&" + local + "Raw" : IsProjectedStruct(PointeeOf(item.Type)) ? StructAddress(item.Type, local + "Raw", local, fixes) : ToRaw(item.Type, "&" + local + "Raw"));
        if (folded)
        {
            if (item.Always && item.Owner >= 0 && !Analysis.Owners[item.Owner].IsHandle)
            {
                onFailure.Add(OutValue(shape, item) + ".Dispose();");
            }

            return;
        }

        visible.Add("out " + OutType(item) + " " + local);
        if (item.StructOut)
        {
            onSuccess.Add(local + " = " + OutValue(shape, item) + ";");
            if (!item.Optional)
            {
                onSuccess.AddRange(["if (" + local + " == null)", "{", Indent + NullPanic(shape.Key + " gave null through " + item.Name), "}"]);
            }

            onFailure.Add(local + " = " + emptied + ";");
        }
        else if (item.Always || shape.Return != ReturnRole.Status)
        {
            onSuccess.Add(local + " = " + OutValue(shape, item) + ";");
            onFailure.Add(local + " = " + OutValue(shape, item) + ";");
        }
        else
        {
            onSuccess.Add(local + " = " + OutValue(shape, item) + ";");
            onFailure.Add(local + " = " + emptied + ";");
        }
    }

    protected static string ToCount(string type, string expression) => expression == "0" ? "0" : type switch
    {
        "CLong" => "new CLong(checked((nint)" + expression + "))",
        "CULong" => "new CULong(checked((nuint)" + expression + "))",
        _ => "checked((" + type + ")" + expression + ")",
    };

    protected string CountStore(ParamShape item, string name) =>
        "*" + name + " = " + ToCount(Raw(PointeeOf(item.Type)), ResultLocal + ".Length") + ";";

    protected static string FromCount(string type, string expression) => type is "CLong" or "CULong" ? "(int)" + expression + ".Value" : "(int)" + expression;

    protected TypeId PointeeOf(TypeId pointer) => new(_module.Types[pointer.Index].A);

    protected string ElementOf(TypeId pointer)
    {
        TypeId element = PointeeOf(pointer);
        TypeNode node = _module.Types[element.Index];
        if (Analysis.ElementHandleOf(element) is var handle and >= 0)
        {
            return OwnerName(handle);
        }

        if (IsAddress(element))
        {
            return AddressType;
        }

        return node.Kind == TypeKind.Void ? "byte" : IsProjectedEnum(node) ? Projected(element) : Mapped(element);
    }

    private bool IsAddress(TypeId type) =>
        _module.Types[type.Index] is { Kind: TypeKind.Ptr } node && _module.Types[node.A].Kind == TypeKind.Void;

    protected bool IsProjectedEnum(TypeNode node) =>
        node.Kind == TypeKind.Enum && Analysis.Enums.Contains(_module.Text(_module.Enums[node.A].Key)) && !Analysis.Options.Skip.Contains(_module.Text(_module.Enums[node.A].Key));

    protected virtual string EnumName(string key) =>
        Analysis.Options.ExternalEnums.TryGetValue(key, out string? external) ? external
        : Analysis.Enums.Contains(key) && !Analysis.Options.Skip.Contains(key) ? Analysis.TypeName(key) : Raw(key);

    protected virtual string Projected(TypeId type)
    {
        TypeNode node = _module.Types[type.Index];
        if (node.Kind == TypeKind.Enum && IsProjectedEnum(node))
        {
            return EnumName(_module.Text(_module.Enums[node.A].Key));
        }

        return Raw(type);
    }

    protected string Mapped(TypeId type)
    {
        TypeNode node = _module.Types[type.Index];
        if (node.Kind == TypeKind.Ptr)
        {
            return Mapped(new TypeId(node.A)) + "*";
        }

        if (node.Kind != TypeKind.Struct)
        {
            return Raw(type);
        }

        return StructTypeName(_module.Text(_module.Structs[node.A].Key));
    }

    protected virtual string StructTypeName(string key)
    {
        if (Analysis.Options.Types.TryGetValue(key, out ProjectedType named))
        {
            return named.Type;
        }

        return Analysis.StructOf(key) is var projected and >= 0 ? Analysis.Structs[projected].Name : Raw(key);
    }

    protected string ToMapped(TypeId type, string expression)
    {
        string mapped = Mapped(type);
        string raw = Raw(type);
        if (mapped == raw)
        {
            return expression;
        }

        if (IsProjectedStruct(type))
        {
            return "Unsafe.BitCast<" + raw + ", " + mapped + ">(" + expression + ")";
        }

        return _module.Types[type.Index].Kind == TypeKind.Ptr ? "(" + mapped + ")" + expression : "*(" + mapped + "*)&" + expression;
    }

    protected bool IsProjectedStruct(TypeId type) =>
        _module.Types[type.Index] is { Kind: TypeKind.Struct } node && Analysis.StructOf(_module.Text(_module.Structs[node.A].Key)) >= 0 && !Analysis.Options.Types.ContainsKey(_module.Text(_module.Structs[node.A].Key));

    protected virtual string PinElements(TypeId pointer, string span, string local, bool readOnly, List<string> fixes)
    {
        if (IsProjectedStruct(PointeeOf(pointer)))
        {
            return "(" + Raw(pointer) + ")Unsafe.AsPointer(in " + span + ".GetPinnableReference())";
        }

        string element = ElementOf(pointer);
        fixes.Add("fixed (" + element + "* " + local + "Pin = " + span + ")");
        return ElementsToRaw(pointer, local + "Pin");
    }

    protected string ElementsToRaw(TypeId pointer, string local) =>
        IsProjectedEnum(_module.Types[PointeeOf(pointer).Index]) || Analysis.ElementHandleOf(PointeeOf(pointer)) >= 0 || IsAddress(PointeeOf(pointer)) ? "(" + Raw(pointer) + ")" + local : ToRaw(pointer, local);

    protected string ToRaw(TypeId type, string expression)
    {
        string mapped = Mapped(type);
        string raw = Raw(type);
        if (mapped == raw)
        {
            return expression;
        }

        if (IsProjectedStruct(type))
        {
            return "Unsafe.BitCast<" + mapped + ", " + raw + ">(" + expression + ")";
        }

        return _module.Types[type.Index].Kind == TypeKind.Ptr ? "(" + raw + ")" + expression : "*(" + raw + "*)&" + expression;
    }

    protected virtual string Raw(TypeId type)
    {
        TypeNode node = _module.Types[type.Index];
        switch (node.Kind)
        {
            case TypeKind.Ptr:
                return Raw(new TypeId(node.A)) + "*";
            case TypeKind.Fn:
                SigNode sig = _module.Sigs[node.A];
                var parts = new List<string>();
                foreach (int encoded in _module.TypeLists[sig.Params.Index])
                {
                    parts.Add(Raw(SigParam.Decode(encoded).Type));
                }

                parts.Add(Raw(sig.Return));
                return "delegate*<" + string.Join(", ", parts) + ">";
            case TypeKind.Struct:
                return Raw(_module.Text(_module.Structs[node.A].Key));
            case TypeKind.Enum:
                return Raw(_module.Text(_module.Enums[node.A].Key));
            case TypeKind.Opaque:
                return Raw(_module.Text(_module.Opaques[node.A].Key));
            case TypeKind.Array:
                return Raw(new TypeId(node.A)) + "*";
            default:
                return Primitive(node.Kind);
        }
    }

    protected static string Identifier(string name) => NameRules.Escape(name);

    protected static string Primitive(TypeKind kind) => kind switch
    {
        TypeKind.Void => "void",
        TypeKind.Bool => "bool",
        TypeKind.I8 or TypeKind.CSChar => "sbyte",
        TypeKind.U8 or TypeKind.CChar or TypeKind.CUChar => "byte",
        TypeKind.I16 or TypeKind.CShort => "short",
        TypeKind.U16 or TypeKind.CUShort => "ushort",
        TypeKind.I32 or TypeKind.CInt => "int",
        TypeKind.U32 or TypeKind.CUInt => "uint",
        TypeKind.I64 or TypeKind.CLongLong => "long",
        TypeKind.U64 or TypeKind.CULongLong => "ulong",
        TypeKind.ISize => "nint",
        TypeKind.USize => "nuint",
        TypeKind.CLong => "CLong",
        TypeKind.CULong => "CULong",
        TypeKind.F32 => "float",
        TypeKind.F64 => "double",
        _ => throw new NotSupportedException("the type " + kind + " has no C# spelling"),
    };

    protected static string IntegerType(string cType, Int128 value) => cType switch
    {
        "unsigned int" => "uint",
        "long" or "long long" => "long",
        "unsigned long" or "unsigned long long" => "ulong",
        "unsigned short" => "ushort",
        "short" => "short",
        "unsigned char" => "byte",
        "signed char" => "sbyte",
        _ => value > int.MaxValue || value < int.MinValue ? (value < 0 ? "long" : "ulong") : "int",
    };
}
