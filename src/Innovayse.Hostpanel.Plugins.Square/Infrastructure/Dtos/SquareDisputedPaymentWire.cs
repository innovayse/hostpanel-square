using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Square.Infrastructure.Dtos;

/// <summary>The <c>disputed_payment</c> member of a dispute.</summary>
/// <param name="PaymentId">The id of the payment the dispute is about.</param>
internal sealed record SquareDisputedPaymentWire(
    [property: JsonPropertyName("payment_id")] string? PaymentId);
