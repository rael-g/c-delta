namespace System.Runtime.CompilerServices;

/// <summary>Names the parameters of a method that the compiler passes to the constructor of an interpolated string handler.</summary>
[AttributeUsage(AttributeTargets.Parameter, Inherited = false)]
public sealed class InterpolatedStringHandlerArgumentAttribute : Attribute
{
    /// <summary>Passes the parameter named <c>argument</c>.</summary>
    public InterpolatedStringHandlerArgumentAttribute(string argument) => Arguments = [argument];

    /// <summary>Passes the parameters named in <c>arguments</c>, in order.</summary>
    public InterpolatedStringHandlerArgumentAttribute(params string[] arguments) => Arguments = arguments;

    /// <summary>The names of the parameters passed.</summary>
    public string[] Arguments { get; }
}
