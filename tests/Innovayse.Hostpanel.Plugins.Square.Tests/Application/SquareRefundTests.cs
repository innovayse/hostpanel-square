using System.Net;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Square.Domain;
using Innovayse.Hostpanel.Plugins.Square.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.Square.Tests.Support;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Square.Tests.Application;

/// <summary>Refunding a paid order: the idempotency key, the retry rules, what is refused before anything is sent and what is raised.</summary>
public sealed class SquareRefundTests
{
    /// <summary>Gets the order and payment answers of an order that is not proven paid.</summary>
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
    /// <param name="refunded">What Square says is refunded already, in minor units, or <see langword="null"/> for nothing.</param>
    /// <param name="refundedCurrency">The currency of the refunded total.</param>
    /// <returns>The harness.</returns>
    private static GatewayHarness PaidHarness(long? refunded = null, string refundedCurrency = "USD")
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, SquareSamples.OrderPath, HttpStatusCode.OK, SquareSamples.PaidOrder());
        harness.Handler.Reply(
            HttpMethod.Get, SquareSamples.PaymentPath, HttpStatusCode.OK, SquareSamples.Payment(refunded: refunded, refundedCurrency: refundedCurrency));
        return harness;
    }

    /// <summary>Builds the host's refund instruction for the sample order.</summary>
    /// <param name="refundId">The host's refund id.</param>
    /// <param name="amountMinor">The amount in minor units.</param>
    /// <param name="alreadyRefundedMinor">What the host recorded as refunded before.</param>
    /// <returns>The instruction.</returns>
    private static RefundInstruction Instruction(string refundId = "refund-0001", long amountMinor = 300, long alreadyRefundedMinor = 0)
    {
        return new RefundInstruction(SquareSamples.OrderId, amountMinor, refundId, alreadyRefundedMinor);
    }

    /// <summary>Reads the idempotency key of every refund the harness received.</summary>
    /// <param name="harness">The harness.</param>
    /// <returns>The keys, in order.</returns>
    private static List<string?> SentKeys(GatewayHarness harness)
    {
        return harness.Handler.Requests
            .Where(r => r.Path == SquareSamples.RefundsPath)
            .Select(r => JsonDocument.Parse(r.Body).RootElement.GetProperty("idempotency_key").GetString())
            .ToList();
    }

    /// <summary>A refund posts the payment id, the amount and a key made from the host's refund id, and answers Square's refund id.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_RefundsThePaymentUnderTheHostRefundId()
    {
        var harness = PaidHarness();
        harness.Handler.Reply(HttpMethod.Post, SquareSamples.RefundsPath, HttpStatusCode.OK, SquareSamples.Refund());

        var reference = await harness.Gateway.RefundAsync(Instruction(), CancellationToken.None);

        Assert.Equal(SquareSamples.RefundId, reference);
        var request = Assert.Single(harness.Handler.Requests, r => r.Path == SquareSamples.RefundsPath);
        Assert.Equal("connect.squareupsandbox.com", request.Host);
        using var body = JsonDocument.Parse(request.Body);
        Assert.Equal(SquareRequestIds.ForRefund("refund-0001"), body.RootElement.GetProperty("idempotency_key").GetString());
        Assert.Equal(SquareSamples.PaymentId, body.RootElement.GetProperty("payment_id").GetString());
        Assert.Equal(300, body.RootElement.GetProperty("amount_money").GetProperty("amount").GetInt64());
        Assert.Equal("USD", body.RootElement.GetProperty("amount_money").GetProperty("currency").GetString());
    }

    /// <summary>A completed refund is accepted as well as a pending one.</summary>
    /// <param name="status">The refund status word.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("PENDING")]
    [InlineData("COMPLETED")]
    public async Task RefundAsync_AcceptsAPendingOrCompletedRefund(string status)
    {
        var harness = PaidHarness();
        harness.Handler.Reply(HttpMethod.Post, SquareSamples.RefundsPath, HttpStatusCode.OK, SquareSamples.Refund(status));

        var reference = await harness.Gateway.RefundAsync(Instruction(), CancellationToken.None);

        Assert.Equal(SquareSamples.RefundId, reference);
    }

    /// <summary>A retry of the same refund id sends the same key, and another refund id sends another.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_SendsTheSameKeyOnARetryAndAnotherForAnotherRefund()
    {
        var harness = PaidHarness();
        harness.Handler.Reply(HttpMethod.Post, SquareSamples.RefundsPath, HttpStatusCode.OK, SquareSamples.Refund());

        await harness.Gateway.RefundAsync(Instruction("refund-0001"), CancellationToken.None);
        await harness.Gateway.RefundAsync(Instruction("refund-0001"), CancellationToken.None);
        await harness.Gateway.RefundAsync(Instruction("refund-0002"), CancellationToken.None);

        var keys = SentKeys(harness);
        Assert.Equal(keys[0], keys[1]);
        Assert.NotEqual(keys[0], keys[2]);
    }

    /// <summary>When Square's refunded total already covers the earlier refunds plus this one, the refund happened before: nothing is sent and the payment id is the reference.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_SkipsARefundTheTotalAlreadyCovers()
    {
        var harness = PaidHarness(refunded: 300);

        var reference = await harness.Gateway.RefundAsync(Instruction(amountMinor: 300), CancellationToken.None);

        Assert.Equal(SquareSamples.PaymentId, reference);
        Assert.DoesNotContain(harness.Handler.Requests, r => r.Path == SquareSamples.RefundsPath);
        Assert.Contains(harness.Logger.Entries, entry => entry.Level == LogLevel.Information);
    }

    /// <summary>A second refund of the same size is sent when the host recorded the first one, because the total then does not cover it.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_SendsASecondRefundOfTheSameSize()
    {
        var harness = PaidHarness(refunded: 300);
        harness.Handler.Reply(HttpMethod.Post, SquareSamples.RefundsPath, HttpStatusCode.OK, SquareSamples.Refund());

        var reference = await harness.Gateway.RefundAsync(Instruction(refundId: "refund-0002", amountMinor: 300, alreadyRefundedMinor: 300), CancellationToken.None);

        Assert.Equal(SquareSamples.RefundId, reference);
        Assert.Single(SentKeys(harness));
    }

    /// <summary>A refunded total that cannot be read throws and nothing is sent.</summary>
    /// <param name="refunded">The refunded total in minor units.</param>
    /// <param name="currency">The currency of the refunded total.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(300L, "CAD")]
    [InlineData(-300L, "USD")]
    public async Task RefundAsync_ThrowsAndSendsNothingWhenTheRefundedTotalCannotBeRead(long refunded, string currency)
    {
        var harness = PaidHarness(refunded, currency);

        await Assert.ThrowsAsync<InvalidOperationException>(() => harness.Gateway.RefundAsync(Instruction(), CancellationToken.None));

        Assert.DoesNotContain(harness.Handler.Requests, r => r.Path == SquareSamples.RefundsPath);
    }

    /// <summary>An order that is not proven paid is not refunded, and nothing is sent.</summary>
    /// <param name="orderJson">The order answer.</param>
    /// <param name="paymentJson">The payment answer.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [MemberData(nameof(UnpaidOrders))]
    public async Task RefundAsync_RefusesAnOrderThatIsNotProvenPaid(string orderJson, string paymentJson)
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, SquareSamples.OrderPath, HttpStatusCode.OK, orderJson);
        harness.Handler.Reply(HttpMethod.Get, SquareSamples.PaymentPath, HttpStatusCode.OK, paymentJson);

        await Assert.ThrowsAsync<InvalidOperationException>(() => harness.Gateway.RefundAsync(Instruction(), CancellationToken.None));

        Assert.DoesNotContain(harness.Handler.Requests, r => r.Path == SquareSamples.RefundsPath);
    }

    /// <summary>An order Square does not know is raised, not read as a state.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_RaisesAnUnknownOrder()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, SquareSamples.OrderPath, HttpStatusCode.NotFound, SquareSamples.Error("NOT_FOUND"));

        var ex = await Assert.ThrowsAsync<SquareApiException>(() => harness.Gateway.RefundAsync(Instruction(), CancellationToken.None));

        Assert.True(ex.IsNotFound);
    }

    /// <summary>A refund that is rejected, failed, of an unknown status or without an id is raised, never reported as done, and a warning is logged.</summary>
    /// <param name="status">The refund status word.</param>
    /// <param name="id">The refund id of the answer.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("REJECTED", SquareSamples.RefundId)]
    [InlineData("FAILED", SquareSamples.RefundId)]
    [InlineData("SOMETHING_NEW", SquareSamples.RefundId)]
    [InlineData("PENDING", "")]
    public async Task RefundAsync_RaisesARefundThatDidNotHappen(string status, string id)
    {
        var harness = PaidHarness();
        harness.Handler.Reply(HttpMethod.Post, SquareSamples.RefundsPath, HttpStatusCode.OK, SquareSamples.Refund(status, id));

        await Assert.ThrowsAsync<SquareApiException>(() => harness.Gateway.RefundAsync(Instruction(), CancellationToken.None));

        Assert.Contains(harness.Logger.Entries, entry => entry.Level == LogLevel.Warning);
    }

    /// <summary>A refusal of the refund is raised with its status and code, and neither the token nor the free-text detail appears in it.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_RaisesARefusalWithoutTheTokenOrTheDetail()
    {
        var harness = PaidHarness();
        harness.Handler.Reply(HttpMethod.Post, SquareSamples.RefundsPath, HttpStatusCode.BadRequest, SquareSamples.Error("REFUND_AMOUNT_INVALID"));

        var ex = await Assert.ThrowsAsync<SquareApiException>(() => harness.Gateway.RefundAsync(Instruction(), CancellationToken.None));

        Assert.Equal("REFUND_AMOUNT_INVALID", ex.Code);
        Assert.DoesNotContain(GatewayHarness.SandboxToken, ex.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(SquareSamples.Detail, ex.ToString(), StringComparison.Ordinal);
    }

    /// <summary>A bad instruction is refused before any call: no instruction, a blank refund id, a non-positive amount, a negative earlier total, a blank order.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_RefusesABadInstructionBeforeAnyCall()
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentNullException>(() => harness.Gateway.RefundAsync((RefundInstruction)null!, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentException>(() => harness.Gateway.RefundAsync(Instruction(refundId: " "), CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => harness.Gateway.RefundAsync(Instruction(amountMinor: 0), CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => harness.Gateway.RefundAsync(Instruction(amountMinor: -1), CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => harness.Gateway.RefundAsync(Instruction(alreadyRefundedMinor: -1), CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentException>(
            () => harness.Gateway.RefundAsync(new RefundInstruction(" ", 300, "refund-0001", 0), CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>The overload without a refund id gets a fresh key every time and does not consult the refunded total, since two refunds of one size are both legitimate.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_WithoutARefundIdSendsAFreshKeyEveryTime()
    {
        var harness = PaidHarness(refunded: 1050);
        harness.Handler.Reply(HttpMethod.Post, SquareSamples.RefundsPath, HttpStatusCode.OK, SquareSamples.Refund());

        await harness.Gateway.RefundAsync(SquareSamples.OrderId, 300, CancellationToken.None);
        await harness.Gateway.RefundAsync(SquareSamples.OrderId, 300, CancellationToken.None);

        var keys = SentKeys(harness);
        Assert.Equal(2, keys.Count);
        Assert.NotEqual(keys[0], keys[1]);
    }

    /// <summary>The overload without a refund id refuses a non-positive amount before any call.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_WithoutARefundIdRefusesANonPositiveAmount()
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => harness.Gateway.RefundAsync(SquareSamples.OrderId, 0, CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }
}
