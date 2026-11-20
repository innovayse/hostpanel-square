using Innovayse.Hostpanel.Plugins.Square.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Square.Domain;

/// <summary>
/// A Square order as the plugin understands it, free of any wire format. A payment link creates one order and the payer
/// pays it.
/// </summary>
/// <param name="Id">The Square order id; the gateway order id of this plugin.</param>
/// <param name="State">The order state word exactly as Square wrote it, for example <c>COMPLETED</c>.</param>
/// <param name="TenderPaymentIds">
/// The payment id of each tender of the order, in order; <see langword="null"/> for a tender that names no payment.
/// </param>
/// <param name="Version">
/// The version of the order, which a change must name so it never overwrites one made since; <see langword="null"/>
/// when Square sent none.
/// </param>
internal sealed record SquareOrder(
    string? Id, string? State, IReadOnlyList<string?> TenderPaymentIds, long? Version = null)
{
    /// <summary>
    /// Gets the parsed state; a word the plugin does not act on reads as <see cref="SquareOrderState.Unknown"/>.
    /// </summary>
    public SquareOrderState Kind => SquareWire.OrderState(State);

    /// <summary>
    /// Tells whether this answer is for the order that was asked about. Every use of an answer checks it first, so an
    /// answer for another order is never paid or refunded in the name of the one asked for.
    /// </summary>
    /// <param name="requestedId">The order id the host asked about.</param>
    /// <returns><see langword="true"/> when the answer carries exactly that id.</returns>
    public bool IsFor(string requestedId)
    {
        return string.Equals(Id, requestedId, StringComparison.Ordinal);
    }

    /// <summary>
    /// Gets the payment that settles the order, when the order is the one asked for, is completed and was paid by
    /// exactly one tender that names a payment. An order paid in parts, or by a tender without a payment, has no single
    /// payment the plugin could check or refund.
    /// </summary>
    /// <param name="requestedId">The order id the host asked about.</param>
    /// <returns>The payment id to read, or <see langword="null"/> when there is none.</returns>
    public string? SettlingPaymentId(string requestedId)
    {
        if (!IsFor(requestedId) || Kind != SquareOrderState.Completed || TenderPaymentIds.Count != 1)
        {
            return null;
        }

        return string.IsNullOrEmpty(TenderPaymentIds[0]) ? null : TenderPaymentIds[0];
    }

    /// <summary>
    /// Gets the version to cancel the order at, when the order can still be cancelled: it is open or still a draft (a
    /// payment link order is a draft until the buyer opens the checkout page), nothing was paid on it, and Square told
    /// its version. An order that is completed, already cancelled, tendered or of a state the
    /// plugin does not know is left alone, because the money, if any, goes back through a refund.
    /// </summary>
    /// <returns>The version of the unpaid order, or <see langword="null"/> when it cannot be cancelled.</returns>
    public long? CancellableVersion()
    {
        return Kind is SquareOrderState.Open or SquareOrderState.Draft && TenderPaymentIds.Count == 0 ? Version : null;
    }
}
