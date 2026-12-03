using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Square.Infrastructure.Dtos;

/// <summary>The <c>dispute</c> member of a dispute notification: only the payment it disputes is read.</summary>
/// <param name="DisputedPayment">The disputed payment.</param>
internal sealed record SquareWebhookDisputeWire(
    [property: JsonPropertyName("disputed_payment")] SquareDisputedPaymentWire? DisputedPayment);
