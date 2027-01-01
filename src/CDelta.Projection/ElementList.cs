namespace CDelta.Projection;

/// <summary>A sequence field of a struct and the callback of its elements that receives the context of the struct.</summary>
public sealed record ElementList(string ListField, string ElementKey, string ElementField);
