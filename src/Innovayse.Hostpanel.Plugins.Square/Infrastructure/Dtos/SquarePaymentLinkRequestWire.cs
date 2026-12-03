using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Square.Infrastructure.Dtos;

/// <summary>The body of the create-payment-link call.</summary>
/// <param name="IdempotencyKey">The key that makes a repeat of the call return the first link.</param>
/// <param name="Order">The order the link charges, with its reference and its lines.</param>
/// <param name="CheckoutOptions">What happens after the checkout.</param>
/// <param name="PaymentNote">The note Square stores on the resulting payment.</param>
/// <param name="PrePopulatedData">
/// What the checkout page fills in for the payer, or <see langword="null"/> to fill in nothing.
/// </param>
internal sealed record SquarePaymentLinkRequestWire(
    [property: JsonPropertyName("idempotency_key")] string IdempotencyKey,
    [property: JsonPropertyName("order")] SquareOrderRequestWire Order,
    [property: JsonPropertyName("checkout_options")] SquareCheckoutOptionsWire CheckoutOptions,
    [property: JsonPropertyName("payment_note")] string PaymentNote,
    [property: JsonPropertyName("pre_populated_data")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    SquarePrePopulatedDataWire? PrePopulatedData = null);
