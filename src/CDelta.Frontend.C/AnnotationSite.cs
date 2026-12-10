using CDelta.Diagnostics;

namespace CDelta.Frontend.C;

public sealed record AnnotationSite(string Owner, string Field, int Parameter, string Name, Location Where);
