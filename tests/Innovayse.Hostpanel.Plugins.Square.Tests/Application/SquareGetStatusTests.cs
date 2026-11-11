using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Square.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Square.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.Square.Tests.Support;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Square.Tests.Application;

/// <summary>Reading an order's state: how each Square state maps to the host's states, and when a payment counts as paid.</summary>
public sealed class SquareGetStatusTests
{
    /// <summary>Gets the answers that say paid but do not check out: the order and the payment it names, as JSON.</summary>
    public static TheoryData<string, string> UnprovenPayments => new()
    {
        { SquareSamples.PaidOrder(), SquareSamples.Payment(id: "OTHERPAYMENT") },
        { SquareSamples.PaidOrder(), SquareSamples.Payment(orderId: "OTHERORDER") },
        { SquareSamples.PaidOrder(), SquareSamples.Payment(amount: null) },
        { SquareSamples.PaidOrder(), SquareSamples.Payment(amount: 0) },
        { SquareSamples.PaidOrder(), SquareSamples.Payment(amount: -1050) },
        { SquareSamples.PaidOrder(), SquareSamples.Payment(currency: "AMD") },
        { SquareSamples.PaidOrder(), SquareSamples.Payment(status: "APPROVED") },
        { SquareSamples.PaidOrder(), SquareSamples.Payment(status: "FAILED") },
        { SquareSamples.Order("COMPLETED"), SquareSamples.Payment() },
        { SquareSamples.Order("COMPLETED", []), SquareSamples.Payment() },
        { SquareSamples.Order("COMPLETED", [SquareSamples.PaymentId, "SECONDPAYMENT"]), SquareSamples.Payment() },
        { SquareSamples.Order("COMPLETED", id: "OTHERORDER", paymentIds: [SquareSamples.PaymentId]), SquareSamples.Payment() },
    };

    /// <summary>A completed order paid by a completed payment is paid, with the payment id as transaction, the amount and the numeric currency.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_ReportsAPaidOrder()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, SquareSamples.OrderPath, HttpStatusCode.OK, SquareSamples.PaidOrder());
        harness.Handler.Reply(HttpMethod.Get, SquareSamples.PaymentPath, HttpStatusCode.OK, SquareSamples.Payment());

        var status = await harness.Gateway.GetStatusAsync(SquareSamples.OrderId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Paid, status.State);
        Assert.Equal(SquareSamples.PaymentId, status.TransactionId);
        Assert.Equal(1050, status.AmountMinor);
        Assert.Equal("840", status.Currency);
        Assert.Equal("COMPLETED", status.RawStatus);
        Assert.Empty(harness.Logger.Entries);
    }

    /// <summary>A payment in a currency without decimals is reported in whole units.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_ReportsTheAmountOfACurrencyWithoutDecimals()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, SquareSamples.OrderPath, HttpStatusCode.OK, SquareSamples.PaidOrder());
        harness.Handler.Reply(HttpMethod.Get, SquareSamples.PaymentPath, HttpStatusCode.OK, SquareSamples.Payment(amount: 1050, currency: "JPY"));

        var status = await harness.Gateway.GetStatusAsync(SquareSamples.OrderId, CancellationToken.None);

        Assert.Equal(1050, status.AmountMinor);
        Assert.Equal("392", status.Currency);
    }

    /// <summary>The largest amount a long holds is reported exactly.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_ReportsTheLargestAmountExactly()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, SquareSamples.OrderPath, HttpStatusCode.OK, SquareSamples.PaidOrder());
        harness.Handler.Reply(HttpMethod.Get, SquareSamples.PaymentPath, HttpStatusCode.OK, SquareSamples.Payment(amount: long.MaxValue));

        var status = await harness.Gateway.GetStatusAsync(SquareSamples.OrderId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Paid, status.State);
        Assert.Equal(long.MaxValue, status.AmountMinor);
    }

    /// <summary>An order Square has not finished is pending, carries no transaction and costs no payment read.</summary>
    /// <param name="state">The Square order state.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("OPEN")]
    [InlineData("DRAFT")]
    [InlineData("SOMETHING_NEW")]
    public async Task GetStatusAsync_ReportsAnUnfinishedOrderAsPending(string state)
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, SquareSamples.OrderPath, HttpStatusCode.OK, SquareSamples.Order(state, [SquareSamples.PaymentId]));

        var status = await harness.Gateway.GetStatusAsync(SquareSamples.OrderId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Pending, status.State);
        Assert.Null(status.TransactionId);
        Assert.Null(status.AmountMinor);
        Assert.Single(harness.Handler.Requests);
    }

    /// <summary>A cancelled order is declined.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_ReportsACancelledOrderAsDeclined()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, SquareSamples.OrderPath, HttpStatusCode.OK, SquareSamples.Order("CANCELED"));

        var status = await harness.Gateway.GetStatusAsync(SquareSamples.OrderId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Declined, status.State);
        Assert.Null(status.TransactionId);
    }

    /// <summary>An order Square does not know (404 with the code NOT_FOUND) is declined.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_ReportsAnUnknownOrderAsDeclined()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, SquareSamples.OrderPath, HttpStatusCode.NotFound, SquareSamples.Error("NOT_FOUND"));

        var status = await harness.Gateway.GetStatusAsync(SquareSamples.OrderId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Declined, status.State);
        Assert.Equal("NOT_FOUND", status.RawStatus);
    }

    /// <summary>A 404 that does not say the order is unknown, and every other refusal or outage, is raised and never read as a state.</summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="code">The error code.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(HttpStatusCode.NotFound, "SOMETHING_ELSE")]
    [InlineData(HttpStatusCode.Unauthorized, "UNAUTHORIZED")]
    [InlineData(HttpStatusCode.Forbidden, "FORBIDDEN")]
    [InlineData(HttpStatusCode.BadRequest, "INVALID_VALUE")]
    [InlineData(HttpStatusCode.TooManyRequests, "RATE_LIMITED")]
    [InlineData(HttpStatusCode.ServiceUnavailable, "SERVICE_UNAVAILABLE")]
    public async Task GetStatusAsync_RaisesAnythingThatIsNotAMissingOrder(HttpStatusCode status, string code)
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, SquareSamples.OrderPath, status, SquareSamples.Error(code));

        var ex = await Assert.ThrowsAsync<SquareApiException>(() => harness.Gateway.GetStatusAsync(SquareSamples.OrderId, CancellationToken.None));

        Assert.Equal(status, ex.Status);
        Assert.DoesNotContain(SquareSamples.Detail, ex.ToString(), StringComparison.Ordinal);
    }

    /// <summary>A 404 with no readable body is raised: it is not proof that the order is unknown.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_RaisesA404WithoutAnErrorCode()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, SquareSamples.OrderPath, HttpStatusCode.NotFound, "<html>not found</html>");

        await Assert.ThrowsAsync<SquareApiException>(() => harness.Gateway.GetStatusAsync(SquareSamples.OrderId, CancellationToken.None));
    }

    /// <summary>A blank order id is refused before any call.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_RefusesABlankId()
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentException>(() => harness.Gateway.GetStatusAsync(" ", CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>An order that says completed but whose payment does not check out is pending, never paid, and a warning is logged.</summary>
    /// <param name="orderJson">The order answer.</param>
    /// <param name="paymentJson">The payment answer.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [MemberData(nameof(UnprovenPayments))]
    public async Task GetStatusAsync_ReportsACompletedOrderThatDoesNotCheckOutAsPending(string orderJson, string paymentJson)
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, SquareSamples.OrderPath, HttpStatusCode.OK, orderJson);
        harness.Handler.Reply(HttpMethod.Get, SquareSamples.PaymentPath, HttpStatusCode.OK, paymentJson);

        var status = await harness.Gateway.GetStatusAsync(SquareSamples.OrderId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Pending, status.State);
        Assert.Null(status.TransactionId);
        Assert.Null(status.AmountMinor);
        Assert.Null(status.Currency);
        var warning = Assert.Single(harness.Logger.Entries);
        Assert.Equal(LogLevel.Warning, warning.Level);
        Assert.Contains(SquareSamples.OrderId, warning.Message, StringComparison.Ordinal);
    }

    /// <summary>An answer for another order is pending even when it says cancelled, so one order never settles or declines another.</summary>
    /// <param name="state">The Square order state.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("COMPLETED")]
    [InlineData("CANCELED")]
    public async Task GetStatusAsync_ReportsAnAnswerForAnotherOrderAsPending(string state)
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, SquareSamples.OrderPath, HttpStatusCode.OK, SquareSamples.Order(state, [SquareSamples.PaymentId], "OTHERORDER"));

        var status = await harness.Gateway.GetStatusAsync(SquareSamples.OrderId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Pending, status.State);
        Assert.Null(status.TransactionId);
        var warning = Assert.Single(harness.Logger.Entries);
        Assert.Equal(LogLevel.Warning, warning.Level);
        Assert.Single(harness.Handler.Requests);
    }

    /// <summary>A payment Square does not know, for an order it calls completed, is raised and not read as declined.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_RaisesAMissingPaymentOfACompletedOrder()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, SquareSamples.OrderPath, HttpStatusCode.OK, SquareSamples.PaidOrder());
        harness.Handler.Reply(HttpMethod.Get, SquareSamples.PaymentPath, HttpStatusCode.NotFound, SquareSamples.Error("NOT_FOUND"));

        await Assert.ThrowsAsync<SquareApiException>(() => harness.Gateway.GetStatusAsync(SquareSamples.OrderId, CancellationToken.None));
    }

    /// <summary>An order unknown in the current mode but known in the other mode is a setup mistake, raised and not declined.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_RaisesAnOrderThatExistsInTheOtherMode()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, SquareSamples.OrderPath, HttpStatusCode.NotFound, SquareSamples.Error("NOT_FOUND"), GatewayHarness.SandboxToken);
        harness.Handler.Reply(HttpMethod.Get, SquareSamples.OrderPath, HttpStatusCode.OK, SquareSamples.PaidOrder(), GatewayHarness.ProductionToken);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => harness.Gateway.GetStatusAsync(SquareSamples.OrderId, CancellationToken.None));

        Assert.Contains("production", ex.Message, StringComparison.Ordinal);
        Assert.Contains("sandbox", ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(GatewayHarness.ProductionToken, ex.ToString(), StringComparison.Ordinal);
        Assert.Equal(new[] { "connect.squareupsandbox.com", "connect.squareup.com" }, harness.Handler.Requests.Select(r => r.Host).ToArray());
    }

    /// <summary>An order unknown in both modes is declined.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_DeclinesAnOrderUnknownInBothModes()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, SquareSamples.OrderPath, HttpStatusCode.NotFound, SquareSamples.Error("NOT_FOUND"));

        var status = await harness.Gateway.GetStatusAsync(SquareSamples.OrderId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Declined, status.State);
        Assert.Equal(2, harness.Handler.Requests.Count);
    }

    /// <summary>Without a token for the other mode no look is taken there.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_SkipsTheOtherModeWithoutItsToken()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [SquareConfigKeys.ProductionAccessToken] = null });
        harness.Handler.Reply(HttpMethod.Get, SquareSamples.OrderPath, HttpStatusCode.NotFound, SquareSamples.Error("NOT_FOUND"));

        var status = await harness.Gateway.GetStatusAsync(SquareSamples.OrderId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Declined, status.State);
        Assert.Single(harness.Handler.Requests);
    }

    /// <summary>A refusal of the look in the other mode is raised: the question was not answered, so the order is not declined.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_RaisesARefusalOfTheLookInTheOtherMode()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, SquareSamples.OrderPath, HttpStatusCode.NotFound, SquareSamples.Error("NOT_FOUND"), GatewayHarness.SandboxToken);
        harness.Handler.Reply(HttpMethod.Get, SquareSamples.OrderPath, HttpStatusCode.Unauthorized, SquareSamples.Error("UNAUTHORIZED"), GatewayHarness.ProductionToken);

        var ex = await Assert.ThrowsAsync<SquareApiException>(() => harness.Gateway.GetStatusAsync(SquareSamples.OrderId, CancellationToken.None));

        Assert.Equal(HttpStatusCode.Unauthorized, ex.Status);
    }

    /// <summary>A status read never writes a token or an error detail to the log.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_NeverLogsATokenOrADetail()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, SquareSamples.OrderPath, HttpStatusCode.Unauthorized, SquareSamples.Error("UNAUTHORIZED"));

        await Assert.ThrowsAsync<SquareApiException>(() => harness.Gateway.GetStatusAsync(SquareSamples.OrderId, CancellationToken.None));

        Assert.NotEmpty(harness.Logger.Entries);
        Assert.All(harness.Logger.Entries, entry => Assert.DoesNotContain(GatewayHarness.SandboxToken, entry.Message, StringComparison.Ordinal));
        Assert.All(harness.Logger.Entries, entry => Assert.DoesNotContain(SquareSamples.Detail, entry.Message, StringComparison.Ordinal));
    }
}
