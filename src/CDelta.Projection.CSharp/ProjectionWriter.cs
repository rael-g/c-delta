using CDelta.Projection;

namespace CDelta.Projection.CSharp;

public static class ProjectionWriter
{
    public static ProjectionOutput Write(ProjectionAnalysis analysis, ProjectionWriterOptions options) =>
        new ProjectionEmitter(analysis, options).Run();
}
