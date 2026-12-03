using System.Net;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Square.Domain;
using Innovayse.Hostpanel.Plugins.Square.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Square.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Square.Infrastructure.Dtos;
using Innovayse.Hostpanel.Plugins.Square.Tests.Support;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Square.Tests.Application;

/// <summary>
/// Refunding a paid order: the key, the retry rules, what is refused before anything is sent and what is raised.
/// </summary>
public sealed class SquarePaymentGatewayRefundTests
{
    /// <summary>The order and payment answers of orders that are not proven paid.</summary>
    public static TheoryData<string, string> UnpaidOrders => new()
    {
        { SquareSamples.Order("OPEN", [SquareSamples.PaymentId]), SquareSamples.Payment() },
        { SquareSamples.Order("CANCELED", [SquareSamples.PaymentId]), SquareSamples.Payment() },
        { SquareSamples.Order("COMPLETED"), SquareSamples.Payment() },
        { SquareSamples.PaidOrder(), SquareSamples.Payment(status: "APPROVED") },
        { SquareSamples.PaidOrder(), SquareSamples.Payment(orderId: "OTHERORDER") },
        { SquareSamples.PaidOrder(), SquareSamples.Payment(currency: "AMD") },
        { SquareSamples.PaidOrder(), SquareSamples.Payment(amount: null) },
    };

    /// <summary>Builds a harness whose fake Square answers a paid order and its payment.</summary>
    /// <param name="refunded">
    /// What Square says is refunded already, in minor units, or <see langword="null"/> for none.
    /// </param>
    /// <param name="refundedCurrency">The currency of the refunded total.</param>
    /// <param name="refundIds">
    /// The ids of the refunds listed on the payment, or <see langword="null"/> for none.
    /// </param>
    /// <returns>The harness.</returns>
    private static GatewayHarness PaidHarness(
        long? refunded = null, string refundedCurrency = "USD", string[]? refundIds = null)
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, SquareSamples.OrderPath, HttpStatusCode.OK, SquareSamples.PaidOrder());
        var payment = SquareSamples.Payment(
            refunded: refunded, refundedCurrency: refundedCurrency, refundIds: refundIds);
        harness.Handler.Reply(HttpMethod.Get, SquareSamples.PaymentPath, HttpStatusCode.OK, payment);
        return harness;
    }

    /// <summary>Reads the refund requests the harness received.</summary>
    /// <param name="harness">The harness.</param>
    /// <returns>The refund requests, in order.</returns>
    private static List<SquareRefundRequestWire> SentRefunds(GatewayHarness harness)
    {
        return harness.Handler.Requests
            .Where(r => r.Path == SquareSamples.RefundsPath)
            .Select(r => r.Read<SquareRefundRequestWire>())
            .ToList();
    }

    /// <summary>A refund posts the payment, the amount, the host refund id as reason and a key made from it.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_PaidOrder_RefundsThePaymentUnderTheHostRefundId()
    {
        var harness = PaidHarness();
        harness.Handler.Reply(HttpMethod.Post, SquareSamples.RefundsPath, HttpStatusCode.OK, SquareSamples.Refund());

        var reference = await harness.Gateway.RefundAsync(SquareSamples.RefundInstruction(), CancellationToken.None);

        Assert.Equal(SquareSamples.RefundId, reference);
        var request = Assert.Single(harness.Handler.Requests, r => r.Path == SquareSamples.RefundsPath);
        Assert.Equal("connect.squareupsandbox.com", request.Host);
        var body = request.Read<SquareRefundRequestWire>();
        Assert.Equal(SquareRequestIds.ForRefund(SquareSamples.HostRefundId), body.IdempotencyKey);
        Assert.Equal(SquareSamples.PaymentId, body.PaymentId);
        Assert.Equal(new SquareMoneyWire(300, "USD"), body.AmountMoney);
        Assert.Equal(SquareSamples.HostRefundId, body.Reason);
    }

    /// <summary>
    /// A refund that carries the payment id reads only the payment, never the order, and refunds that payment.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_WithTheTransactionId_ReadsOnlyThePaymentAndRefundsIt()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, SquareSamples.PaymentPath, HttpStatusCode.OK, SquareSamples.Payment());
        harness.Handler.Reply(HttpMethod.Post, SquareSamples.RefundsPath, HttpStatusCode.OK, SquareSamples.Refund());
        var instruction = SquareSamples.RefundInstruction(transactionId: SquareSamples.PaymentId);

        var reference = await harness.Gateway.RefundAsync(instruction, CancellationToken.None);

        Assert.Equal(SquareSamples.RefundId, reference);
        Assert.DoesNotContain(harness.Handler.Requests, r => r.Path == SquareSamples.OrderPath);
        var body = Assert.Single(SentRefunds(harness));
        Assert.Equal(SquareSamples.PaymentId, body.PaymentId);
        Assert.Equal(new SquareMoneyWire(300, "USD"), body.AmountMoney);
    }

    /// <summary>A refund without the payment id reads the order first, which names the payment.</summary>
    /// <param name="transactionId">No payment id, an empty one or a blank one.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public async Task RefundAsync_WithoutATransactionId_ReadsTheOrderFirst(string? transactionId)
    {
        var harness = PaidHarness();
        harness.Handler.Reply(HttpMethod.Post, SquareSamples.RefundsPath, HttpStatusCode.OK, SquareSamples.Refund());
        var instruction = SquareSamples.RefundInstruction(transactionId: transactionId);

        await harness.Gateway.RefundAsync(instruction, CancellationToken.None);

        Assert.Contains(harness.Handler.Requests, r => r.Path == SquareSamples.OrderPath);
        Assert.Single(SentRefunds(harness));
    }

    /// <summary>
    /// A payment that settles another order than the one of the instruction is refused and nothing is sent, so a wrong
    /// payment id can never refund another order.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_TransactionIdOfAnotherOrder_ThrowsAndSendsNothing()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get, SquareSamples.PaymentPath, HttpStatusCode.OK, SquareSamples.Payment(orderId: "OTHERORDER"));
        var instruction = SquareSamples.RefundInstruction(transactionId: SquareSamples.PaymentId);

        await Assert.ThrowsAsync<SquareRefusalException>(
            () => harness.Gateway.RefundAsync(instruction, CancellationToken.None));

        Assert.DoesNotContain(harness.Handler.Requests, r => r.Path == SquareSamples.RefundsPath);
    }

    /// <summary>A payment that is not completed is refused by the payment id path too, and nothing is sent.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_TransactionIdOfAnUnpaidPayment_ThrowsAndSendsNothing()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get, SquareSamples.PaymentPath, HttpStatusCode.OK, SquareSamples.Payment(status: "APPROVED"));
        var instruction = SquareSamples.RefundInstruction(transactionId: SquareSamples.PaymentId);

        await Assert.ThrowsAsync<SquareRefusalException>(
            () => harness.Gateway.RefundAsync(instruction, CancellationToken.None));

        Assert.DoesNotContain(harness.Handler.Requests, r => r.Path == SquareSamples.RefundsPath);
    }

    /// <summary>
    /// A retry that carries the payment id is still told from a new refund by the refunded total: nothing is sent and
    /// the earlier refund is answered.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_RetryWithTheTransactionId_AnswersTheEarlierRefundAndSendsNothing()
    {
        var harness = new GatewayHarness();
        var payment = SquareSamples.Payment(refunded: 300, refundIds: [SquareSamples.RefundId]);
        harness.Handler.Reply(HttpMethod.Get, SquareSamples.PaymentPath, HttpStatusCode.OK, payment);
        harness.Handler.Reply(
            HttpMethod.Get, SquareSamples.RefundPath, HttpStatusCode.OK, SquareSamples.Refund("COMPLETED"));
        var instruction = SquareSamples.RefundInstruction(transactionId: SquareSamples.PaymentId);

        var reference = await harness.Gateway.RefundAsync(instruction, CancellationToken.None);

        Assert.Equal(SquareSamples.RefundId, reference);
        Assert.DoesNotContain(harness.Handler.Requests, r => r.Path == SquareSamples.RefundsPath);
        Assert.DoesNotContain(harness.Handler.Requests, r => r.Path == SquareSamples.OrderPath);
    }

    /// <summary>A completed refund is accepted as well as a pending one.</summary>
    /// <param name="status">The refund status word.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("PENDING")]
    [InlineData("COMPLETED")]
    public async Task RefundAsync_PendingOrCompletedRefund_IsAccepted(string status)
    {
        var harness = PaidHarness();
        harness.Handler.Reply(
            HttpMethod.Post, SquareSamples.RefundsPath, HttpStatusCode.OK, SquareSamples.Refund(status));

        var reference = await harness.Gateway.RefundAsync(SquareSamples.RefundInstruction(), CancellationToken.None);

        Assert.Equal(SquareSamples.RefundId, reference);
    }

    /// <summary>A retry of the same refund id sends the same key, and another refund id sends another.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_RetryAndAnotherRefund_SendTheSameKeyOnlyForTheRetry()
    {
        var harness = PaidHarness();
        harness.Handler.Reply(HttpMethod.Post, SquareSamples.RefundsPath, HttpStatusCode.OK, SquareSamples.Refund());

        await harness.Gateway.RefundAsync(SquareSamples.RefundInstruction("refund-0001"), CancellationToken.None);
        await harness.Gateway.RefundAsync(SquareSamples.RefundInstruction("refund-0001"), CancellationToken.None);
        await harness.Gateway.RefundAsync(SquareSamples.RefundInstruction("refund-0002"), CancellationToken.None);

        var keys = SentRefunds(harness).Select(r => r.IdempotencyKey).ToList();
        Assert.Equal(keys[0], keys[1]);
        Assert.NotEqual(keys[0], keys[2]);
    }

    /// <summary>
    /// When Square's refunded total already covers the earlier refunds plus this one, the refund happened before:
    /// nothing is sent, the id of the refund made for the host refund id is answered, and the log line says so.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_TotalAlreadyCoversTheRefund_AnswersTheEarlierRefundAndSendsNothing()
    {
        var harness = PaidHarness(refunded: 300, refundIds: ["OTHERREFUND", SquareSamples.RefundId]);
        harness.Handler.Reply(
            HttpMethod.Get,
            "/v2/refunds/OTHERREFUND",
            HttpStatusCode.OK,
            SquareSamples.Refund("COMPLETED", "OTHERREFUND", "other-host-id"));
        harness.Handler.Reply(
            HttpMethod.Get, SquareSamples.RefundPath, HttpStatusCode.OK, SquareSamples.Refund("COMPLETED"));

        var reference = await harness.Gateway.RefundAsync(SquareSamples.RefundInstruction(), CancellationToken.None);

        Assert.Equal(SquareSamples.RefundId, reference);
        Assert.DoesNotContain(harness.Handler.Requests, r => r.Path == SquareSamples.RefundsPath);
        var entry = Assert.Single(harness.Logger.Entries);
        Assert.Equal(LogLevel.Information, entry.Level);
        Assert.Equal(
            "Square refund host-refund-0001 of payment SYNTHPAYMENT0001 skipped: 300 refunded covers "
            + "0 before plus 300, answered refund SYNTHREFUND0001",
            entry.Message);
    }

    /// <summary>
    /// A covering total with no refund ids on the payment throws and sends nothing, since the refund cannot be named.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_TotalCoversButThePaymentListsNoRefund_ThrowsAndSendsNothing()
    {
        var harness = PaidHarness(refunded: 300);

        await Assert.ThrowsAsync<SquareRefusalException>(
            () => harness.Gateway.RefundAsync(SquareSamples.RefundInstruction(), CancellationToken.None));

        Assert.DoesNotContain(harness.Handler.Requests, r => r.Path == SquareSamples.RefundsPath);
    }

    /// <summary>
    /// A covering total whose refunds carry another reason, or did not happen, throws and sends nothing.
    /// </summary>
    /// <param name="status">The status of the listed refund.</param>
    /// <param name="reason">The reason of the listed refund, or <see langword="null"/> for none.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("COMPLETED", "another-host-refund")]
    [InlineData("COMPLETED", null)]
    [InlineData("FAILED", SquareSamples.HostRefundId)]
    public async Task RefundAsync_TotalCoversButNoListedRefundIsTheOne_ThrowsAndSendsNothing(
        string status, string? reason)
    {
        var harness = PaidHarness(refunded: 300, refundIds: [SquareSamples.RefundId]);
        harness.Handler.Reply(
            HttpMethod.Get, SquareSamples.RefundPath, HttpStatusCode.OK, SquareSamples.Refund(status, reason: reason));

        await Assert.ThrowsAsync<SquareRefusalException>(
            () => harness.Gateway.RefundAsync(SquareSamples.RefundInstruction(), CancellationToken.None));

        Assert.DoesNotContain(harness.Handler.Requests, r => r.Path == SquareSamples.RefundsPath);
    }

    /// <summary>A listed refund that Square cannot read is raised and nothing is sent.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_ListedRefundCannotBeRead_IsRaisedAndSendsNothing()
    {
        var harness = PaidHarness(refunded: 300, refundIds: [SquareSamples.RefundId]);
        harness.Handler.Reply(
            HttpMethod.Get,
            SquareSamples.RefundPath,
            HttpStatusCode.ServiceUnavailable,
            SquareSamples.Error("SERVICE_UNAVAILABLE"));

        await Assert.ThrowsAsync<SquareApiException>(
            () => harness.Gateway.RefundAsync(SquareSamples.RefundInstruction(), CancellationToken.None));

        Assert.DoesNotContain(harness.Handler.Requests, r => r.Path == SquareSamples.RefundsPath);
    }

    /// <summary>A second refund of the same size is sent when the host recorded the first one before it.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_SecondRefundOfTheSameSize_IsSent()
    {
        var harness = PaidHarness(refunded: 300, refundIds: [SquareSamples.RefundId]);
        harness.Handler.Reply(HttpMethod.Post, SquareSamples.RefundsPath, HttpStatusCode.OK, SquareSamples.Refund());
        var instruction = SquareSamples.RefundInstruction("refund-0002", 300, 300);

        var reference = await harness.Gateway.RefundAsync(instruction, CancellationToken.None);

        Assert.Equal(SquareSamples.RefundId, reference);
        Assert.Single(SentRefunds(harness));
    }

    /// <summary>A refunded total that cannot be read throws and nothing is sent.</summary>
    /// <param name="refunded">The refunded total in minor units.</param>
    /// <param name="currency">The currency of the refunded total.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(300L, "CAD")]
    [InlineData(-300L, "USD")]
    public async Task RefundAsync_RefundedTotalCannotBeRead_ThrowsAndSendsNothing(long refunded, string currency)
    {
        var harness = PaidHarness(refunded, currency);

        await Assert.ThrowsAsync<SquareRefusalException>(
            () => harness.Gateway.RefundAsync(SquareSamples.RefundInstruction(), CancellationToken.None));

        Assert.DoesNotContain(harness.Handler.Requests, r => r.Path == SquareSamples.RefundsPath);
    }

    /// <summary>An order that is not proven paid is not refunded, and nothing is sent.</summary>
    /// <param name="orderJson">The order answer.</param>
    /// <param name="paymentJson">The payment answer.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [MemberData(nameof(UnpaidOrders))]
    public async Task RefundAsync_OrderNotProvenPaid_ThrowsAndSendsNothing(string orderJson, string paymentJson)
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, SquareSamples.OrderPath, HttpStatusCode.OK, orderJson);
        harness.Handler.Reply(HttpMethod.Get, SquareSamples.PaymentPath, HttpStatusCode.OK, paymentJson);

        await Assert.ThrowsAsync<SquareRefusalException>(
            () => harness.Gateway.RefundAsync(SquareSamples.RefundInstruction(), CancellationToken.None));

        Assert.DoesNotContain(harness.Handler.Requests, r => r.Path == SquareSamples.RefundsPath);
    }

    /// <summary>An order Square does not know is raised, not read as a state.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_UnknownOrder_IsRaised()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get, SquareSamples.OrderPath, HttpStatusCode.NotFound, SquareSamples.Error("NOT_FOUND"));

        var ex = await Assert.ThrowsAsync<SquareApiException>(
            () => harness.Gateway.RefundAsync(SquareSamples.RefundInstruction(), CancellationToken.None));

        Assert.True(ex.IsNotFound);
    }

    /// <summary>
    /// A refund that is rejected, failed or of an unknown status is raised with a message that says so, and its status
    /// is logged.
    /// </summary>
    /// <param name="status">The refund status word.</param>
    /// <param name="expectedKind">The status as the message and the log line name it.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("REJECTED", "Rejected")]
    [InlineData("FAILED", "Failed")]
    [InlineData("SOMETHING_NEW", "Unknown")]
    public async Task RefundAsync_RefundNotAccepted_RaisesAMessageNamingTheStatusAndLogsIt(
        string status, string expectedKind)
    {
        var harness = PaidHarness();
        harness.Handler.Reply(
            HttpMethod.Post, SquareSamples.RefundsPath, HttpStatusCode.OK, SquareSamples.Refund(status));

        var ex = await Assert.ThrowsAsync<SquareRefusalException>(
            () => harness.Gateway.RefundAsync(SquareSamples.RefundInstruction(), CancellationToken.None));

        Assert.Equal(
            $"Square: the refund of payment SYNTHPAYMENT0001 was not made, Square reports it as {expectedKind}.",
            ex.Message);
        var warning = Assert.Single(harness.Logger.Entries);
        Assert.Equal(LogLevel.Warning, warning.Level);
        Assert.Equal($"Square refund of payment SYNTHPAYMENT0001 ended with status {expectedKind}", warning.Message);
    }

    /// <summary>An accepted refund that comes back without an id cannot be confirmed and is raised.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_AcceptedRefundWithoutAnId_RaisesAMessageSayingItCannotBeConfirmed()
    {
        var harness = PaidHarness();
        harness.Handler.Reply(
            HttpMethod.Post, SquareSamples.RefundsPath, HttpStatusCode.OK, SquareSamples.Refund("PENDING", ""));

        var ex = await Assert.ThrowsAsync<SquareRefusalException>(
            () => harness.Gateway.RefundAsync(SquareSamples.RefundInstruction(), CancellationToken.None));

        Assert.Equal(
            "Square: the refund of payment SYNTHPAYMENT0001 came back without a refund id, so it cannot be confirmed.",
            ex.Message);
        var warning = Assert.Single(harness.Logger.Entries);
        Assert.Equal(LogLevel.Warning, warning.Level);
        Assert.Equal("Square refund of payment SYNTHPAYMENT0001 was accepted without a refund id", warning.Message);
    }

    /// <summary>
    /// A refusal of the refund is raised with its status and code, and neither the token nor the detail is in it.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_Refusal_RaisesWithoutTheTokenOrTheDetail()
    {
        var harness = PaidHarness();
        harness.Handler.Reply(
            HttpMethod.Post,
            SquareSamples.RefundsPath,
            HttpStatusCode.BadRequest,
            SquareSamples.Error("REFUND_AMOUNT_INVALID"));

        var ex = await Assert.ThrowsAsync<SquareApiException>(
            () => harness.Gateway.RefundAsync(SquareSamples.RefundInstruction(), CancellationToken.None));

        Assert.Equal("REFUND_AMOUNT_INVALID", ex.Code);
        Assert.DoesNotContain(GatewayHarness.SandboxToken, ex.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(SquareSamples.Detail, ex.ToString(), StringComparison.Ordinal);
    }

    /// <summary>A bad instruction is refused before any call.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_BadInstruction_ThrowsBeforeAnyCall()
    {
        var harness = new GatewayHarness();
        var blankOrder = new RefundInstruction(" ", 300, SquareSamples.HostRefundId, 0);

        await Assert.ThrowsAsync<ArgumentNullException>(
            () => harness.Gateway.RefundAsync(null!, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentException>(
            () => harness.Gateway.RefundAsync(SquareSamples.RefundInstruction(refundId: " "), CancellationToken.None));
        var zero = SquareSamples.RefundInstruction(amountMinor: 0);
        var negative = SquareSamples.RefundInstruction(amountMinor: -1);
        var negativeEarlier = SquareSamples.RefundInstruction(alreadyRefundedMinor: -1);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => harness.Gateway.RefundAsync(zero, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => harness.Gateway.RefundAsync(negative, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => harness.Gateway.RefundAsync(negativeEarlier, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentException>(
            () => harness.Gateway.RefundAsync(blankOrder, CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// The overload without a refund id is the default of the SDK, which always refuses, because the refund could not be
    /// told from a repeat of itself.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_WithoutARefundId_IsRefusedAndSendsNothing()
    {
        var harness = new GatewayHarness();
        IPaymentPlugin plugin = harness.Gateway;

        await Assert.ThrowsAsync<NotSupportedException>(
            () => plugin.RefundAsync(SquareSamples.OrderId, 300, CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>An order paid with two payments is not refunded through one refund, and nothing is sent.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_OrderPaidWithTwoPayments_IsRefusedAndSendsNothing()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get,
            SquareSamples.OrderPath,
            HttpStatusCode.OK,
            SquareSamples.Order("COMPLETED", [SquareSamples.PaymentId, SquareSamples.SecondPaymentId]));
        harness.Handler.Reply(
            HttpMethod.Get, SquareSamples.PaymentPath, HttpStatusCode.OK, SquareSamples.Payment(amount: 600));
        harness.Handler.Reply(
            HttpMethod.Get,
            SquareSamples.SecondPaymentPath,
            HttpStatusCode.OK,
            SquareSamples.Payment(amount: 450, id: SquareSamples.SecondPaymentId));

        var refusal = await Assert.ThrowsAsync<SquareRefusalException>(
            () => harness.Gateway.RefundAsync(SquareSamples.RefundInstruction(), CancellationToken.None));

        Assert.Equal(SquareRefusalKind.RefundNeedsOnePayment, refusal.Kind);
        Assert.DoesNotContain(harness.Handler.Requests, r => r.Path == SquareSamples.RefundsPath);
    }

    /// <summary>The joined transaction id of a multi payment order is read payment by payment and refused the same way.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_JoinedTransactionId_IsRefusedAndSendsNothing()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get, SquareSamples.PaymentPath, HttpStatusCode.OK, SquareSamples.Payment(amount: 600));
        harness.Handler.Reply(
            HttpMethod.Get,
            SquareSamples.SecondPaymentPath,
            HttpStatusCode.OK,
            SquareSamples.Payment(amount: 450, id: SquareSamples.SecondPaymentId));
        var instruction = SquareSamples.RefundInstruction(
            transactionId: SquareSamples.PaymentId + "+" + SquareSamples.SecondPaymentId);

        var refusal = await Assert.ThrowsAsync<SquareRefusalException>(
            () => harness.Gateway.RefundAsync(instruction, CancellationToken.None));

        Assert.Equal(SquareRefusalKind.RefundNeedsOnePayment, refusal.Kind);
        Assert.DoesNotContain(harness.Handler.Requests, r => r.Path == SquareSamples.RefundsPath);
    }
}
