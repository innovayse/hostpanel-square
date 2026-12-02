using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Square.Infrastructure.Dtos;

/// <summary>A member of a webhook notification that names an order, such as <c>order_updated</c> or <c>payment</c>.</summary>
/// <param name="OrderId">The id of the order.</param>
internal sealed record SquareWebhookOrderWire(
    [property: JsonPropertyName("order_id")] string? OrderId);
