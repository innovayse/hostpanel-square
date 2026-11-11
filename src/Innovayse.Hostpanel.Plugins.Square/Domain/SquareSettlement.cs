using Innovayse.Hostpanel.Plugins.Square.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Square.Domain;

/// <summary>
/// The proof that an order was paid. It exists only when the order is the one asked for, is completed, was paid by one
/// payment that is completed, belongs to that order and carries a known currency and a positive whole amount. A status
/// read and a refund both rest on it, so the two can never disagree about what counts as paid.
/// </summary>
/// <param name="PaymentId">The Square payment id that settled the order.</param>
/// <param name="RawStatus">The payment status word as Square wrote it.</param>
/// <param name="Currency">The currency of the payment.</param>
/// <param name="AmountMinor">The amount Square took, in minor units; above zero.</param>
/// <param name="RefundedMinor">The total refunded so far, or <see langword="null"/> when Square's figure cannot be read.</param>
internal sealed record SquareSettlement(string PaymentId, string? RawStatus, SquareCurrency Currency, long AmountMinor, long? RefundedMinor)
{
    /// <summary>Builds the proof from an order and the payment it names.</summary>
    /// <param name="order">The order as Square reports it.</param>
    /// <param name="payment">The payment the order names, or <see langword="null"/> when none was read.</param>
    /// <param name="requestedId">The order id the host asked about.</param>
    /// <returns>The proof, or <see langword="null"/> when any condition is not met.</returns>
    public static SquareSettlement? TryCreate(SquareOrder order, SquarePayment? payment, string requestedId)
    {
        var paymentId = order.SettlingPaymentId(requestedId);
        if (paymentId is null || payment is null || !payment.Settles(paymentId, requestedId) || payment.Kind != SquarePaymentStatus.Completed)
        {
            return null;
        }

        var currency = SquareCurrencies.FromAlpha(payment.Amount?.CurrencyCode);
        var amountMinor = payment.Amount?.AmountMinor;
        if (currency is null || amountMinor is null or <= 0)
        {
            return null;
        }

        return new SquareSettlement(paymentId, payment.Status, currency, amountMinor.Value, payment.RefundedMinor());
    }
}
