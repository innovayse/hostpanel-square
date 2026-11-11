using Innovayse.Hostpanel.Plugins.Square.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Square.Infrastructure;

/// <summary>The Square API endpoints this plugin calls and the hosts of the two environments.</summary>
internal static class SquareEndpoints
{
    /// <summary>The API version every call is made against, sent in the <c>Square-Version</c> header so a newer Square release never changes the answers.</summary>
    public const string ApiVersion = "2024-10-17";

    /// <summary>The payment links collection: create a payment link.</summary>
    public const string PaymentLinks = "/v2/online-checkout/payment-links";

    /// <summary>The refunds collection: refund a payment.</summary>
    public const string Refunds = "/v2/refunds";

    /// <summary>The orders collection.</summary>
    private const string Orders = "/v2/orders";

    /// <summary>The payments collection.</summary>
    private const string Payments = "/v2/payments";

    /// <summary>The sandbox API host.</summary>
    private const string SandboxHost = "https://connect.squareupsandbox.com";

    /// <summary>The production API host.</summary>
    private const string ProductionHost = "https://connect.squareup.com";

    /// <summary>Gets the API host of a mode. The two environments never share one.</summary>
    /// <param name="mode">The mode.</param>
    /// <returns>The host, without a trailing slash.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="mode"/> is not a defined mode.</exception>
    public static string BaseAddress(SquareMode mode)
    {
        return mode switch
        {
            SquareMode.Sandbox => SandboxHost,
            SquareMode.Production => ProductionHost,
            _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown Square mode."),
        };
    }

    /// <summary>Gets the path of one order.</summary>
    /// <param name="orderId">The Square order id; escaped so it can never change the path.</param>
    /// <returns>The path.</returns>
    public static string Order(string orderId)
    {
        return $"{Orders}/{Uri.EscapeDataString(orderId)}";
    }

    /// <summary>Gets the path of one payment.</summary>
    /// <param name="paymentId">The Square payment id; escaped so it can never change the path.</param>
    /// <returns>The path.</returns>
    public static string Payment(string paymentId)
    {
        return $"{Payments}/{Uri.EscapeDataString(paymentId)}";
    }
}
