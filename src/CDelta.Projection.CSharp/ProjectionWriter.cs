using System.Text;
using CDelta.Projection;

namespace CDelta.Projection.CSharp;

public static class ProjectionWriter
{
    public static ProjectionOutput Write(ProjectionAnalysis analysis, ProjectionWriterOptions options)
    {
        analysis.RefuseUnheldCallbacks();
        return new ProjectionEmitter(analysis, options).Run();
    }

    public static DotNetProjectionOutput WriteDotNet(ProjectionAnalysis analysis, ProjectionWriterOptions options)
    {
        DotNetRefusals.Apply(analysis);
        string source = new DotNetEmitter(analysis, options).Run().Source;
        var refusals = new StringBuilder();
        foreach (Refusal refusal in analysis.Refusals)
        {
            refusals.Append("skip ").Append(refusal.Key).Append(": ").Append(refusal.Reason).Append('\n');
        }

        return new DotNetProjectionOutput(source, refusals.ToString());
    }
}
