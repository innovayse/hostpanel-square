using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Square.Infrastructure.Dtos;

/// <summary>The <c>order</c> member of an update-order request: the version it changes and the new state.</summary>
/// <param name="LocationId">The Square location the order belongs to.</param>
/// <param name="Version">The version of the order that was read, so a change made since is not overwritten.</param>
/// <param name="State">The state to move the order to.</param>
internal sealed record SquareOrderUpdateWire(
    [property: JsonPropertyName("location_id")] string LocationId,
    [property: JsonPropertyName("version")] long Version,
    [property: JsonPropertyName("state")] string State);
