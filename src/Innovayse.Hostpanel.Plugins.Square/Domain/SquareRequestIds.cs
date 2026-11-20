using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Innovayse.Hostpanel.Plugins.Square.Domain;

/// <summary>Builds the idempotency keys Square deduplicates a create-payment-link or refund call by.</summary>
internal static class SquareRequestIds
{
    /// <summary>The separator between the fields that are hashed; none of them can contain a line break.</summary>
    private const char FieldSeparator = '\n';

    /// <summary>The word that keeps the key of a cancel apart from any key made from an order id alone.</summary>
    private const string CancelWord = "cancel";

    /// <summary>
    /// Builds the key for creating a payment link. It is a digest of everything that goes into the link, so the same
    /// request repeated after a timeout returns the first link, while a request with a changed amount, currency,
    /// location, return address or description is a new key and never meets Square's refusal of a key reused for other
    /// content. The whole digest is used and nothing is cut off, so two long order numbers that differ only at the end
    /// cannot collide.
    /// </summary>
    /// <param name="orderNumber">The host's order number.</param>
    /// <param name="amountMinor">The amount in minor units.</param>
    /// <param name="currencyAlpha">The alpha code of the currency.</param>
    /// <param name="locationId">The Square location the payment is taken at.</param>
    /// <param name="returnUrl">The address the payer is returned to.</param>
    /// <param name="description">
    /// The description the payer sees, or <see langword="null"/> when the order number stands in for it.
    /// </param>
    /// <param name="buyerEmail">The address the page prefills, or <see langword="null"/> for none.</param>
    /// <param name="merchantSupportEmail">The support address of the page, or <see langword="null"/> for none.</param>
    /// <returns>The key, 43 characters of URL-safe base64.</returns>
    public static string ForPaymentLink(
        string orderNumber,
        long amountMinor,
        string currencyAlpha,
        string locationId,
        string returnUrl,
        string? description,
        string? buyerEmail = null,
        string? merchantSupportEmail = null)
    {
        var text = string.Join(
            FieldSeparator,
            orderNumber,
            amountMinor.ToString(CultureInfo.InvariantCulture),
            currencyAlpha,
            locationId,
            returnUrl,
            description ?? string.Empty,
            buyerEmail ?? string.Empty,
            merchantSupportEmail ?? string.Empty);
        return Digest(text);
    }

    /// <summary>
    /// Builds the key for cancelling an order at one version. The same cancel repeated after a timeout returns the
    /// first answer; a cancel at another version is another call.
    /// </summary>
    /// <param name="orderId">The Square order id.</param>
    /// <param name="version">The version of the order that is cancelled.</param>
    /// <returns>The key, 43 characters of URL-safe base64.</returns>
    /// <exception cref="ArgumentException"><paramref name="orderId"/> is null, empty or white space.</exception>
    public static string ForCancel(string orderId, long version)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(orderId);
        return Digest(string.Join(FieldSeparator, CancelWord, orderId, version.ToString(CultureInfo.InvariantCulture)));
    }

    /// <summary>
    /// Builds the key for a refund from the host's stable refund id. The host reuses the id on every retry of one
    /// refund and gives another refund another id, so a retry returns the first refund instead of making a second one.
    /// The id is digested whole, never cut, so two ids that share a beginning stay two operations.
    /// </summary>
    /// <param name="refundId">The host's refund id, opaque ASCII of at most 64 characters.</param>
    /// <returns>The key, 43 characters of URL-safe base64.</returns>
    /// <exception cref="ArgumentException"><paramref name="refundId"/> is null, empty or white space.</exception>
    public static string ForRefund(string refundId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(refundId);
        return Digest(refundId);
    }

    /// <summary>
    /// Hashes a text to URL-safe base64 without padding. The digest is 43 characters, so it stays under 45, the
    /// shortest key limit that is known for any Square call.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The SHA-256 digest as 43 characters.</returns>
    private static string Digest(string text)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(text));
        return Convert.ToBase64String(hash).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}
