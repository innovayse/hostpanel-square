using Innovayse.Hostpanel.Plugins.Square.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Square.Domain;

/// <summary>
/// The proof that an order was paid. It exists only when the order named one settling payment, the payment is that
/// payment and belongs to the order, is completed, and carries a known currency and a positive whole amount. A status
/// read and a refund both rest on it, so the two can never disagree about what counts as paid.
/// </summary>
/// <param name="PaymentId">The Square payment id that settled the order.</param>
/// <param name="RawStatus">The payment status word as Square wrote it.</param>
/// <param name="Currency">The currency of the payment.</param>
/// <param name="AmountMinor">The amount Square took, in minor units; above zero.</param>
/// <param name="RefundedMinor">
/// The total refunded so far, or <see langword="null"/> when Square's figure cannot be read.
/// </param>
/// <param name="RefundIds">The ids of the refunds made against the payment.</param>
internal sealed record SquareSettlement(
    string PaymentId,
    string? RawStatus,
    SquareCurrency Currency,
    long AmountMinor,
    long? RefundedMinor,
    IReadOnlyList<string?> RefundIds)
{
    /// <summary>Builds the proof from the payment an order names.</summary>
    /// <param name="settlingPaymentId">
    /// The payment the order names (<see cref="SquareOrder.SettlingPaymentId"/>), or <see langword="null"/> when it
    /// names none.
    /// </param>
    /// <param name="payment">The payment that was read, or <see langword="null"/> when none was.</param>
    /// <param name="orderId">The order id the host asked about.</param>
    /// <returns>The proof, or <see langword="null"/> when any condition is not met.</returns>
    public static SquareSettlement? TryCreate(string? settlingPaymentId, SquarePayment? payment, string orderId)
    {
        if (settlingPaymentId is null
            || payment is null
            || !payment.Settles(settlingPaymentId, orderId)
            || payment.Kind != SquarePaymentStatus.Completed)
        {
            return null;
        }

        var currency = SquareCurrencies.FromAlpha(payment.Amount?.CurrencyCode);
        var amountMinor = payment.Amount?.AmountMinor;
        if (currency is null || amountMinor is null or <= 0)
        {
            return null;
        }

        return new SquareSettlement(
            settlingPaymentId, payment.Status, currency, amountMinor.Value, payment.RefundedMinor(), payment.RefundIds);
    }
}
