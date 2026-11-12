using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.Square.Domain;

namespace Innovayse.Hostpanel.Plugins.Square.Infrastructure.Dtos;

/// <summary>An amount as Square writes it: a whole number of minor units and an alphabetic currency.</summary>
/// <param name="Amount">The amount in minor units, for example <c>1050</c> for 10.50 dollars.</param>
/// <param name="Currency">The alphabetic ISO 4217 currency code, for example <c>USD</c>.</param>
internal sealed record SquareMoneyWire(
    [property: JsonPropertyName("amount")] long? Amount,
    [property: JsonPropertyName("currency")] string? Currency)
{
    /// <summary>Converts the wire amount into the plugin's own money.</summary>
    /// <returns>The money.</returns>
    public SquareMoney ToDomain()
    {
        return new SquareMoney(Amount, Currency);
    }
}
