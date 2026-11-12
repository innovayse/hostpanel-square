using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.Square.Domain;

namespace Innovayse.Hostpanel.Plugins.Square.Infrastructure.Dtos;

/// <summary>The <c>refund</c> member of the refund answers.</summary>
/// <param name="Id">The refund id; the reference this plugin hands back to the host.</param>
/// <param name="Status">The refund status word, for example <c>PENDING</c>.</param>
/// <param name="Reason">The reason the refund was made with, which is the host's refund id.</param>
internal sealed record SquareRefundWire(
    [property: JsonPropertyName("id")] string? Id,
    [property: JsonPropertyName("status")] string? Status,
    [property: JsonPropertyName("reason")] string? Reason = null)
{
    /// <summary>Converts the wire refund into the plugin's own refund.</summary>
    /// <returns>The refund.</returns>
    public SquareRefund ToDomain()
    {
        return new SquareRefund(Id, Status, Reason);
    }
}
