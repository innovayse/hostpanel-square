using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.Square.Domain;

namespace Innovayse.Hostpanel.Plugins.Square.Infrastructure.Dtos;

/// <summary>A dispute as the Disputes API writes it; only the state and the disputed payment are read.</summary>
/// <param name="State">The state word, for example <c>LOST</c>.</param>
/// <param name="DisputedPayment">The disputed payment.</param>
internal sealed record SquareDisputeWire(
    [property: JsonPropertyName("state")] string? State,
    [property: JsonPropertyName("disputed_payment")] SquareDisputedPaymentWire? DisputedPayment)
{
    /// <summary>Converts the wire dispute into the plugin's own.</summary>
    /// <returns>The dispute.</returns>
    public SquareDispute ToDomain()
    {
        return new SquareDispute(DisputedPayment?.PaymentId, State);
    }
}
