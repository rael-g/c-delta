using CDelta.Ir;
using CDelta.Projection;

namespace CDelta.Projection.Zig;

internal sealed partial class ZigEmitter
{
    private const string SourceName = "source";

    private string _source = string.Empty;

    private string OwnerName(int owner) => ZigNames.Of(_analysis.OwnerName(owner));

    private string SourceField(int owner) => _analysis.Owners[owner].SlotTable.Length > 0 ? ", ." + SourceName + " = " + _source : string.Empty;

    private void EmitOwner(int index)
    {
        OwnerInfo owner = _analysis.Owners[index];
        if (owner.ValueOwner)
        {
            return;
        }

        string name = OwnerName(index);
        bool slotted = owner.SlotTable.Length > 0;
        TableShape? source = slotted ? _analysis.Tables[_analysis.TableOf(owner.SlotTable)] : null;
        SlotShape? ending = source?.Slots.First(slot => slot.Field == owner.Release);
        FunctionShape? release = owner.IsHandle ? null : ending?.Shape ?? ShapeOf(owner.Release);
        bool closes = release is { Return: ReturnRole.Status } && (slotted || !_raw.OmittedFunctions.Contains(owner.Release));
        var members = new List<(string Key, List<string> Lines)>();
        var reserved = new HashSet<string>(StringComparer.Ordinal) { HandleName };
        if (release is not null)
        {
            reserved.Add(DeinitName);
        }

        if (slotted)
        {
            reserved.Add(SourceName);
        }

        if (closes)
        {
            reserved.Add(CloseName);
        }

        var receivers = new List<(FunctionShape Shape, string Name, EnumerateMode Mode)>();
        foreach (FunctionShape shape in _analysis.Functions)
        {
            if (!shape.IsProjected || shape.Release || shape.Receiver != index || _refused.Contains(shape.Key))
            {
                continue;
            }

            List<(string Name, EnumerateMode Mode)> modes = ModesOf(shape);
            if (modes.Exists(mode => reserved.Contains(mode.Name)))
            {
                Refuse(shape.Key, DuplicateReason);
                continue;
            }

            reserved.UnionWith(modes.Select(mode => mode.Name));
            receivers.AddRange(modes.Select(mode => (shape, mode.Name, mode.Mode)));
        }

        string handleType = RawPrefix + _raw.TypeName(owner.Key);
        if (release is { } ended)
        {
            AddRelease(members, owner, ending, ended, closes, name);
        }

        foreach ((FunctionShape shape, string method, EnumerateMode mode) in receivers)
        {
            Member member = Build(shape, mode, reserved, null, name);
            List<string> lines = DocLines(shape.Key);
            lines.AddRange(Function("pub fn " + ZigNames.Of(method) + "(" + string.Join(", ", member.Parameters) + ") " + member.Return, member.Body));
            members.Add((shape.Key + "/" + method, lines));
        }

        List<string> type = DocLines(owner.Key);
        type.Add("pub const " + name + (slotted ? " = struct {" : " = extern struct {"));
        type.Add(Indent + HandleName + ": *" + handleType + ",");
        if (slotted)
        {
            type.Add(Indent + SourceName + ": " + ZigNames.Of(source!.Name) + ",");
        }
        foreach ((string _, List<string> lines) in members.OrderBy(member => member.Key, StringComparer.Ordinal))
        {
            type.Add(string.Empty);
            type.AddRange(lines.Select(line => line.Length == 0 ? line : Indent + line));
        }

        type.Add("};");
        _types.Add((name, Block(type, 0)));
    }

    private void AddRelease(List<(string Key, List<string> Lines)> members, OwnerInfo owner, SlotShape? ending, FunctionShape release, bool closes, string name)
    {
        string releaseCall = ending is null
            ? RawPrefix + ZigNames.Of(owner.Release) + "(" + SelfName + "." + HandleName + ReleaseArguments(release) + ")"
            : SelfName + "." + SourceName + "." + ZigNames.Of(ZigNames.Bare(ending.Method)) + "(" + SelfName + ".*)";

        if (closes)
        {
            members.Add((owner.Release, ending is null ? CloseMember(name, release, releaseCall) : SlotCloseMember(name, release, releaseCall)));
            members.Add((owner.Release + " ", Function("pub fn " + DeinitName + "(" + SelfName + ": *" + name + ") void", [SelfName + "." + CloseName + "() catch {};"])));
            return;
        }

        bool returns = Node(release.RawReturn).Kind is not (TypeKind.Void or TypeKind.NoReturn);
        string ended = (returns ? "_ = " : string.Empty) + releaseCall + ";";
        members.Add((owner.Release, Function("pub fn " + DeinitName + "(" + SelfName + ": *" + name + ") void", [ended, SelfName + ".* = undefined;"])));
    }

    private List<string> SlotCloseMember(string name, FunctionShape release, string releaseCall) => Function(
        "pub fn " + CloseName + "(" + SelfName + ": *" + name + ") " + ZigNames.Of(_analysis.StatusTypes[release.Status].ErrorName) + "!void",
        [
            "defer " + SelfName + ".* = undefined;",
            "_ = try " + releaseCall + ";",
        ]);

    private List<string> CloseMember(string name, FunctionShape release, string releaseCall)
    {
        StatusType status = _analysis.StatusTypes[release.Status];
        string code = status.HasMask ? "(" + LocalPrefix + "status & " + Number(status.Mask) + ")" : LocalPrefix + "status";
        var tests = release.Successes.Select(success => code + " == " + Number(success)).ToList();
        if (release.StatusNonNegative)
        {
            tests.Add(code + " >= 0");
        }

        return Function(
            "pub fn " + CloseName + "(" + SelfName + ": *" + name + ") " + ZigNames.Of(status.ErrorName) + "!void",
            [
                "const " + LocalPrefix + "status: i64 = @intCast(" + releaseCall + ");",
                SelfName + ".* = undefined;",
                "if (!(" + (tests.Count == 0 ? "false" : string.Join(" or ", tests)) + ")) {",
                Indent + "return " + ErrorOfPrefix + status.ErrorName + "(" + code + ");",
                "}",
            ]);
    }

    private string ReleaseArguments(FunctionShape release)
    {
        FunctionDecl function = _module.Functions[release.Function.Index];
        return string.Concat(Enumerable.Range(1, Math.Max(0, function.Params.Count - 1))
            .Select(i => ", std.mem.zeroes(" + _raw.SpellParameter(_module.Params[function.Params.Start + i].Type, RawPrefix) + ")"));
    }

    private FunctionShape ShapeOf(string key)
    {
        foreach (FunctionShape shape in _analysis.Functions)
        {
            if (shape.Key == key)
            {
                return shape;
            }
        }

        throw new InvalidOperationException("the release function " + key + " is not in the analysis");
    }

    private void EmitValueOwners(List<OwnerInfo> owners)
    {
        if (owners.Count == 0)
        {
            return;
        }

        var releases = owners.Select(Release).ToList();
        List<string> lines = releases is [var only]
            ? Function("pub fn " + DeinitName + "(value: " + only.Type + ") void", [only.Call])
            : Function(
                "pub fn " + DeinitName + "(value: anytype) void",
                [
                    "switch (@TypeOf(value)) {",
                    .. releases.Select(release => Indent + release.Type + " => " + release.Call.TrimEnd(';') + ","),
                    Indent + "else => @compileError(\"no " + DeinitName + " for this type\"),",
                    "}",
                ]);
        _functions.Add((owners[0].Key, Block(lines, 0)));
    }

    private (string Type, string Call) Release(OwnerInfo owner)
    {
        StructDecl declaration = _module.Structs[_module.StructsByKey[owner.Key].Index];
        FieldDecl release = Enumerable.Range(0, declaration.Fields.Count)
            .Select(i => _module.Fields[declaration.Fields.Start + i])
            .First(field => _module.Text(field.Name) == owner.Release);
        TypeId returned = _module.Sigs[Node(release.Type).A].Return;
        string discard = Node(returned).Kind is TypeKind.Void or TypeKind.NoReturn ? string.Empty : "_ = ";
        string pointer = "*" + RawPrefix + _raw.TypeName(owner.Key);
        return (pointer, discard + "value." + ZigNames.Of(owner.Release) + ".?(value." + ZigNames.Of(owner.ValueField) + ");");
    }
}
