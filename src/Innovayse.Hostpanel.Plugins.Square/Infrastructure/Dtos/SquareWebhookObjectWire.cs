using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Square.Infrastructure.Dtos;

/// <summary>
/// The <c>data.object</c> member of a webhook notification: it holds the one member that matches the event type, for
/// example <c>order_updated</c> for <c>order.updated</c> and <c>payment</c> for <c>payment.updated</c>.
/// </summary>
/// <param name="OrderCreated">The member of an <c>order.created</c> event.</param>
/// <param name="OrderUpdated">The member of an <c>order.updated</c> event.</param>
/// <param name="Payment">The member of a <c>payment.created</c> or <c>payment.updated</c> event.</param>
/// <param name="Dispute">The member of a <c>dispute.created</c> or <c>dispute.state.updated</c> event.</param>
internal sealed record SquareWebhookObjectWire(
    [property: JsonPropertyName("order_created")] SquareWebhookOrderWire? OrderCreated,
    [property: JsonPropertyName("order_updated")] SquareWebhookOrderWire? OrderUpdated,
    [property: JsonPropertyName("payment")] SquareWebhookOrderWire? Payment,
    [property: JsonPropertyName("dispute")] SquareWebhookDisputeWire? Dispute = null)
{
    /// <summary>Gets the order id the object names, whichever member holds it.</summary>
    /// <returns>The order id, or <see langword="null"/> when the object names none.</returns>
    public string? OrderId()
    {
        return OrderCreated?.OrderId ?? OrderUpdated?.OrderId ?? Payment?.OrderId;
    }
}
