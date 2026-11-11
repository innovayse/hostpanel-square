using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Square.Infrastructure.Dtos;

/// <summary>The <c>quick_pay</c> member of a create-payment-link request: one item with a price.</summary>
/// <param name="Name">The name of the item the payer sees.</param>
/// <param name="PriceMoney">The price of the item.</param>
/// <param name="LocationId">The Square location the payment is taken at.</param>
internal sealed record SquareQuickPayWire(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("price_money")] SquareMoneyWire PriceMoney,
    [property: JsonPropertyName("location_id")] string LocationId);
