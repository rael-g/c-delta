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
        for (int i = 0; i < Owners.Count; i++)
        {
            if (Owners[i].Key == key)
            {
                return i;
            }
        }

        return -1;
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
        Options.Names.TryGetValue(structKey + "." + field, out string? name) ? name : NameRules.Name(field, Options.Prefixes, Options.StyleOf(NameKind.Members));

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
        Options.Names.TryGetValue(tableKey + "." + field, out string? name) ? name : NameRules.Name(field, Options.Prefixes, Options.StyleOf(NameKind.Functions));

    public string FunctionName(string key) =>
        Options.Names.TryGetValue(key, out string? name) ? name : NameRules.Name(key, Options.Prefixes, Options.StyleOf(NameKind.Functions));

    public string TypeName(string key) =>
        Options.Names.TryGetValue(key, out string? name) ? name : NameRules.Name(key, Options.Prefixes, Options.StyleOf(NameKind.Types));

    public string MemberName(string enumKey, string cName) =>
        Options.Names.TryGetValue(cName, out string? name) ? name : NameRules.Name(cName, Options.Prefixes, Options.StyleOf(NameKind.Members), enumKey);

    public string ConstantName(string cName) =>
        Options.Names.TryGetValue(cName, out string? name) ? name : NameRules.Name(cName, Options.Prefixes, Options.StyleOf(NameKind.Members));

    public string ParameterName(string functionKey, string parameter, int index) =>
        Options.Names.TryGetValue(functionKey + "." + parameter, out string? name)
            ? name
            : Options.Names.TryGetValue(functionKey + "." + index.ToString(System.Globalization.CultureInfo.InvariantCulture), out string? byPosition)
                ? byPosition
                : NameRules.Name(parameter, [], Options.StyleOf(NameKind.Parameters));
}
