using Innovayse.Hostpanel.Plugins.Square.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Square.Domain;

/// <summary>A dispute as Square reports it, reduced to what decides whether a payment was taken back.</summary>
/// <param name="PaymentId">The id of the disputed payment.</param>
/// <param name="State">The state word Square reported.</param>
internal sealed record SquareDispute(string? PaymentId, string? State)
{
    /// <summary>Gets the state as the plugin reads it.</summary>
    public SquareDisputeState Kind => SquareWire.DisputeState(State);

    /// <summary>Tells whether the dispute took a payment back: it names the payment and was lost or accepted.</summary>
    /// <param name="paymentId">The payment id.</param>
    /// <returns><see langword="true"/> when the payer keeps the money of that payment.</returns>
    public bool TookBack(string paymentId)
    {
        return string.Equals(PaymentId, paymentId, StringComparison.Ordinal)
            && Kind is SquareDisputeState.Lost or SquareDisputeState.Accepted;
    }
}
