namespace System.Runtime.CompilerServices;

/// <summary>Names of the features of the corelib that C# checks for.</summary>
public static class RuntimeFeature
{
    /// <summary>The feature name for static virtual members in interfaces, which the corelib supports.</summary>
    public const string VirtualStaticsInInterfaces = nameof(VirtualStaticsInInterfaces);

    /// <summary>The feature name for default interface method bodies, which the corelib supports.</summary>
    public const string DefaultImplementationsOfInterfaces = nameof(DefaultImplementationsOfInterfaces);

    /// <summary>The feature name for calling conventions in unmanaged function pointer signatures, which the corelib supports.</summary>
    public const string UnmanagedSignatureCallingConvention = nameof(UnmanagedSignatureCallingConvention);

    /// <summary>The feature name for <c>ref</c> fields in <c>ref struct</c> types, which the corelib supports.</summary>
    public const string ByRefFields = nameof(ByRefFields);
}
