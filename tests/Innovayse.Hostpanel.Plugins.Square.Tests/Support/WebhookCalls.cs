using System.Security.Cryptography;
using System.Text;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Host;
using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Hostpanel.Plugins.Square.Domain;

namespace Innovayse.Hostpanel.Plugins.Square.Tests.Support;

/// <summary>Builds the webhook notifications the tests send to the plugin.</summary>
internal static class WebhookCalls
{
    /// <summary>The signature key the tests configure and sign with.</summary>
    public const string SignatureKey = "synthetic-signature-key";

    /// <summary>The notification URL the tests configure and sign with.</summary>
    public const string NotificationUrl = "https://hostpanel.example.test/api/callbacks/square/webhook";

    /// <summary>
    /// An <c>order.updated</c> notification shaped as https://developer.squareup.com/reference/square/orders-api/webhooks/order.updated
    /// writes it.
    /// </summary>
    /// <param name="orderId">The order id the notification names.</param>
    /// <returns>The body text.</returns>
    public static string OrderUpdated(string orderId)
    {
        return "{\"merchant_id\":\"MSYNTH\",\"type\":\"order.updated\",\"event_id\":\"EV1\","
            + "\"created_at\":\"2026-01-01T00:00:00.000Z\",\"data\":{\"type\":\"order\",\"id\":\"" + orderId
            + "\",\"object\":{\"order_updated\":{\"order_id\":\"" + orderId
            + "\",\"state\":\"COMPLETED\",\"version\":3,\"location_id\":\"LSYNTH\"}}}}";
    }

    /// <summary>
    /// A <c>payment.updated</c> notification shaped as https://developer.squareup.com/reference/square/payments-api/webhooks/payment.updated
    /// writes it: the data id is the payment id, the order is inside the payment.
    /// </summary>
    /// <param name="orderId">The order id the payment settles.</param>
    /// <returns>The body text.</returns>
    public static string PaymentUpdated(string orderId)
    {
        return "{\"merchant_id\":\"MSYNTH\",\"type\":\"payment.updated\",\"event_id\":\"EV2\","
            + "\"data\":{\"type\":\"payment\",\"id\":\"PAYSYNTH\",\"object\":{\"payment\":{\"id\":\"PAYSYNTH\","
            + "\"status\":\"COMPLETED\",\"order_id\":\"" + orderId + "\"}}}}";
    }

    /// <summary>A dispute notification the way Square writes it: it names the disputed payment and no order.</summary>
    /// <param name="paymentId">The id of the disputed payment.</param>
    /// <returns>The body text.</returns>
    public static string DisputeCreated(string paymentId)
    {
        return "{\"merchant_id\":\"MSYNTH\",\"type\":\"dispute.created\",\"event_id\":\"EV4\","
            + "\"data\":{\"type\":\"dispute\",\"id\":\"D1\",\"object\":{\"dispute\":{\"id\":\"D1\","
            + "\"state\":\"EVIDENCE_REQUIRED\",\"disputed_payment\":{\"payment_id\":\"" + paymentId + "\"}}}}}";
    }

    /// <summary>A notification of an event type the plugin does not act on.</summary>
    /// <returns>The body text.</returns>
    public static string OtherEvent()
    {
        return "{\"type\":\"customer.created\",\"event_id\":\"EV3\",\"data\":{\"type\":\"customer\",\"id\":\"C1\","
            + "\"object\":{\"customer\":{\"id\":\"C1\"}}}}";
    }

    /// <summary>Signs a notification the way Square does.</summary>
    /// <param name="body">The body text.</param>
    /// <param name="key">The signature key to sign with.</param>
    /// <param name="url">The notification URL to sign with.</param>
    /// <returns>The base64 of the HMAC-SHA256 of the URL followed by the body.</returns>
    public static string Sign(string body, string key = SignatureKey, string url = NotificationUrl)
    {
        return Convert.ToBase64String(
            HMACSHA256.HashData(Encoding.UTF8.GetBytes(key), Encoding.UTF8.GetBytes(url + body)));
    }

    /// <summary>Builds the callback the host would forward.</summary>
    /// <param name="body">The body text.</param>
    /// <param name="signature">The signature header value, or <see langword="null"/> for none.</param>
    /// <param name="host">The host API of the call.</param>
    /// <returns>The call.</returns>
    public static PluginCall Call(string body, string? signature, IPluginHostApi host)
    {
        var headers = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        if (signature is not null)
        {
            // Square's own spelling is lower case; the plugin must find the header whatever the host's case.
            headers[SquareWebhookSignature.HeaderName.ToUpperInvariant()] = [signature];
        }

        return new PluginCall
        {
            Area = PluginArea.Callback,
            Method = PluginRouteMethod.Post,
            Route = "/webhook",
            Language = "en",
            Caller = new PluginCaller { UserRef = "callback" },
            Host = host,
            Store = new InMemoryPluginStore(),
            Headers = headers,
            Body = Encoding.UTF8.GetBytes(body),
            ContentType = "application/json",
        };
    }
}
