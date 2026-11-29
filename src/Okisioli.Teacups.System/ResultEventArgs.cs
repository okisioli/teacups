namespace Okisioli.Teacups.System;

/// <summary>Carries a Boolean result in an event notification.</summary>
/// <param name="result">The result associated with the event.</param>
public sealed class ResultEventArgs(bool result) : global::System.EventArgs
{
    /// <summary>Gets the result associated with the event.</summary>
    public bool Result { get; } = result;
}
