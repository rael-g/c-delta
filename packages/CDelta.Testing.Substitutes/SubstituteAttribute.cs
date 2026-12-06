namespace CDelta.Testing.Substitutes;

/// <summary>Marks a <c>partial struct</c> as a substitute of <c>T</c>, which a compilation hook completes in test builds.</summary>
/// <typeparam name="T">An interface, or a struct with function pointer fields.</typeparam>
[AttributeUsage(AttributeTargets.Struct)]
public class SubstituteAttribute<T> : Attribute
{
    /// <summary>How many calls of each slot are kept for <c>Last</c>, <c>With</c> and indexing.</summary>
    public int History = 32;

    /// <summary>How many configurations one slot holds.</summary>
    public int Rules = 16;

    /// <summary>For a table, how many substitutes may be live at once when a slot has no way back.</summary>
    public int Capacity = 16;
}
