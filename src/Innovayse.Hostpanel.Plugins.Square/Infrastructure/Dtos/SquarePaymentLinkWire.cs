using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.Square.Domain;

namespace Innovayse.Hostpanel.Plugins.Square.Infrastructure.Dtos;

/// <summary>The <c>payment_link</c> member of the create-payment-link answer.</summary>
/// <param name="OrderId">The id of the order Square created for the link.</param>
/// <param name="Url">The shortened address of the hosted checkout page.</param>
internal sealed record SquarePaymentLinkWire(
    [property: JsonPropertyName("order_id")] string? OrderId,
    [property: JsonPropertyName("url")] string? Url)
{
    /// <summary>Converts the wire link into the plugin's own payment link.</summary>
    /// <returns>The payment link.</returns>
    public SquarePaymentLink ToDomain()
    {
        return new SquarePaymentLink(OrderId, Url);
    }
}
