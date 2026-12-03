using System.Text.Json;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Square.Domain;
using Innovayse.Hostpanel.Plugins.Square.Infrastructure.Dtos;

namespace Innovayse.Hostpanel.Plugins.Square.Infrastructure;

/// <summary>Builds the JSON bodies this plugin sends to Square.</summary>
internal static class SquareRequests
{
    /// <summary>The longest reference an order holds at Square, in UTF-16 characters.</summary>
    private const int ReferenceMaxLength = 40;

    /// <summary>The most characters Square takes for the note stored on the payment.</summary>
    private const int NoteMaxLength = 500;

    /// <summary>The word of the order state that cancels an order, as the update-order call takes it.</summary>
    private const string CanceledState = "CANCELED";

    /// <summary>
    /// Builds the create-payment-link body: an order on Square's own checkout page, with the payer returned to the
    /// host's URL whatever the outcome (the host reads the outcome from the status, not from the URL). The order carries
    /// the host's order number as its reference and the given lines, and the order number is also kept as the note of
    /// the resulting payment. Over-long texts are cut to Square's limits.
    /// </summary>
    /// <param name="instruction">The host's payment instruction.</param>
    /// <param name="currency">The currency of the amount.</param>
    /// <param name="locationId">The Square location the payment is taken at.</param>
    /// <param name="lines">The lines of the order; their total is the amount of the instruction.</param>
    /// <param name="buyerEmail">The payer's address to prefill, or <see langword="null"/> to prefill nothing.</param>
    /// <param name="merchantSupportEmail">The address the page shows for questions, or <see langword="null"/>.</param>
    /// <param name="methods">The wallet methods the administrator set; nothing is sent for those left unset.</param>
    /// <param name="idempotencyKey">The idempotency key of the call.</param>
    /// <returns>The JSON body.</returns>
    public static string CreatePaymentLink(
        PaymentInstruction instruction,
        SquareCurrency currency,
        string locationId,
        IReadOnlyList<SquareOrderLine> lines,
        string? buyerEmail,
        string? merchantSupportEmail,
        SquareAcceptedMethods methods,
        string idempotencyKey)
    {
        var order = new SquareOrderRequestWire(
            locationId,
            SquareText.Limit(instruction.OrderNumber, ReferenceMaxLength),
            lines
                .Select(l => new SquareLineItemWire(l.Name, l.Quantity, new SquareMoneyWire(l.UnitAmountMinor, currency.Alpha)))
                .ToList());
        var options = new SquareCheckoutOptionsWire(
            instruction.ReturnUrl,
            merchantSupportEmail,
            methods.IsUnset
                ? null
                : new SquareAcceptedMethodsWire(
                    methods.ApplePay, methods.GooglePay, methods.CashAppPay, methods.AfterpayClearpay));
        var body = new SquarePaymentLinkRequestWire(
            idempotencyKey,
            order,
            options,
            SquareText.Limit(instruction.OrderNumber, NoteMaxLength),
            buyerEmail is null ? null : new SquarePrePopulatedDataWire(buyerEmail));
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

    /// <summary>Builds the body that cancels an order, at the version that was read.</summary>
    /// <param name="locationId">The Square location the order belongs to.</param>
    /// <param name="version">The version of the order that was read.</param>
    /// <param name="idempotencyKey">The idempotency key of the call.</param>
    /// <returns>The JSON body.</returns>
    public static string CancelOrder(string locationId, long version, string idempotencyKey)
    {
        var body = new SquareOrderUpdateRequestWire(
            idempotencyKey, new SquareOrderUpdateWire(locationId, version, CanceledState));
        return JsonSerializer.Serialize(body);
    }
}
