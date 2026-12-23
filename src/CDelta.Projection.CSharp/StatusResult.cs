namespace CDelta.Projection.CSharp;

internal sealed record StatusResult(FunctionShape Shape, StatusType Status, string Condition, string ValueType, string Value, int FoldedOut, List<string> OnSuccess, List<string> OnFailure);
