namespace Innovayse.Hostpanel.Plugins.Square.Domain.Enums;

/// <summary>
/// The state of a Square dispute (a charge-back). Only the two states in which the payer keeps the money are named;
/// every other word (an open, won or processing dispute, or one added later) reads as <see cref="Other"/>. Values start
/// at 1.
/// </summary>
internal enum SquareDisputeState
{
    /// <summary>A state in which the seller still holds the money or the outcome is not final.</summary>
    Other = 1,

    /// <summary>The dispute was lost: Square took the money back.</summary>
    Lost = 2,

    /// <summary>The seller accepted the dispute: the money goes back to the payer.</summary>
    Accepted = 3,
}
