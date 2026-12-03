using System.Globalization;
using Hostpanel.Sdk.Plugins.Payment;

namespace Innovayse.Hostpanel.Plugins.Square.Tests.Support;

/// <summary>
/// Synthetic Square answers shaped like the API writes them, and the one sample instruction every test uses. Nothing in
/// them is a real id, token or payer.
/// </summary>
internal static class SquareSamples
{
    /// <summary>The order id every sample uses; it is the gateway order id.</summary>
    public const string OrderId = "SYNTHORDER0001";

    /// <summary>The payment id every sample uses.</summary>
    public const string PaymentId = "SYNTHPAYMENT0001";

    /// <summary>The refund id every sample refund uses.</summary>
    public const string RefundId = "SYNTHREFUND0001";

    /// <summary>The host's refund id every sample refund instruction uses.</summary>
    public const string HostRefundId = "host-refund-0001";

    /// <summary>The path of the sample order.</summary>
    public const string OrderPath = "/v2/orders/" + OrderId;

    /// <summary>The path of the sandbox location every harness is configured with.</summary>
    public const string LocationPath = "/v2/locations/" + GatewayHarness.SandboxLocation;

    /// <summary>The version the sample open order carries.</summary>
    public const long OrderVersion = 7;

    /// <summary>The path of the sample payment.</summary>
    public const string PaymentPath = "/v2/payments/" + PaymentId;

    /// <summary>The path of the sample refund.</summary>
    public const string RefundPath = "/v2/refunds/" + RefundId;

    /// <summary>The path that lists the disputes of a location.</summary>
    public const string DisputesPath = "/v2/disputes";

    /// <summary>The second payment of an order paid with two tenders.</summary>
    public const string SecondPaymentId = "SYNTHPAYMENT0002";

    /// <summary>The path of the second payment.</summary>
    public const string SecondPaymentPath = "/v2/payments/" + SecondPaymentId;

    /// <summary>The path of the payment links collection.</summary>
    public const string PaymentLinksPath = "/v2/online-checkout/payment-links";

    /// <summary>The path that creates a refund.</summary>
    public const string RefundsPath = "/v2/refunds";

    /// <summary>The checkout page the sample payment link sends the payer to.</summary>
    public const string CheckoutUrl = "https://sandbox.square.link/u/SyntheticLink";

    /// <summary>The return address of the sample instruction.</summary>
    public const string ReturnUrl = "https://panel.example.test/invoices/INV-1/return";

    /// <summary>The free text Square puts in the <c>detail</c> of an error; no failure may repeat it.</summary>
    public const string Detail = "SECRET-DETAIL-TEXT";

    /// <summary>Builds the sample payment instruction.</summary>
    /// <param name="description">The description, or <see langword="null"/> for none.</param>
    /// <param name="amountMinor">The amount in minor units.</param>
    /// <param name="payerEmail">The e-mail address of the payer, or <see langword="null"/> when none is known.</param>
    /// <returns>The instruction.</returns>
    public static PaymentInstruction Instruction(
        string? description = "Hosting, one month", long amountMinor = 1050, string? payerEmail = null)
    {
        return new PaymentInstruction("INV-1", amountMinor, ReturnUrl, description, "en", false, null, payerEmail);
    }

    /// <summary>Builds the sample refund instruction for the sample order.</summary>
    /// <param name="refundId">The host's refund id.</param>
    /// <param name="amountMinor">The amount in minor units.</param>
    /// <param name="alreadyRefundedMinor">What the host recorded as refunded before.</param>
    /// <param name="transactionId">The payment id the host holds, or <see langword="null"/> when it holds none.</param>
    /// <returns>The instruction.</returns>
    public static RefundInstruction RefundInstruction(
        string refundId = HostRefundId,
        long amountMinor = 300,
        long alreadyRefundedMinor = 0,
        string? transactionId = null)
    {
        return new RefundInstruction(OrderId, amountMinor, refundId, alreadyRefundedMinor)
        {
            TransactionId = transactionId,
        };
    }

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
    /// <param name="version">The version of the order, or <see langword="null"/> to leave it out.</param>
    /// <returns>The JSON.</returns>
    public static string Order(
        string state, string[]? paymentIds = null, string id = OrderId, long? version = null)
    {
        var tenders = paymentIds is null
            ? string.Empty
            : ",\"tenders\":[" + string.Join(",", paymentIds.Select(Tender)) + "]";
        var versionMember = version is null
            ? string.Empty
            : ",\"version\":" + version.Value.ToString(CultureInfo.InvariantCulture);
        return "{\"order\":{\"id\":\"" + id + "\",\"state\":\"" + state + "\"" + tenders + versionMember
            + "}}";
    }

    /// <summary>Builds a retrieve-location answer.</summary>
    /// <param name="status">The status word.</param>
    /// <param name="currency">The currency code of the location.</param>
    /// <param name="capabilities">The capability words; none leaves the member out.</param>
    /// <param name="id">The location id the answer carries.</param>
    /// <returns>The JSON.</returns>
    public static string Location(
        string status = "ACTIVE",
        string currency = "USD",
        string[]? capabilities = null,
        string id = GatewayHarness.SandboxLocation)
    {
        var words = capabilities is null
            ? string.Empty
            : ",\"capabilities\":[" + string.Join(",", capabilities.Select(c => "\"" + c + "\"")) + "]";
        return "{\"location\":{\"id\":\"" + id + "\",\"status\":\"" + status + "\",\"currency\":\""
            + currency + "\"" + words + "}}";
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
    /// <param name="refundIds">The ids of the refunds made against the payment; none leaves the member out.</param>
    /// <returns>The JSON.</returns>
    public static string Payment(
        string status = "COMPLETED",
        long? amount = 1050,
        string currency = "USD",
        string orderId = OrderId,
        string id = PaymentId,
        long? refunded = null,
        string refundedCurrency = "USD",
        string[]? refundIds = null)
    {
        var money = amount is null ? string.Empty : ",\"amount_money\":" + Money(amount.Value, currency);
        var back = refunded is null ? string.Empty : ",\"refunded_money\":" + Money(refunded.Value, refundedCurrency);
        var ids = refundIds is null
            ? string.Empty
            : ",\"refund_ids\":[" + string.Join(",", refundIds.Select(r => "\"" + r + "\"")) + "]";
        return "{\"payment\":{\"id\":\"" + id + "\",\"status\":\"" + status + "\",\"order_id\":\"" + orderId + "\""
            + money + back + ids + "}}";
    }

    /// <summary>Builds a refund answer.</summary>
    /// <param name="status">The refund status word.</param>
    /// <param name="id">The refund id.</param>
    /// <param name="reason">The reason the refund carries, or <see langword="null"/> to leave it out.</param>
    /// <returns>The JSON.</returns>
    public static string Refund(string status = "PENDING", string id = RefundId, string? reason = HostRefundId)
    {
        var why = reason is null ? string.Empty : ",\"reason\":\"" + reason + "\"";
        return "{\"refund\":{\"id\":\"" + id + "\",\"status\":\"" + status + "\",\"payment_id\":\"" + PaymentId + "\""
            + why + "}}";
    }

    /// <summary>Builds the answer of the list-disputes call.</summary>
    /// <param name="state">The state of the one dispute listed, or <see langword="null"/> for an empty page.</param>
    /// <param name="paymentId">The payment the dispute names.</param>
    /// <param name="cursor">The cursor of the next page, or <see langword="null"/> for the last page.</param>
    /// <returns>The JSON.</returns>
    public static string Disputes(string? state = null, string paymentId = PaymentId, string? cursor = null)
    {
        var dispute = state is null
            ? string.Empty
            : "{\"id\":\"SYNTHDISPUTE1\",\"state\":\"" + state + "\",\"disputed_payment\":{\"payment_id\":\""
                + paymentId + "\"}}";
        var next = cursor is null ? string.Empty : ",\"cursor\":\"" + cursor + "\"";
        return "{\"disputes\":[" + dispute + "]" + next + "}";
    }

    /// <summary>Builds an instruction that carries invoice lines.</summary>
    /// <param name="amountMinor">The amount to charge, in minor units.</param>
    /// <param name="lines">The invoice lines.</param>
    /// <returns>The instruction.</returns>
    public static PaymentInstruction InstructionWithLines(long amountMinor, params PaymentInvoiceLine[] lines)
    {
        return Instruction(amountMinor: amountMinor) with { Lines = lines };
    }

    /// <summary>Builds an error answer the way Square writes it, with a detail the plugin must never repeat.</summary>
    /// <param name="code">The error code.</param>
    /// <returns>The JSON.</returns>
    public static string Error(string code)
    {
        return "{\"errors\":[{\"category\":\"INVALID_REQUEST_ERROR\",\"code\":\"" + code + "\",\"detail\":\""
            + Detail + "\"}]}";
    }

    /// <summary>Builds one tender of an order.</summary>
    /// <param name="paymentId">The payment the tender belongs to.</param>
    /// <returns>The JSON.</returns>
    private static string Tender(string paymentId)
    {
        return "{\"id\":\"SYNTHTENDER\",\"type\":\"CARD\",\"payment_id\":\"" + paymentId + "\"}";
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
