using Innovayse.Hostpanel.Plugins.Square.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Square.Domain;

/// <summary>A Square payment as the plugin understands it, free of any wire format.</summary>
/// <param name="Id">The Square payment id; the transaction id this plugin reports and the id a refund names.</param>
/// <param name="Status">The payment status word exactly as Square wrote it, for example <c>COMPLETED</c>.</param>
/// <param name="OrderId">The id of the order the payment settles, or <see langword="null"/> when missing.</param>
/// <param name="Amount">The amount Square took, tips excluded, or <see langword="null"/> when missing.</param>
/// <param name="Refunded">
/// The total refunded so far; <see langword="null"/> when Square sends none, which means nothing was refunded.
/// </param>
/// <param name="RefundIds">The ids of the refunds made against the payment; empty when Square lists none.</param>
internal sealed record SquarePayment(
    string? Id,
    string? Status,
    string? OrderId,
    SquareMoney? Amount,
    SquareMoney? Refunded,
    IReadOnlyList<string?> RefundIds)
{
    /// <summary>
    /// Gets the parsed status; a word other than completed reads as <see cref="SquarePaymentStatus.Unknown"/>.
    /// </summary>
    public SquarePaymentStatus Kind => SquareWire.Parse(Status, SquarePaymentStatus.Unknown);

    /// <summary>
    /// Tells whether this answer is the payment that was asked for and settles the order asked about.
    /// </summary>
    /// <param name="paymentId">The payment id the order names.</param>
    /// <param name="orderId">The order id the host asked about.</param>
    /// <returns><see langword="true"/> when the answer carries exactly those two ids.</returns>
    public bool Settles(string paymentId, string orderId)
    {
        return string.Equals(Id, paymentId, StringComparison.Ordinal)
            && string.Equals(OrderId, orderId, StringComparison.Ordinal);
    }

    /// <summary>Reads the total refunded so far, which tells a retry of a refund from a new one.</summary>
    /// <returns>
    /// Zero when Square sends no refunded amount; the amount when it is a whole number that is not negative and is in
    /// the currency of the payment; otherwise <see langword="null"/>, which means the total cannot be read.
    /// </returns>
    public long? RefundedMinor()
    {
        if (Refunded is null)
        {
            return 0;
        }

        var sameCurrency = Amount?.CurrencyCode is { } currency
            && string.Equals(Refunded.CurrencyCode, currency, StringComparison.OrdinalIgnoreCase);
        return sameCurrency && Refunded.AmountMinor is >= 0 ? Refunded.AmountMinor : null;
    }
}
