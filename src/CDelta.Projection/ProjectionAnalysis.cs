using CDelta.Ir;

namespace CDelta.Projection;

public sealed class ProjectionAnalysis(Module module, ProjectionOptions options, string projectNamespace)
{
    public Module Module { get; } = module;

    public ProjectionOptions Options { get; } = options;

    public string Namespace { get; } = projectNamespace;

    public List<OwnerInfo> Owners { get; } = [];

    public List<StatusType> StatusTypes { get; } = [];

    public List<TableShape> Tables { get; } = [];

    public List<TableField> TableFields { get; } = [];

    public List<StructShape> Structs { get; } = [];

    public List<TableShape> ContextTables { get; } = [];

    public List<FunctionShape> Functions { get; } = [];

    public List<Refusal> Refusals { get; } = [];

    public List<StructMethods> StructMethods { get; } = [];

    public List<MisplacedDefault> MisplacedDefaults { get; } = [];

    public List<string> Enums { get; } = [];

    public List<ProjectionConstant> Constants { get; } = [];

    public int OwnerOf(string key)
    {
        int only = -1;
        int count = 0;
        for (int i = 0; i < Owners.Count; i++)
        {
            if (Owners[i].Key != key)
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
        if (node.Kind != TypeKind.Ptr || Module.Types[node.A] is not { Kind: TypeKind.Opaque } pointee)
        {
            return -1;
        }

        int owner = OwnerOf(Module.Text(Module.Opaques[pointee.A].Key));
        return owner >= 0 && Owners[owner].IsHandle ? owner : -1;
    }

    public int AnyOwnerOf(string key) => Owners.FindIndex(owner => owner.Key == key);

    public string OwnerName(int owner)
    {
        OwnerInfo info = Owners[owner];
        string name = TypeName(info.Key);
        bool shared = info.SlotTable.Length > 0 && Owners.Count(other => other.Key == info.Key) > 1;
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

    public string? Chosen(string key, NameKind kind)
    {
        if (!Options.Names.TryGetValue(key, out string? name))
        {
            return null;
        }

        return Options.RestylesNames ? NameRules.Restyle(name, Options.StyleOf(kind)) : name;
    }
}
