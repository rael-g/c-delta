namespace CDelta;

/// <summary>How a slot of a C table finds its object.</summary>
public enum CTableForm
{
    /// <summary>The slot takes a pointer to the table.</summary>
    Self,
    /// <summary>The slot takes a context pointer given beside the table.</summary>
    Context,
    /// <summary>The slot takes a pointer to an object whose first field points to the table.</summary>
    Object,
}
