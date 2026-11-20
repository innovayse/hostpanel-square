using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.Square.Domain;

namespace Innovayse.Hostpanel.Plugins.Square.Infrastructure.Dtos;

/// <summary>The <c>location</c> member of the retrieve-location answer.</summary>
/// <param name="Id">The Square location id.</param>
/// <param name="Status">The status word, for example <c>ACTIVE</c>.</param>
/// <param name="Currency">The alphabetic currency code of the location.</param>
/// <param name="Capabilities">The capability words of the location; absent when Square lists none.</param>
internal sealed record SquareLocationWire(
    [property: JsonPropertyName("id")] string? Id,
    [property: JsonPropertyName("status")] string? Status,
    [property: JsonPropertyName("currency")] string? Currency,
    [property: JsonPropertyName("capabilities")] IReadOnlyList<string?>? Capabilities = null)
{
    /// <summary>Converts the wire location into the plugin's own location.</summary>
    /// <returns>The location; its capability list is empty when the answer holds none.</returns>
    public SquareLocation ToDomain()
    {
        return new SquareLocation(Id, Status, Currency, Capabilities ?? []);
    }
}
