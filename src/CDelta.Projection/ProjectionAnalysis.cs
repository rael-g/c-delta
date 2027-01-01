using CDelta.Ir;

namespace CDelta.Projection;

public sealed class ProjectionAnalysis(Module module, ProjectionOptions options, string projectNamespace)
{
    private const string LentSuffix = "Handle";
    public const string CallbackRefusal = "callback";

    public Module Module { get; } = module;

    public ProjectionOptions Options { get; } = options;

    public string Namespace { get; } = projectNamespace;

    public List<OwnerInfo> Owners { get; } = [];

    public List<StatusType> StatusTypes { get; } = [];

    public List<TableShape> Tables { get; } = [];

    public List<TableField> TableFields { get; } = [];

    public List<StructShape> Structs { get; } = [];

    public List<TableShape> ContextTables { get; } = [];

    /// <summary>The callbacks of the elements of sequences that receive the context of the struct holding them, by element struct.</summary>
    public List<TableShape> ElementTables { get; } = [];

    public List<FunctionShape> Functions { get; } = [];
    /// <summary>Each function as an export written with the projected signature receives it; the refusal says why it cannot be.</summary>
    public List<FunctionShape> Exports { get; } = [];

    public List<Refusal> Refusals { get; } = [];

    public List<StructMethods> StructMethods { get; } = [];

    public List<MisplacedDefault> MisplacedDefaults { get; } = [];

    public List<string> Enums { get; } = [];

    public List<ProjectionConstant> Constants { get; } = [];

    /// <summary>The field of each struct with ann.size, by its position, or -1 when the annotation names no integer field.</summary>
    public Dictionary<string, int> SizeFields { get; } = [];

    public bool HoldsSize(TypeId type) =>
        StructHeld(type) is { } declaration
            && (SizeFields.ContainsKey(Module.Text(declaration.Key)) || Fields(declaration).Any(field => HoldsSize(field.Type)));

    public bool WritesWithinSize(TypeId type) =>
        StructHeld(type) is { } declaration
            && (SizeFields.TryGetValue(Module.Text(declaration.Key), out int field) && field >= 0 || Fields(declaration).Any(item => WritesWithinSize(item.Type)));

    public bool ReturnsSize(TypeId type) => HoldsSize(type) && CanFill(type);

    public bool FillsSize(TypeId type) =>
        Module.Types[type.Index] is { Kind: TypeKind.Struct } node && SizeFields.ContainsKey(Module.Text(Module.Structs[node.A].Key)) && CanFill(type);

    private bool CanFill(TypeId type) =>
        StructHeld(type) is not { } declaration
            || (!SizeFields.TryGetValue(Module.Text(declaration.Key), out int field) || field >= 0) && Fields(declaration).All(item => CanFill(item.Type));

    private StructDecl? StructHeld(TypeId type)
    {
        TypeNode node = Module.Types[type.Index];
        while (node.Kind == TypeKind.Array)
        {
            node = Module.Types[node.A];
        }

        return node.Kind == TypeKind.Struct && Module.Structs[node.A] is var declaration && declaration.Layout != StructLayoutKind.Explicit ? declaration : null;
    }

    private IEnumerable<FieldDecl> Fields(StructDecl declaration) =>
        Enumerable.Range(declaration.Fields.Start, declaration.Fields.Count).Select(index => Module.Fields[index]);

    public int OwnerOf(string key)
    {
        int only = -1;
        int count = 0;
        for (int i = 0; i < Owners.Count; i++)
        {
            if (Owners[i].Key != key || Owners[i].Lent)
            {
                continue;
            }

            if (Owners[i].SlotTable.Length == 0)
            {
                return i;
            }

            only = i;
            count++;
        }

        return count == 1 ? only : -1;
    }

    public int OwnerOfSlot(string key, string table, string release) =>
        Owners.FindIndex(owner => owner.Key == key && owner.SlotTable == table && owner.Release == release);

    public int HandleOf(TypeId type)
    {
        TypeNode node = Module.Types[type.Index];
        if (node.Kind != TypeKind.Ptr || Module.Types[node.A] is not { Kind: TypeKind.Opaque or TypeKind.Struct } pointee)
        {
            return -1;
        }

        int owner = OwnerOf(Module.Text(pointee.Kind == TypeKind.Opaque ? Module.Opaques[pointee.A].Key : Module.Structs[pointee.A].Key));
        return owner >= 0 && Owners[owner].IsHandle ? owner : -1;
    }

    public void RefuseUnheldCallbacks()
    {
        bool Unheld(FunctionShape shape) => shape.Params.Exists(item => item.Role == ParamRole.Callback && item.Scope is CallbackScope.Owner or CallbackScope.Kept && item.Holder == ParamShape.None);

        for (int i = 0; i < Functions.Count; i++)
        {
            FunctionShape shape = Functions[i];
            if (shape.IsProjected && !shape.Release && Unheld(shape))
            {
                shape.Refusal = ProjectionAnalyzer.ReasonContext;
                Functions[i] = shape;
                Refusals.Add(new Refusal(shape.Key, ProjectionAnalyzer.ReasonContext));
            }
        }

        foreach (StructMethods set in StructMethods)
        {
            foreach (SlotShape slot in set.Methods.Where(slot => Unheld(slot.Shape)).ToList())
            {
                set.Methods.Remove(slot);
                Refusals.Add(new Refusal(slot.Shape.Key, ProjectionAnalyzer.ReasonContext));
            }
        }

        StructMethods.RemoveAll(set => set.Methods.Count == 0);
        Refusals.Sort((a, b) => string.CompareOrdinal(a.Key, b.Key));
    }

    public void LeaveCallbackSlotsUnanswered(Func<ParamShape, bool>? passedBack = null)
    {
        foreach (SlotShape slot in Tables.Concat(ContextTables).Concat(ElementTables).SelectMany(table => table.Slots))
        {
            if (slot.ReverseRefusal.Length == 0 && slot.Shape.Params.Exists(item => item.Role == ParamRole.Callback && passedBack?.Invoke(item) != true))
            {
                slot.ReverseRefusal = CallbackRefusal;
            }
        }
    }

    public int LentOf(TypeId pointer)
    {
        TypeNode node = Module.Types[pointer.Index];
        if (node.Kind != TypeKind.Ptr)
        {
            return -1;
        }

        TypeNode pointee = Module.Types[node.A];
        string key = pointee.Kind == TypeKind.Struct ? Module.Text(Module.Structs[pointee.A].Key)
            : pointee.Kind == TypeKind.Opaque ? Module.Text(Module.Opaques[pointee.A].Key)
            : string.Empty;
        return key.Length == 0 ? -1 : Owners.FindIndex(owner => owner.Key == key && owner.Lent);
    }

    public int ElementHandleOf(TypeId element) => HandleOf(element) is var handle and >= 0 ? handle : LentOf(element);

    public int AnyOwnerOf(string key) => Owners.FindIndex(owner => owner.Key == key && !owner.Lent);

    public string OwnerName(int owner)
    {
        OwnerInfo info = Owners[owner];
        string name = TypeName(info.Key);
        if (info.Lent)
        {
            bool taken = Enumerable.Range(0, Owners.Count).Any(other => Owners[other].Key == info.Key && !Owners[other].Lent && OwnerName(other) == name);
            return taken ? name + LentSuffix : name;
        }

        bool shared = info.SlotTable.Length > 0 && Owners.Count(other => other.Key == info.Key && !other.Lent) > 1;
        return shared ? TypeName(info.SlotTable) + name : name;
    }

    public int StructOf(string key)
    {
        for (int i = 0; i < Structs.Count; i++)
        {
            if (Structs[i].Key == key)
            {
                return i;
            }
        }

        return -1;
    }

    public string FieldName(string structKey, string field) =>
        Chosen(structKey + "." + field, NameKind.Members) ?? NameRules.Name(field, Options.Prefixes, Options.StyleOf(NameKind.Members));

    public int TableOf(string key)
    {
        for (int i = 0; i < Tables.Count; i++)
        {
            if (Tables[i].Key == key)
            {
                return i;
            }
        }

        return -1;
    }

    public string SlotName(string tableKey, string field) =>
        Chosen(tableKey + "." + field, NameKind.Functions) ?? NameRules.Name(field, Options.Prefixes, Options.StyleOf(NameKind.Functions));

    public string FunctionName(string key) =>
        Chosen(key, NameKind.Functions) ?? NameRules.Name(key, Options.Prefixes, Options.StyleOf(NameKind.Functions));

    /// <summary>The part of the name of a callback type that says which function, slot or field takes it.</summary>
    public string CallbackOwner(FunctionShape shape)
    {
        IEnumerable<(string Key, string Name)> holders = Tables.Concat(ContextTables).Concat(ElementTables).Select(table => (table.Key, table.Name))
            .Concat(StructMethods.Select(set => (set.Key, TypeName(set.Key))));
        foreach ((string key, string name) in holders)
        {
            if (shape.Key.StartsWith(key + ".", StringComparison.Ordinal))
            {
                return name + Capitalized(SlotName(key, shape.Key[(key.Length + 1)..]));
            }
        }

        return Capitalized(FunctionName(shape.Key));
    }

    public static string Capitalized(string name) => name.Length == 0 ? name : char.ToUpperInvariant(name[0]) + name[1..];

    public string TypeName(string key) =>
        Chosen(key, NameKind.Types) ?? NameRules.Name(key, Options.Prefixes, Options.StyleOf(NameKind.Types));

    public string MemberName(string enumKey, string cName) =>
        Chosen(cName, NameKind.Members) ?? NameRules.Name(cName, Options.Prefixes, Options.StyleOf(NameKind.Members), enumKey);

    public string ConstantName(string cName) =>
        Chosen(cName, NameKind.Members) ?? NameRules.Name(cName, Options.Prefixes, Options.StyleOf(NameKind.Members));

    public string ParameterName(string functionKey, string parameter, int index) =>
        Chosen(functionKey + "." + parameter, NameKind.Parameters)
            ?? Chosen(functionKey + "." + index.ToString(System.Globalization.CultureInfo.InvariantCulture), NameKind.Parameters)
            ?? NameRules.Name(parameter, [], Options.StyleOf(NameKind.Parameters));

    public string CallbackParameterName(CallbackParamShape parameter, int position) =>
        parameter.Name is { } name
            ? NameRules.Name(name, [], Options.StyleOf(NameKind.Parameters))
            : "arg" + position.ToString(System.Globalization.CultureInfo.InvariantCulture);

    public string? Chosen(string key, NameKind kind)
    {
        if (!Options.Names.TryGetValue(key, out string? name))
        {
            return null;
        }

        return Options.RestylesNames ? NameRules.Restyle(name, Options.StyleOf(kind)) : name;
    }
}
