namespace Innovayse.Hostpanel.Plugins.Square.Domain.Enums;

/// <summary>
/// The state of a Square order as the Orders API reports it. Read with <see cref="SquareWire.Parse{TEnum}"/>; only the
/// states the plugin acts on are named, every other word reads as <see cref="Unknown"/>. Values start at 1.
/// </summary>
internal enum SquareOrderState
{
    /// <summary>A state the plugin does not act on (a draft, an open order or a word added later); treated as not finished.</summary>
    Unknown = 1,

    /// <summary>The order is closed after it was paid.</summary>
    Completed = 2,

    /// <summary>The order was cancelled and can no longer be paid.</summary>
    Canceled = 3,
}
