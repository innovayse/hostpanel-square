using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Square.Infrastructure.Dtos;

/// <summary>The <c>order</c> member of a create-payment-link request: the order the link is made for.</summary>
/// <param name="LocationId">The location the order belongs to.</param>
/// <param name="ReferenceId">The host's order number, kept on the order for reconciliation.</param>
/// <param name="LineItems">The lines of the order.</param>
internal sealed record SquareOrderRequestWire(
    [property: JsonPropertyName("location_id")] string LocationId,
    [property: JsonPropertyName("reference_id")] string ReferenceId,
    [property: JsonPropertyName("line_items")] IReadOnlyList<SquareLineItemWire> LineItems);
