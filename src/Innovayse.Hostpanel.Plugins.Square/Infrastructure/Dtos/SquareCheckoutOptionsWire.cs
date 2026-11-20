using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Square.Infrastructure.Dtos;

/// <summary>The <c>checkout_options</c> member of a create-payment-link request.</summary>
/// <param name="RedirectUrl">The address the payer is returned to after the checkout.</param>
/// <param name="MerchantSupportEmail">
/// The address the page shows for questions about the payment, or <see langword="null"/> to show none.
/// </param>
internal sealed record SquareCheckoutOptionsWire(
    [property: JsonPropertyName("redirect_url")] string RedirectUrl,
    [property: JsonPropertyName("merchant_support_email")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? MerchantSupportEmail = null);
