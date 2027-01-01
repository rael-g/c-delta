using CDelta.Projection;

namespace CDelta.Projection.CSharp;

internal partial class ProjectionEmitter
{
    private const string SignaturesSuffix = "Signatures";
    private const string ExportsSuffix = "Exports";

    /// <summary>The templates of the exports a package may write with the projected signature.</summary>
    protected virtual string EmitExports()
    {
        var templates = new List<ExportTemplate>();
        foreach (FunctionShape shape in Analysis.Exports.OrderBy(shape => shape.Key, StringComparer.Ordinal))
        {
            templates.Add(shape.Refusal.Length > 0 ? ExportTemplate.Refused(shape.Key, shape.Refusal) : Template(shape));
        }

        string stem = Analysis.Namespace[(Analysis.Namespace.LastIndexOf('.') + 1)..];
        return new ExportTemplates(Header(), Analysis.Namespace, stem + SignaturesSuffix, stem + ExportsSuffix, templates).Write();
    }

    private ExportTemplate Template(FunctionShape shape)
    {
        _signatureOnly = _exportSignature = true;
        ProjectionMember forward = Build(shape, Analysis.FunctionName(shape.Key), EnumerateMode.None);
        _signatureOnly = _exportSignature = false;
        (List<string> method, bool supported) = Trampoline(shape, forward, Identifier(shape.Key), _ => string.Empty, ExportTemplates.Target, shape.Key);
        if (!supported)
        {
            return ExportTemplate.Refused(shape.Key, ProjectionAnalysis.CallbackRefusal);
        }

        string rawReturn = Raw(shape.RawReturn);
        return new ExportTemplate(
            shape.Key,
            string.Empty,
            "(" + forward.Parameters + ") -> " + forward.Return,
            forward.Return + " " + ExportTemplates.Projected + shape.Key + "(" + forward.Parameters + ")",
            rawReturn + " " + ExportTemplates.Raw + shape.Key + "(" + string.Join(", ", shape.Params.Select(item => Raw(item.Type) + " " + Identifier(item.Name))) + ")",
            method);
    }
}
