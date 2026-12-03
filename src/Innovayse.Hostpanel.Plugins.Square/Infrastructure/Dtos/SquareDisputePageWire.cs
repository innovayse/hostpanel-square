using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.Square.Domain;

namespace Innovayse.Hostpanel.Plugins.Square.Infrastructure.Dtos;

/// <summary>The answer of the list-disputes call.</summary>
/// <param name="Disputes">The disputes of the page; absent when there are none.</param>
/// <param name="Cursor">The cursor of the next page; absent on the last page.</param>
internal sealed record SquareDisputePageWire(
    [property: JsonPropertyName("disputes")] IReadOnlyList<SquareDisputeWire?>? Disputes,
    [property: JsonPropertyName("cursor")] string? Cursor)
{
    /// <summary>Converts the wire page into the plugin's own.</summary>
    /// <returns>The page.</returns>
    public SquareDisputePage ToDomain()
    {
        var disputes = Disputes?.OfType<SquareDisputeWire>().Select(d => d.ToDomain()).ToList() ?? [];
        return new SquareDisputePage(disputes, string.IsNullOrEmpty(Cursor) ? null : Cursor);
    }
}
