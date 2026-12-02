using System.Security.Cryptography;
using System.Text;

namespace Innovayse.Hostpanel.Plugins.Square.Domain;

/// <summary>
/// Checks the signature of a Square webhook notification: the base64 of the HMAC-SHA256 of the notification URL of the
/// subscription followed by the raw request body, keyed with the signature key of the subscription, sent in the
/// <c>x-square-hmacsha256-signature</c> header. See https://developer.squareup.com/docs/webhooks/step3validate.
/// </summary>
internal static class SquareWebhookSignature
{
    /// <summary>The name of the request header that carries the signature.</summary>
    public const string HeaderName = "x-square-hmacsha256-signature";

    /// <summary>Tells whether a signature is the one the signature key makes for a notification.</summary>
    /// <param name="notificationUrl">The notification URL of the subscription, exactly as it is registered at Square.</param>
    /// <param name="body">The raw request body, exactly as it was received.</param>
    /// <param name="signature">The signature header value; may be <see langword="null"/>.</param>
    /// <param name="signatureKey">The signature key of the subscription.</param>
    /// <returns>
    /// <see langword="true"/> only when the signature equals the expected one. The comparison takes the same time
    /// whatever the signature holds, so a sender learns nothing from how long a refusal takes.
    /// </returns>
    public static bool Matches(string notificationUrl, ReadOnlySpan<byte> body, string? signature, string signatureKey)
    {
        if (string.IsNullOrWhiteSpace(signature))
        {
            return false;
        }

        var url = Encoding.UTF8.GetBytes(notificationUrl);
        var signed = new byte[url.Length + body.Length];
        url.CopyTo(signed, 0);
        body.CopyTo(signed.AsSpan(url.Length));

        var expected = Convert.ToBase64String(HMACSHA256.HashData(Encoding.UTF8.GetBytes(signatureKey), signed));
        return CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(expected), Encoding.UTF8.GetBytes(signature.Trim()));
    }
}
