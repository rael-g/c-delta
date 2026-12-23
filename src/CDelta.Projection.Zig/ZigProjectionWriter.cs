using CDelta.Projection;

namespace CDelta.Projection.Zig;

public static class ZigProjectionWriter
{
    public static ZigProjectionOutput Write(ProjectionAnalysis analysis, ZigRawLayer raw, string rawFile, bool isPublic) =>
        new ZigEmitter(analysis, raw, rawFile, isPublic).Run();
}
