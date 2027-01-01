using System.Text;

namespace CDelta.Projection;

/// <summary>How an export of one C function is written with the projected signature, or why it cannot be.</summary>
public sealed record ExportTemplate(string Name, string Refusal, string Signature, string Projected, string Raw, IReadOnlyList<string> Method)
{
    public static ExportTemplate Refused(string name, string reason) => new(name, reason, string.Empty, string.Empty, string.Empty, []);
}

/// <summary>The export templates of one projection, as the text kept beside it.</summary>
public sealed record ExportTemplates(string Header, string Namespace, string SignaturesClass, string ExportsClass, IReadOnlyList<ExportTemplate> Functions)
{
    public const string Target = "@CDTARGET@";
    public const string Projected = "cdProjected_";
    public const string Raw = "cdRaw_";
    private const char FieldSeparator = '\u001f';
    private const char RecordSeparator = '\u001e';

    public string Write()
    {
        var text = new StringBuilder();
        text.Append(string.Join(FieldSeparator, Header, Namespace, SignaturesClass, ExportsClass));
        foreach (ExportTemplate item in Functions)
        {
            text.Append(RecordSeparator).Append(string.Join(FieldSeparator, item.Name, item.Refusal, item.Signature, item.Projected, item.Raw, string.Join('\n', item.Method)));
        }

        return text.ToString();
    }

    public static ExportTemplates Read(string text)
    {
        string[] records = text.Split(RecordSeparator);
        string[] head = records[0].Split(FieldSeparator);
        return new ExportTemplates(head[0], head[1], head[2], head[3], [.. records.Skip(1).Select(record =>
        {
            string[] fields = record.Split(FieldSeparator);
            return new ExportTemplate(fields[0], fields[1], fields[2], fields[3], fields[4], fields[5].Split('\n'));
        })]);
    }
}
