using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.Square.Domain;

namespace Innovayse.Hostpanel.Plugins.Square.Infrastructure.Dtos;

/// <summary>The <c>order</c> member of the retrieve-order answer.</summary>
/// <param name="Id">The Square order id; the gateway order id of this plugin.</param>
/// <param name="State">The order state word, for example <c>COMPLETED</c>.</param>
/// <param name="Tenders">The tenders of the order; absent until something was paid.</param>
/// <param name="Version">The version of the order; absent when Square sends none.</param>
internal sealed record SquareOrderWire(
    [property: JsonPropertyName("id")] string? Id,
    [property: JsonPropertyName("state")] string? State,
    [property: JsonPropertyName("tenders")] IReadOnlyList<SquareTenderWire>? Tenders = null,
    [property: JsonPropertyName("version")] long? Version = null)
{
    /// <summary>Converts the wire order into the plugin's own order.</summary>
    /// <returns>The order; its tender list is empty when the answer holds none.</returns>
    public SquareOrder ToDomain()
    {
        return new SquareOrder(Id, State, Tenders?.Select(t => t.PaymentId).ToList() ?? [], Version);
    }
}
