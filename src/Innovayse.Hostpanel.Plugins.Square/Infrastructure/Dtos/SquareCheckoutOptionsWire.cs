using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Square.Infrastructure.Dtos;

/// <summary>The <c>checkout_options</c> member of a create-payment-link request.</summary>
/// <param name="RedirectUrl">The address the payer is returned to after the checkout.</param>
internal sealed record SquareCheckoutOptionsWire([property: JsonPropertyName("redirect_url")] string RedirectUrl);
