using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Square.Infrastructure.Dtos;

/// <summary>The body of the create-payment-link call.</summary>
/// <param name="IdempotencyKey">The key that makes a repeat of the call return the first link.</param>
/// <param name="QuickPay">The item the link charges.</param>
/// <param name="CheckoutOptions">What happens after the checkout.</param>
/// <param name="PaymentNote">The note Square stores on the resulting payment.</param>
internal sealed record SquarePaymentLinkRequestWire(
    [property: JsonPropertyName("idempotency_key")] string IdempotencyKey,
    [property: JsonPropertyName("quick_pay")] SquareQuickPayWire QuickPay,
    [property: JsonPropertyName("checkout_options")] SquareCheckoutOptionsWire CheckoutOptions,
    [property: JsonPropertyName("payment_note")] string PaymentNote);
