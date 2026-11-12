namespace Innovayse.Hostpanel.Plugins.Square.Domain;

/// <summary>A payment link as the plugin understands it, free of any wire format.</summary>
/// <param name="OrderId">The id of the order the link was created for; the gateway order id of this plugin.</param>
/// <param name="Url">
/// The hosted checkout page the payer is sent to, or <see langword="null"/> when Square named none.
/// </param>
internal sealed record SquarePaymentLink(string? OrderId, string? Url);
