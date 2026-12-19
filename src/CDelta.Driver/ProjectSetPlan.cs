namespace CDelta.Driver;

public sealed record ProjectSetPlan(IReadOnlyList<ProjectPlan> Plans, IReadOnlyList<string> Failed);
