namespace Okisioli.Teacups.System;

/// <summary>Carries an item in an event notification.</summary>
/// <typeparam name="T">The type of the item.</typeparam>
/// <param name="item">The item associated with the event.</param>
public sealed class EventArgs<T>(T item) : global::System.EventArgs
{
    /// <summary>Gets the item associated with the event.</summary>
    public T Item { get; } = item;
}
