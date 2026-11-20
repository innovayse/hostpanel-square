namespace Innovayse.Hostpanel.Plugins.Square.Domain.Enums;

/// <summary>
/// The state of a Square order as the Orders API reports it. Read with <see cref="SquareWire"/>; only the states the
/// plugin acts on are named, every other word (one added later) reads as <see cref="Unknown"/>. Values start
/// at 1.
/// </summary>
internal enum SquareOrderState
{
    /// <summary>A state the plugin does not act on; treated as not finished, so it credits nothing.</summary>
    Unknown = 1,

    /// <summary>The order is closed after it was paid.</summary>
    Completed = 2,

    /// <summary>The order is open: made by a payment link and not paid yet.</summary>
    Open = 3,

    /// <summary>The order was cancelled, so it can no longer be paid.</summary>
    Canceled = 4,

    /// <summary>
    /// The order was made by a payment link and the buyer has not opened the checkout page yet; Square moves it to
    /// <see cref="Open"/> then. It is unpaid, and it is cancelled like an open order.
    /// </summary>
    Draft = 5,
}
