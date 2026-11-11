using System.Text.Json.Nodes;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Square.Domain;

namespace Innovayse.Hostpanel.Plugins.Square.Infrastructure;

/// <summary>Builds the JSON bodies this plugin sends to Square.</summary>
internal static class SquareRequests
{
    /// <summary>The most characters Square takes for the name of the item a payment link charges.</summary>
    private const int NameMaxLength = 255;

    /// <summary>The most characters Square takes for the note stored on the payment.</summary>
    private const int NoteMaxLength = 500;

    /// <summary>
    /// Builds the create-payment-link body: one item on Square's own checkout page, with the payer returned to the host's
    /// URL whatever the outcome (the host reads the outcome from the status, not from the URL). The order number is kept as
    /// the note of the resulting payment. Over-long texts are cut to Square's limits.
    /// </summary>
    /// <param name="instruction">The host's payment instruction.</param>
    /// <param name="currency">The currency of the amount.</param>
    /// <param name="locationId">The Square location the payment is taken at.</param>
    /// <param name="idempotencyKey">The idempotency key of the call.</param>
    /// <returns>The JSON body.</returns>
    public static string CreatePaymentLink(PaymentInstruction instruction, SquareCurrency currency, string locationId, string idempotencyKey)
    {
        var name = string.IsNullOrWhiteSpace(instruction.Description) ? instruction.OrderNumber : instruction.Description;
        var body = new JsonObject
        {
            ["idempotency_key"] = idempotencyKey,
            ["quick_pay"] = new JsonObject
            {
                ["name"] = SquareText.Limit(name, NameMaxLength),
                ["price_money"] = Money(currency.Alpha, instruction.AmountMinor),
                ["location_id"] = locationId,
            },
            ["checkout_options"] = new JsonObject { ["redirect_url"] = instruction.ReturnUrl },
            ["payment_note"] = SquareText.Limit(instruction.OrderNumber, NoteMaxLength),
        };

        return body.ToJsonString();
    }

    /// <summary>Builds the refund body for a payment.</summary>
    /// <param name="paymentId">The Square payment id.</param>
    /// <param name="currency">The currency of the payment.</param>
    /// <param name="amountMinor">The amount to refund, in minor units.</param>
    /// <param name="idempotencyKey">The idempotency key of the refund.</param>
    /// <returns>The JSON body.</returns>
    public static string Refund(string paymentId, SquareCurrency currency, long amountMinor, string idempotencyKey)
    {
        var body = new JsonObject
        {
            ["idempotency_key"] = idempotencyKey,
            ["payment_id"] = paymentId,
            ["amount_money"] = Money(currency.Alpha, amountMinor),
        };

        return body.ToJsonString();
    }

    /// <summary>Builds a Square money object; Square takes the amount as a whole number of minor units.</summary>
    /// <param name="currencyAlpha">The alphabetic currency code.</param>
    /// <param name="amountMinor">The amount in minor units.</param>
    /// <returns>The JSON object.</returns>
    private static JsonObject Money(string currencyAlpha, long amountMinor)
    {
        return new JsonObject
        {
            ["amount"] = amountMinor,
            ["currency"] = currencyAlpha,
        };
    }
}
