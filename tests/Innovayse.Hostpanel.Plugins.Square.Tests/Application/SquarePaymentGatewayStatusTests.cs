using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Square.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Square.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Square.Tests.Support;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Square.Tests.Application;

/// <summary>
/// Reading an order's state: how each Square state maps to the host's states and when a payment is paid.
/// </summary>
public sealed class SquarePaymentGatewayStatusTests
{
    /// <summary>
    /// The answers that say completed but do not check out: the order and the payment it names, as JSON.
    /// </summary>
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
    };

    /// <summary>
    /// A completed order paid by a completed payment is paid, with the payment, the amount and the currency.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_CompletedOrderWithCompletedPayment_ReportsPaid()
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
    public async Task GetStatusAsync_PaymentInACurrencyWithoutDecimals_ReportsWholeUnits()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, SquareSamples.OrderPath, HttpStatusCode.OK, SquareSamples.PaidOrder());
        harness.Handler.Reply(
            HttpMethod.Get, SquareSamples.PaymentPath, HttpStatusCode.OK, SquareSamples.Payment(currency: "JPY"));

        var status = await harness.Gateway.GetStatusAsync(SquareSamples.OrderId, CancellationToken.None);

        Assert.Equal(1050, status.AmountMinor);
        Assert.Equal("392", status.Currency);
    }

    /// <summary>The largest amount a long holds is reported exactly.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_LargestAmount_IsReportedExactly()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, SquareSamples.OrderPath, HttpStatusCode.OK, SquareSamples.PaidOrder());
        harness.Handler.Reply(
            HttpMethod.Get, SquareSamples.PaymentPath, HttpStatusCode.OK, SquareSamples.Payment(amount: long.MaxValue));

        var status = await harness.Gateway.GetStatusAsync(SquareSamples.OrderId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Paid, status.State);
        Assert.Equal(long.MaxValue, status.AmountMinor);
    }

    /// <summary>
    /// An order Square has not finished, a draft or an open one, and a state added later are all pending, carry no
    /// transaction and cost no payment read.
    /// </summary>
    /// <param name="state">The Square order state.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("OPEN")]
    [InlineData("DRAFT")]
    [InlineData("SOMETHING_NEW")]
    public async Task GetStatusAsync_OrderNotCompleted_ReportsPendingWithoutAPaymentRead(string state)
    {
        var harness = new GatewayHarness();
        var order = SquareSamples.Order(state, [SquareSamples.PaymentId]);
        harness.Handler.Reply(HttpMethod.Get, SquareSamples.OrderPath, HttpStatusCode.OK, order);

        var status = await harness.Gateway.GetStatusAsync(SquareSamples.OrderId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Pending, status.State);
        Assert.Null(status.TransactionId);
        Assert.Null(status.AmountMinor);
        Assert.Equal(state, status.RawStatus);
        Assert.Single(harness.Handler.Requests);
        Assert.Empty(harness.Logger.Entries);
    }

    /// <summary>A canceled order is declined, since a canceled order is never paid; it carries no transaction and costs no payment read.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_CanceledOrder_IsDeclinedWithoutAPaymentRead()
    {
        var harness = new GatewayHarness();
        var order = SquareSamples.Order("CANCELED", [SquareSamples.PaymentId]);
        harness.Handler.Reply(HttpMethod.Get, SquareSamples.OrderPath, HttpStatusCode.OK, order);

        var status = await harness.Gateway.GetStatusAsync(SquareSamples.OrderId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Declined, status.State);
        Assert.Null(status.TransactionId);
        Assert.Null(status.AmountMinor);
        Assert.Equal("CANCELED", status.RawStatus);
        Assert.Single(harness.Handler.Requests);
        Assert.Empty(harness.Logger.Entries);
    }

    /// <summary>
    /// An order Square does not know (404 with the code NOT_FOUND) stays pending, because a rotated or wrong token
    /// answers the same and the host cannot undo a decline; the warning says why and names no order and no token.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_UnknownOrder_StaysPendingAndWarns()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get, SquareSamples.OrderPath, HttpStatusCode.NotFound, SquareSamples.Error("NOT_FOUND"));

        var status = await harness.Gateway.GetStatusAsync(SquareSamples.OrderId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Pending, status.State);
        Assert.Null(status.TransactionId);
        Assert.Equal("NOT_FOUND", status.RawStatus);
        var warning = Assert.Single(
            harness.Logger.Entries,
            e => e.Level == LogLevel.Warning && e.Message.Contains("stays pending", StringComparison.Ordinal));
        Assert.Contains("stays pending", warning.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(SquareSamples.OrderId, warning.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(GatewayHarness.SandboxToken, warning.Message, StringComparison.Ordinal);
    }

    /// <summary>A 404 that does not say the order is unknown, and every other refusal or outage, is raised.</summary>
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
    public async Task GetStatusAsync_AnythingButAMissingOrder_IsRaisedNotReadAsAState(
        HttpStatusCode status, string code)
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, SquareSamples.OrderPath, status, SquareSamples.Error(code));

        var ex = await Assert.ThrowsAsync<SquareApiException>(
            () => harness.Gateway.GetStatusAsync(SquareSamples.OrderId, CancellationToken.None));

        Assert.Equal(status, ex.Status);
        Assert.DoesNotContain(SquareSamples.Detail, ex.ToString(), StringComparison.Ordinal);
    }

    /// <summary>A 404 with no readable body is raised: it is not proof that the order is unknown.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_404WithoutAnErrorCode_IsRaised()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get, SquareSamples.OrderPath, HttpStatusCode.NotFound, "<html>not found</html>");

        await Assert.ThrowsAsync<SquareApiException>(
            () => harness.Gateway.GetStatusAsync(SquareSamples.OrderId, CancellationToken.None));
    }

    /// <summary>A blank order id is refused before any call.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_BlankId_ThrowsBeforeAnyCall()
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentException>(() => harness.Gateway.GetStatusAsync(" ", CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// An order that says completed but whose payment does not check out is pending and a warning is logged.
    /// </summary>
    /// <param name="orderJson">The order answer.</param>
    /// <param name="paymentJson">The payment answer.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [MemberData(nameof(UnprovenPayments))]
    public async Task GetStatusAsync_CompletedOrderThatDoesNotCheckOut_ReportsPendingAndWarns(
        string orderJson, string paymentJson)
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
        Assert.Equal(
            "Square order SYNTHORDER0001 reads completed but its payment does not check out, "
            + "so it is reported as pending",
            warning.Message);
    }

    /// <summary>
    /// An answer for another order is pending, whatever its state, and a warning names the order asked for.
    /// </summary>
    /// <param name="state">The Square order state.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("COMPLETED")]
    [InlineData("CANCELED")]
    [InlineData("OPEN")]
    public async Task GetStatusAsync_AnswerForAnotherOrder_ReportsPendingAndWarns(string state)
    {
        var harness = new GatewayHarness();
        var order = SquareSamples.Order(state, [SquareSamples.PaymentId], "OTHERORDER");
        harness.Handler.Reply(HttpMethod.Get, SquareSamples.OrderPath, HttpStatusCode.OK, order);

        var status = await harness.Gateway.GetStatusAsync(SquareSamples.OrderId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Pending, status.State);
        Assert.Null(status.TransactionId);
        var warning = Assert.Single(harness.Logger.Entries);
        Assert.Equal(LogLevel.Warning, warning.Level);
        Assert.Equal(
            "Square order SYNTHORDER0001 was asked for but the answer is for another order, "
            + "so it is reported as pending",
            warning.Message);
        Assert.Single(harness.Handler.Requests);
    }

    /// <summary>
    /// A payment Square does not know, for an order it calls completed, is raised and not read as declined.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_MissingPaymentOfACompletedOrder_IsRaised()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, SquareSamples.OrderPath, HttpStatusCode.OK, SquareSamples.PaidOrder());
        harness.Handler.Reply(
            HttpMethod.Get, SquareSamples.PaymentPath, HttpStatusCode.NotFound, SquareSamples.Error("NOT_FOUND"));

        await Assert.ThrowsAsync<SquareApiException>(
            () => harness.Gateway.GetStatusAsync(SquareSamples.OrderId, CancellationToken.None));
    }

    /// <summary>An order unknown in the current mode but known in the other mode is raised, not declined.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_OrderThatExistsInTheOtherMode_IsRaisedAsAModeMismatch()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get,
            SquareSamples.OrderPath,
            HttpStatusCode.NotFound,
            SquareSamples.Error("NOT_FOUND"),
            GatewayHarness.SandboxToken);
        harness.Handler.Reply(
            HttpMethod.Get,
            SquareSamples.OrderPath,
            HttpStatusCode.OK,
            SquareSamples.PaidOrder(),
            GatewayHarness.ProductionToken);

        var ex = await Assert.ThrowsAsync<SquareRefusalException>(
            () => harness.Gateway.GetStatusAsync(SquareSamples.OrderId, CancellationToken.None));

        Assert.Equal(
            "Square: the order exists in production mode, but the plugin is set to sandbox mode. "
            + "Set the 'mode' setting to match the order.",
            ex.Message);
        Assert.DoesNotContain(GatewayHarness.ProductionToken, ex.ToString(), StringComparison.Ordinal);
        var hosts = harness.Handler.Requests.Select(r => r.Host).ToArray();
        Assert.Equal(new[] { "connect.squareupsandbox.com", "connect.squareup.com" }, hosts);
    }

    /// <summary>An order unknown in both modes stays pending.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_OrderUnknownInBothModes_StaysPending()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get, SquareSamples.OrderPath, HttpStatusCode.NotFound, SquareSamples.Error("NOT_FOUND"));

        var status = await harness.Gateway.GetStatusAsync(SquareSamples.OrderId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Pending, status.State);
        Assert.Equal(2, harness.Handler.Requests.Count);
    }

    /// <summary>Without a token for the other mode no look is taken there.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_UnknownOrderAndNoTokenForTheOtherMode_StaysPendingWithoutALook()
    {
        var harness = GatewayHarness.With(SquareConfigKeys.ProductionAccessToken, null);
        harness.Handler.Reply(
            HttpMethod.Get, SquareSamples.OrderPath, HttpStatusCode.NotFound, SquareSamples.Error("NOT_FOUND"));

        var status = await harness.Gateway.GetStatusAsync(SquareSamples.OrderId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Pending, status.State);
        Assert.Single(harness.Handler.Requests);
    }

    /// <summary>A refusal of the look in the other mode is raised: the question was not answered.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_LookInTheOtherModeRefused_IsRaised()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get,
            SquareSamples.OrderPath,
            HttpStatusCode.NotFound,
            SquareSamples.Error("NOT_FOUND"),
            GatewayHarness.SandboxToken);
        harness.Handler.Reply(
            HttpMethod.Get,
            SquareSamples.OrderPath,
            HttpStatusCode.Unauthorized,
            SquareSamples.Error("UNAUTHORIZED"),
            GatewayHarness.ProductionToken);

        var ex = await Assert.ThrowsAsync<SquareApiException>(
            () => harness.Gateway.GetStatusAsync(SquareSamples.OrderId, CancellationToken.None));

        Assert.Equal(HttpStatusCode.Unauthorized, ex.Status);
    }

    /// <summary>A failed status read logs the status and the code, and never a token or an error detail.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_Refusal_LogsTheStatusAndNeverATokenOrADetail()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get, SquareSamples.OrderPath, HttpStatusCode.Unauthorized, SquareSamples.Error("UNAUTHORIZED"));

        await Assert.ThrowsAsync<SquareApiException>(
            () => harness.Gateway.GetStatusAsync(SquareSamples.OrderId, CancellationToken.None));

        var warning = Assert.Single(harness.Logger.Entries);
        Assert.Equal("Square get order answered HTTP 401 UNAUTHORIZED", warning.Message);
        Assert.DoesNotContain(GatewayHarness.SandboxToken, warning.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(SquareSamples.Detail, warning.Message, StringComparison.Ordinal);
    }
}
