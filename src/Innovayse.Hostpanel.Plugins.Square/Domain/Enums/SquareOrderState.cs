namespace Innovayse.Hostpanel.Plugins.Square.Domain.Enums;

/// <summary>
/// The state of a Square order as the Orders API reports it. Read with <see cref="SquareWire.Parse{TEnum}"/>; only the
/// state the plugin acts on is named, every other word (open, draft, canceled or one added later) reads as
/// <see cref="Unknown"/>. Values start at 1.
/// </summary>
internal enum SquareOrderState
{
    /// <summary>A state the plugin does not act on; treated as not finished, so it credits nothing.</summary>
    Unknown = 1,

    /// <summary>The order is closed after it was paid.</summary>
    Completed = 2,
}
