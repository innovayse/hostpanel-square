using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Square.Infrastructure.Dtos;

/// <summary>The <c>pre_populated_data</c> member of a create-payment-link request: what the page fills in.</summary>
/// <param name="BuyerEmail">The e-mail address of the payer.</param>
internal sealed record SquarePrePopulatedDataWire([property: JsonPropertyName("buyer_email")] string BuyerEmail);
