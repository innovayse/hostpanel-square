using System.Text.Json;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Square.Domain;
using Innovayse.Hostpanel.Plugins.Square.Infrastructure.Dtos;

namespace Innovayse.Hostpanel.Plugins.Square.Infrastructure;

/// <summary>Builds the JSON bodies this plugin sends to Square.</summary>
internal static class SquareRequests
{
    /// <summary>The most characters Square takes for the name of the item a payment link charges.</summary>
    private const int NameMaxLength = 255;

    /// <summary>The most characters Square takes for the note stored on the payment.</summary>
    private const int NoteMaxLength = 500;

    /// <summary>
    /// Builds the create-payment-link body: one item on Square's own checkout page, with the payer returned to the
    /// host's URL whatever the outcome (the host reads the outcome from the status, not from the URL). The order number
    /// is kept as the note of the resulting payment. Over-long texts are cut to Square's limits.
    /// </summary>
    /// <param name="instruction">The host's payment instruction.</param>
    /// <param name="currency">The currency of the amount.</param>
    /// <param name="locationId">The Square location the payment is taken at.</param>
    /// <param name="idempotencyKey">The idempotency key of the call.</param>
    /// <returns>The JSON body.</returns>
    public static string CreatePaymentLink(
        PaymentInstruction instruction, SquareCurrency currency, string locationId, string idempotencyKey)
    {
        var name = string.IsNullOrWhiteSpace(instruction.Description)
            ? instruction.OrderNumber
            : instruction.Description;
        var body = new SquarePaymentLinkRequestWire(
            idempotencyKey,
            new SquareQuickPayWire(
                SquareText.Limit(name, NameMaxLength),
                new SquareMoneyWire(instruction.AmountMinor, currency.Alpha),
                locationId),
            new SquareCheckoutOptionsWire(instruction.ReturnUrl),
            SquareText.Limit(instruction.OrderNumber, NoteMaxLength));
        return JsonSerializer.Serialize(body);
    }

    /// <summary>
    /// Builds the refund body for a payment. The host's refund id is the reason, so a refund can be found again.
    /// </summary>
    /// <param name="paymentId">The Square payment id.</param>
    /// <param name="currency">The currency of the payment.</param>
    /// <param name="amountMinor">The amount to refund, in minor units.</param>
    /// <param name="hostRefundId">The host's refund id.</param>
    /// <param name="idempotencyKey">The idempotency key of the refund.</param>
    /// <returns>The JSON body.</returns>
    public static string Refund(
        string paymentId, SquareCurrency currency, long amountMinor, string hostRefundId, string idempotencyKey)
    {
        var body = new SquareRefundRequestWire(
            idempotencyKey, paymentId, new SquareMoneyWire(amountMinor, currency.Alpha), hostRefundId);
        return JsonSerializer.Serialize(body);
    }
}
