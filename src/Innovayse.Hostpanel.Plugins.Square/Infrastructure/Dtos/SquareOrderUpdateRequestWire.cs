using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Square.Infrastructure.Dtos;

/// <summary>The body of the update-order call, which this plugin uses only to cancel an order.</summary>
/// <param name="IdempotencyKey">The key that makes a repeat of the call return the first answer.</param>
/// <param name="Order">The changes to the order.</param>
internal sealed record SquareOrderUpdateRequestWire(
    [property: JsonPropertyName("idempotency_key")] string IdempotencyKey,
    [property: JsonPropertyName("order")] SquareOrderUpdateWire Order);
