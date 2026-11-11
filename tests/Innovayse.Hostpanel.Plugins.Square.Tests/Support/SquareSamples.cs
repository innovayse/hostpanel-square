using System.Globalization;

namespace Innovayse.Hostpanel.Plugins.Square.Tests.Support;

/// <summary>Synthetic Square answers shaped like the API writes them. Nothing in them is a real id, token or payer.</summary>
internal static class SquareSamples
{
    /// <summary>The order id every sample uses; it is the gateway order id.</summary>
    public const string OrderId = "SYNTHORDER0001";

    /// <summary>The payment id every sample uses.</summary>
    public const string PaymentId = "SYNTHPAYMENT0001";

    /// <summary>The refund id every sample refund uses.</summary>
    public const string RefundId = "SYNTHREFUND0001";

    /// <summary>The path of the sample order.</summary>
    public const string OrderPath = "/v2/orders/" + OrderId;

    /// <summary>The path of the sample payment.</summary>
    public const string PaymentPath = "/v2/payments/" + PaymentId;

    /// <summary>The path that creates a payment link.</summary>
    public const string PaymentLinksPath = "/v2/online-checkout/payment-links";

    /// <summary>The path that creates a refund.</summary>
    public const string RefundsPath = "/v2/refunds";

    /// <summary>The checkout page the sample payment link sends the payer to.</summary>
    public const string CheckoutUrl = "https://sandbox.square.link/u/SyntheticLink";

    /// <summary>The free text Square puts in the <c>detail</c> of an error; no failure of the plugin may repeat it.</summary>
    public const string Detail = "SECRET-DETAIL-TEXT";

    /// <summary>Builds a create-payment-link answer.</summary>
    /// <param name="orderId">The order id, or <see langword="null"/> to leave it out.</param>
    /// <param name="url">The checkout address, or <see langword="null"/> to leave it out.</param>
    /// <returns>The JSON.</returns>
    public static string PaymentLink(string? orderId = OrderId, string? url = CheckoutUrl)
    {
        var order = orderId is null ? string.Empty : ",\"order_id\":\"" + orderId + "\"";
        var address = url is null ? string.Empty : ",\"url\":\"" + url + "\"";
        return "{\"payment_link\":{\"id\":\"SYNTHLINK0001\",\"version\":1" + order + address + "}}";
    }

    /// <summary>Builds a retrieve-order answer.</summary>
    /// <param name="state">The order state word.</param>
    /// <param name="paymentIds">The payment id of each tender; none leaves the tenders out.</param>
    /// <param name="id">The order id the answer carries.</param>
    /// <returns>The JSON.</returns>
    public static string Order(string state, string[]? paymentIds = null, string id = OrderId)
    {
        var tenders = paymentIds is null
            ? string.Empty
            : ",\"tenders\":[" + string.Join(",", paymentIds.Select(p => "{\"id\":\"SYNTHTENDER\",\"type\":\"CARD\",\"payment_id\":\"" + p + "\"}")) + "]";
        return "{\"order\":{\"id\":\"" + id + "\",\"location_id\":\"" + GatewayHarness.SandboxLocation + "\",\"state\":\"" + state + "\"" + tenders + "}}";
    }

    /// <summary>Builds a completed order paid by the sample payment.</summary>
    /// <returns>The JSON.</returns>
    public static string PaidOrder()
    {
        return Order("COMPLETED", [PaymentId]);
    }

    /// <summary>Builds a get-payment answer.</summary>
    /// <param name="status">The payment status word.</param>
    /// <param name="amount">The amount in minor units, or <see langword="null"/> to leave the amount out.</param>
    /// <param name="currency">The alphabetic currency code.</param>
    /// <param name="orderId">The order id the payment settles.</param>
    /// <param name="id">The payment id the answer carries.</param>
    /// <param name="refunded">The refunded total in minor units, or <see langword="null"/> to leave it out.</param>
    /// <param name="refundedCurrency">The currency of the refunded total.</param>
    /// <returns>The JSON.</returns>
    public static string Payment(
        string status = "COMPLETED",
        long? amount = 1050,
        string currency = "USD",
        string orderId = OrderId,
        string id = PaymentId,
        long? refunded = null,
        string refundedCurrency = "USD")
    {
        var money = amount is null ? string.Empty : ",\"amount_money\":" + Money(amount.Value, currency);
        var back = refunded is null ? string.Empty : ",\"refunded_money\":" + Money(refunded.Value, refundedCurrency);
        return "{\"payment\":{\"id\":\"" + id + "\",\"status\":\"" + status + "\",\"order_id\":\"" + orderId + "\"" + money + back + "}}";
    }

    /// <summary>Builds a refund answer.</summary>
    /// <param name="status">The refund status word.</param>
    /// <param name="id">The refund id.</param>
    /// <returns>The JSON.</returns>
    public static string Refund(string status = "PENDING", string id = RefundId)
    {
        return "{\"refund\":{\"id\":\"" + id + "\",\"status\":\"" + status + "\",\"payment_id\":\"" + PaymentId + "\"}}";
    }

    /// <summary>Builds an error answer the way Square writes it, with a detail the plugin must never repeat.</summary>
    /// <param name="code">The error code.</param>
    /// <returns>The JSON.</returns>
    public static string Error(string code)
    {
        return "{\"errors\":[{\"category\":\"INVALID_REQUEST_ERROR\",\"code\":\"" + code + "\",\"detail\":\"" + Detail + "\"}]}";
    }

    /// <summary>Builds a Square money object.</summary>
    /// <param name="amount">The amount in minor units.</param>
    /// <param name="currency">The alphabetic currency code.</param>
    /// <returns>The JSON.</returns>
    private static string Money(long amount, string currency)
    {
        return "{\"amount\":" + amount.ToString(CultureInfo.InvariantCulture) + ",\"currency\":\"" + currency + "\"}";
    }
}
