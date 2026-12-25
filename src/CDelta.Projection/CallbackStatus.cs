namespace CDelta.Projection;

/// <summary>
/// How the status a callback returns is read: <see cref="FirstError"/> is what a trampoline
/// returns for a failure it has no value for, and a value that no success matches is an error.
/// </summary>
public readonly record struct CallbackStatus(Int128 FirstError, IReadOnlyList<Int128> Successes, bool NonNegative, Int128? Mask);
