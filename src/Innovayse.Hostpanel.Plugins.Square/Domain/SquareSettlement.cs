using Innovayse.Hostpanel.Plugins.Square.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Square.Domain;

/// <summary>
/// The proof that an order was paid. It exists only when the order named one settling payment, the payment is that
/// payment and belongs to the order, is completed, and carries a known currency and a positive whole amount. A status
/// read and a refund both rest on it, so the two can never disagree about what counts as paid.
/// </summary>
/// <param name="PaymentId">
/// The Square payment id that settled the order; for an order paid with several tenders the ids of their payments
/// joined by <see cref="PaymentIdSeparator"/>, in the order of the tenders.
/// </param>
/// <param name="RawStatus">The payment status word as Square wrote it.</param>
/// <param name="Currency">The currency of the payment.</param>
/// <param name="AmountMinor">The amount Square took in all the payments, in minor units; above zero.</param>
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
    /// <summary>
    /// The character that joins the payment ids of an order paid with several tenders. A Square id is letters and
    /// digits, so the character never occurs in one.
    /// </summary>
    public const char PaymentIdSeparator = '+';

    /// <summary>Gets a value saying whether one payment settled the order, which is what a refund needs.</summary>
    public bool IsSinglePayment => !PaymentId.Contains(PaymentIdSeparator);

    /// <summary>Splits the transaction id the plugin reported back into the payment ids it holds.</summary>
    /// <param name="transactionId">The transaction id, one payment id or several joined by the separator.</param>
    /// <returns>The payment ids.</returns>
    public static IReadOnlyList<string> SplitPaymentIds(string transactionId)
    {
        return transactionId.Split(PaymentIdSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    /// <summary>
    /// Builds the proof from every payment an order names. One payment is proven by <see cref="TryCreate"/>; several
    /// are proven only when each of them is, all in one currency, and the amounts and refunds are added.
    /// </summary>
    /// <param name="paymentIds">The payment ids the order names.</param>
    /// <param name="payments">The payments that were read, in the same order as <paramref name="paymentIds"/>.</param>
    /// <param name="orderId">The order id the host asked about.</param>
    /// <returns>The proof, or <see langword="null"/> when any payment does not check out.</returns>
    public static SquareSettlement? TryCreateAll(
        IReadOnlyList<string> paymentIds, IReadOnlyList<SquarePayment?> payments, string orderId)
    {
        if (paymentIds.Count == 0 || paymentIds.Count != payments.Count)
        {
            return null;
        }

        var parts = new List<SquareSettlement>(paymentIds.Count);
        for (var i = 0; i < paymentIds.Count; i++)
        {
            if (TryCreate(paymentIds[i], payments[i], orderId) is not { } part)
            {
                return null;
            }

            parts.Add(part);
        }

        if (parts.Count == 1)
        {
            return parts[0];
        }

        if (parts.Any(p => p.Currency.Alpha != parts[0].Currency.Alpha))
        {
            return null;
        }

        var amount = 0L;
        long? refunded = 0;
        foreach (var part in parts)
        {
            // An amount that would overflow is not a payment this plugin can vouch for.
            if (part.AmountMinor > long.MaxValue - amount)
            {
                return null;
            }

            amount += part.AmountMinor;
            refunded = refunded is null || part.RefundedMinor is null || part.RefundedMinor > long.MaxValue - refunded
                ? null
                : refunded + part.RefundedMinor;
        }

        return new SquareSettlement(
            string.Join(PaymentIdSeparator, parts.Select(p => p.PaymentId)),
            parts[0].RawStatus,
            parts[0].Currency,
            amount,
            refunded,
            parts.SelectMany(p => p.RefundIds).ToList());
    }

    /// <summary>Builds the proof from the payment an order names.</summary>
    /// <param name="settlingPaymentId">
    /// The payment the order names (<see cref="SquareOrder.SettlingPaymentIds"/>), or <see langword="null"/> for none.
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
