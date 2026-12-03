using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Square.Infrastructure.Dtos;

/// <summary>One line of an order as Square takes it.</summary>
/// <param name="Name">The name the payer reads.</param>
/// <param name="Quantity">The quantity as decimal text.</param>
/// <param name="BasePriceMoney">The price of one unit.</param>
internal sealed record SquareLineItemWire(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("quantity")] string Quantity,
    [property: JsonPropertyName("base_price_money")] SquareMoneyWire BasePriceMoney);
