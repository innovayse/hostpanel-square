namespace Innovayse.Hostpanel.Plugins.Square.Domain.Enums;

/// <summary>
/// The status of a Square payment as the Payments API reports it. Read with <see cref="SquareWire.Parse{TEnum}"/>; only
/// the status that proves money was taken is named, every other word reads as <see cref="Unknown"/>. Values start at 1.
/// </summary>
internal enum SquarePaymentStatus
{
    /// <summary>A status other than completed (approved, pending, cancelled, failed or a word added later); never counts as paid.</summary>
    Unknown = 1,

    /// <summary>The payment was captured and the money is the merchant's.</summary>
    Completed = 2,
}
