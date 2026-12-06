namespace System;

/// <summary>A <c>T</c> and a flag that tells whether it is present; the type of <c>T?</c>.</summary>
public struct Nullable<T> where T : struct
{
    private T _value;
    private bool _hasValue;

    /// <summary>Makes a value that holds <c>value</c>.</summary>
    public Nullable(T value)
    {
        _value = value;
        _hasValue = true;
    }

    /// <summary>Whether a value is present.</summary>
    public bool HasValue => _hasValue;

    /// <summary>The value; reading it when none is present panics.</summary>
    public T Value => _value;

    /// <summary>Returns the value, or <c>default</c> when none is present.</summary>
    public T GetValueOrDefault() => _hasValue ? _value : default;

    /// <summary>Returns the value, or <c>defaultValue</c> when none is present.</summary>
    public T GetValueOrDefault(T defaultValue) => _hasValue ? _value : defaultValue;

    /// <summary>Converts a <c>T</c> to a present value.</summary>
    public static implicit operator T?(T value) => new T?(value);
}
