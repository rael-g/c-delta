namespace CDelta.Projection.CSharp;

internal readonly record struct ProjectionMember(string Key, string Name, string Parameters, string Return, List<string> Body, bool Instance, string Constraint = "", bool Allocates = false);
