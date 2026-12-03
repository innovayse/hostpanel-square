using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.Square.Domain;

namespace Innovayse.Hostpanel.Plugins.Square.Infrastructure.Dtos;

/// <summary>The body of a webhook notification; only what names the order to read is kept.</summary>
/// <param name="Type">The event type, for example <c>order.updated</c>.</param>
/// <param name="Data">The data of the event.</param>
internal sealed record SquareWebhookWire(
    [property: JsonPropertyName("type")] string? Type,
    [property: JsonPropertyName("data")] SquareWebhookDataWire? Data)
{
    /// <summary>Converts the wire notification into the plugin's own event.</summary>
    /// <returns>The event.</returns>
    public SquareWebhookEvent ToDomain()
    {
        return new SquareWebhookEvent(Type, Data?.Object?.OrderId(), Data?.Object?.Dispute?.DisputedPayment?.PaymentId);
    }
}
