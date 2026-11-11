using System.Net;
using Innovayse.Hostpanel.Plugins.Square.Domain;
using Innovayse.Hostpanel.Plugins.Square.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Square.Infrastructure;
using Innovayse.Hostpanel.Plugins.Square.Infrastructure.Dtos;
using Innovayse.Hostpanel.Plugins.Square.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.Square.Tests.Support;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Square.Tests.Infrastructure;

/// <summary>
/// The low-level client: authentication, the host of each mode, parsing of answers and what failures reveal.
/// </summary>
public sealed class SquareApiClientTests
{
    /// <summary>The logger the client of the current test writes to.</summary>
    private readonly CapturingLogger<SquareApiClient> _logger = new();

    /// <summary>Builds a client against a fake Square.</summary>
    /// <param name="handler">The fake Square.</param>
    /// <param name="mode">The mode of the client.</param>
    /// <returns>The client.</returns>
    private SquareApiClient CreateClient(HttpMessageHandler handler, SquareMode mode = SquareMode.Sandbox)
    {
        return new SquareApiClient(new HttpClient(handler), mode, GatewayHarness.SandboxToken, _logger);
    }

    /// <summary>Every call carries the token as a bearer token, pins the API version and asks for JSON.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetOrderAsync_AnyCall_AuthenticatesAndPinsTheVersion()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, SquareSamples.OrderPath, HttpStatusCode.OK, SquareSamples.Order("OPEN"));

        await CreateClient(handler).GetOrderAsync(SquareSamples.OrderId, CancellationToken.None);

        var request = Assert.Single(handler.Requests);
        Assert.Equal("Bearer " + GatewayHarness.SandboxToken, request.Headers["Authorization"]);
        Assert.Equal(SquareEndpoints.ApiVersion, request.Headers["Square-Version"]);
        Assert.Contains("application/json", request.Headers["Accept"], StringComparison.Ordinal);
    }

    /// <summary>A sandbox client talks to the sandbox host.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetOrderAsync_SandboxClient_GoesToTheSandboxHost()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, SquareSamples.OrderPath, HttpStatusCode.OK, SquareSamples.Order("OPEN"));

        await CreateClient(handler, SquareMode.Sandbox).GetOrderAsync(SquareSamples.OrderId, CancellationToken.None);

        Assert.Equal("connect.squareupsandbox.com", Assert.Single(handler.Requests).Host);
    }

    /// <summary>A production client talks to the production host.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetOrderAsync_ProductionClient_GoesToTheProductionHost()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, SquareSamples.OrderPath, HttpStatusCode.OK, SquareSamples.Order("OPEN"));

        await CreateClient(handler, SquareMode.Production).GetOrderAsync(SquareSamples.OrderId, CancellationToken.None);

        Assert.Equal("connect.squareup.com", Assert.Single(handler.Requests).Host);
    }

    /// <summary>An order answer is read into the plugin's own order, with the payment id of each tender.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetOrderAsync_OrderWithTenders_ReadsTheOrderAndItsTenders()
    {
        var handler = new FakeHttpMessageHandler();
        var body = SquareSamples.Order("COMPLETED", [SquareSamples.PaymentId, "SECONDPAYMENT"]);
        handler.Reply(HttpMethod.Get, SquareSamples.OrderPath, HttpStatusCode.OK, body);

        var order = await CreateClient(handler).GetOrderAsync(SquareSamples.OrderId, CancellationToken.None);

        Assert.Equal(SquareSamples.OrderId, order.Id);
        Assert.Equal("COMPLETED", order.State);
        Assert.Equal<string?>([SquareSamples.PaymentId, "SECONDPAYMENT"], order.TenderPaymentIds);
    }

    /// <summary>An order without tenders has an empty tender list.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetOrderAsync_OrderWithoutTenders_ReadsAnEmptyList()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, SquareSamples.OrderPath, HttpStatusCode.OK, SquareSamples.Order("OPEN"));

        var order = await CreateClient(handler).GetOrderAsync(SquareSamples.OrderId, CancellationToken.None);

        Assert.Empty(order.TenderPaymentIds);
    }

    /// <summary>An order id is escaped, so it can never change the path of the call.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetOrderAsync_IdWithASlash_IsEscapedInThePath()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, "/v2/orders/a%2Fb", HttpStatusCode.OK, SquareSamples.Order("OPEN"));

        await CreateClient(handler).GetOrderAsync("a/b", CancellationToken.None);

        Assert.Equal("/v2/orders/a%2Fb", Assert.Single(handler.Requests).Path);
    }

    /// <summary>A payment answer is read with its order, amount, refunded total and refund ids.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetPaymentAsync_RefundedPayment_ReadsTheAmountsAndTheRefundIds()
    {
        var handler = new FakeHttpMessageHandler();
        var body = SquareSamples.Payment(refunded: 300, refundIds: [SquareSamples.RefundId]);
        handler.Reply(HttpMethod.Get, SquareSamples.PaymentPath, HttpStatusCode.OK, body);

        var payment = await CreateClient(handler).GetPaymentAsync(SquareSamples.PaymentId, CancellationToken.None);

        Assert.Equal(SquareSamples.PaymentId, payment.Id);
        Assert.Equal("COMPLETED", payment.Status);
        Assert.Equal(SquareSamples.OrderId, payment.OrderId);
        Assert.Equal(new SquareMoney(1050, "USD"), payment.Amount);
        Assert.Equal(new SquareMoney(300, "USD"), payment.Refunded);
        Assert.Equal<string?>([SquareSamples.RefundId], payment.RefundIds);
    }

    /// <summary>A payment without a refunded total or refund ids has none.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetPaymentAsync_PaymentNeverRefunded_ReadsNoTotalAndNoIds()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, SquareSamples.PaymentPath, HttpStatusCode.OK, SquareSamples.Payment());

        var payment = await CreateClient(handler).GetPaymentAsync(SquareSamples.PaymentId, CancellationToken.None);

        Assert.Null(payment.Refunded);
        Assert.Empty(payment.RefundIds);
    }

    /// <summary>An amount that is not a whole number is a failure, not a rounded amount.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetPaymentAsync_AmountThatIsNotAWholeNumber_Throws()
    {
        var handler = new FakeHttpMessageHandler();
        var body = "{\"payment\":{\"id\":\"P1\",\"status\":\"COMPLETED\","
            + "\"amount_money\":{\"amount\":10.5,\"currency\":\"USD\"}}}";
        handler.Reply(HttpMethod.Get, SquareSamples.PaymentPath, HttpStatusCode.OK, body);

        var ex = await Assert.ThrowsAsync<SquareApiException>(
            () => CreateClient(handler).GetPaymentAsync(SquareSamples.PaymentId, CancellationToken.None));

        Assert.Null(ex.Status);
    }

    /// <summary>A refund answer is read with its status and the reason it carries.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetRefundAsync_RefundWithAReason_ReadsItsStatusAndReason()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, SquareSamples.RefundPath, HttpStatusCode.OK, SquareSamples.Refund("COMPLETED"));

        var refund = await CreateClient(handler).GetRefundAsync(SquareSamples.RefundId, CancellationToken.None);

        Assert.Equal(new SquareRefund(SquareSamples.RefundId, "COMPLETED", SquareSamples.HostRefundId), refund);
    }

    /// <summary>
    /// The create call sends the key, the item, the price, the location, the return address and the note.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentLinkAsync_Instruction_SendsTheLinkRequestAndReadsTheLink()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Post, SquareSamples.PaymentLinksPath, HttpStatusCode.OK, SquareSamples.PaymentLink());

        var link = await CreateClient(handler).CreatePaymentLinkAsync(
            SquareSamples.Instruction(),
            SquareCurrencies.FromAlpha("USD")!,
            GatewayHarness.SandboxLocation,
            "key-1",
            CancellationToken.None);

        var request = Assert.Single(handler.Requests);
        Assert.Equal("application/json; charset=utf-8", request.Headers["Content-Type"]);
        var body = request.Read<SquarePaymentLinkRequestWire>();
        Assert.Equal("key-1", body.IdempotencyKey);
        Assert.Equal("Hosting, one month", body.QuickPay.Name);
        Assert.Equal(new SquareMoneyWire(1050, "USD"), body.QuickPay.PriceMoney);
        Assert.Equal(GatewayHarness.SandboxLocation, body.QuickPay.LocationId);
        Assert.Equal(SquareSamples.ReturnUrl, body.CheckoutOptions.RedirectUrl);
        Assert.Equal("INV-1", body.PaymentNote);
        Assert.Equal(SquareSamples.OrderId, link.OrderId);
        Assert.Equal(SquareSamples.CheckoutUrl, link.Url);
    }

    /// <summary>The refund call sends the key, the payment, the amount and the host refund id as the reason.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreateRefundAsync_Refund_SendsTheRefundRequestAndReadsTheRefund()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Post, SquareSamples.RefundsPath, HttpStatusCode.OK, SquareSamples.Refund());

        var refund = await CreateClient(handler).CreateRefundAsync(
            SquareSamples.PaymentId,
            SquareCurrencies.FromAlpha("USD")!,
            300,
            SquareSamples.HostRefundId,
            "key-r",
            CancellationToken.None);

        var body = Assert.Single(handler.Requests).Read<SquareRefundRequestWire>();
        Assert.Equal("key-r", body.IdempotencyKey);
        Assert.Equal(SquareSamples.PaymentId, body.PaymentId);
        Assert.Equal(new SquareMoneyWire(300, "USD"), body.AmountMoney);
        Assert.Equal(SquareSamples.HostRefundId, body.Reason);
        Assert.Equal(SquareSamples.RefundId, refund.Id);
        Assert.Equal("PENDING", refund.Status);
    }

    /// <summary>A refusal is raised with the status and the code, and the warning names both.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetOrderAsync_Refusal_RaisesWithStatusAndCodeAndLogsThem()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(
            HttpMethod.Get, SquareSamples.OrderPath, HttpStatusCode.Unauthorized, SquareSamples.Error("UNAUTHORIZED"));

        var ex = await Assert.ThrowsAsync<SquareApiException>(
            () => CreateClient(handler).GetOrderAsync(SquareSamples.OrderId, CancellationToken.None));

        Assert.Equal(HttpStatusCode.Unauthorized, ex.Status);
        Assert.Equal("UNAUTHORIZED", ex.Code);
        Assert.Equal("Square get order failed: HTTP 401 UNAUTHORIZED.", ex.Message);
        var warning = Assert.Single(_logger.Entries);
        Assert.Equal(LogLevel.Warning, warning.Level);
        Assert.Equal("Square get order answered HTTP 401 UNAUTHORIZED", warning.Message);
    }

    /// <summary>Neither the token nor the free-text detail of an error reaches the exception or the log.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetOrderAsync_Refusal_NeverRepeatsTheTokenOrTheDetail()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(
            HttpMethod.Get, SquareSamples.OrderPath, HttpStatusCode.Unauthorized, SquareSamples.Error("UNAUTHORIZED"));

        var ex = await Assert.ThrowsAsync<SquareApiException>(
            () => CreateClient(handler).GetOrderAsync(SquareSamples.OrderId, CancellationToken.None));

        Assert.DoesNotContain(GatewayHarness.SandboxToken, ex.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(SquareSamples.Detail, ex.ToString(), StringComparison.Ordinal);
        Assert.All(
            _logger.Entries,
            e => Assert.DoesNotContain(GatewayHarness.SandboxToken, e.Message, StringComparison.Ordinal));
        Assert.All(
            _logger.Entries, e => Assert.DoesNotContain(SquareSamples.Detail, e.Message, StringComparison.Ordinal));
    }

    /// <summary>
    /// An error code that is free text instead of a code is dropped, so it never enters a message or a log.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetOrderAsync_ErrorCodeThatIsFreeText_IsDroppedFromTheExceptionAndTheLog()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(
            HttpMethod.Get,
            SquareSamples.OrderPath,
            HttpStatusCode.BadRequest,
            SquareSamples.Error("free text with spaces"));

        var ex = await Assert.ThrowsAsync<SquareApiException>(
            () => CreateClient(handler).GetOrderAsync(SquareSamples.OrderId, CancellationToken.None));

        Assert.Null(ex.Code);
        Assert.DoesNotContain("free text", ex.Message, StringComparison.Ordinal);
        Assert.All(_logger.Entries, e => Assert.DoesNotContain("free text", e.Message, StringComparison.Ordinal));
    }

    /// <summary>An error page that is not JSON still raises the failure with the status alone.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetOrderAsync_ErrorPageThatIsNotJson_RaisesWithTheStatusAlone()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, SquareSamples.OrderPath, HttpStatusCode.BadGateway, "<html>bad gateway</html>");

        var ex = await Assert.ThrowsAsync<SquareApiException>(
            () => CreateClient(handler).GetOrderAsync(SquareSamples.OrderId, CancellationToken.None));

        Assert.Equal(HttpStatusCode.BadGateway, ex.Status);
        Assert.Null(ex.Code);
    }

    /// <summary>A success answer that is not the promised JSON is a failure, not an empty order.</summary>
    /// <param name="body">The answer body.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("not json")]
    [InlineData("")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("{\"order\":null}")]
    [InlineData("{\"payment\":{\"id\":\"x\"}}")]
    public async Task GetOrderAsync_BodyThatIsNotTheOrder_Throws(string body)
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, SquareSamples.OrderPath, HttpStatusCode.OK, body);

        var ex = await Assert.ThrowsAsync<SquareApiException>(
            () => CreateClient(handler).GetOrderAsync(SquareSamples.OrderId, CancellationToken.None));

        Assert.Null(ex.Status);
    }

    /// <summary>An answer over one mebibyte is refused before it is read whole.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetOrderAsync_AnswerOverOneMebibyte_ThrowsAndLogsTheFailure()
    {
        var handler = new FakeHttpMessageHandler();
        var body = "{\"order\":{\"id\":\"" + new string('a', 1024 * 1024) + "\"}}";
        handler.Reply(HttpMethod.Get, SquareSamples.OrderPath, HttpStatusCode.OK, body);

        var ex = await Assert.ThrowsAsync<SquareApiException>(
            () => CreateClient(handler).GetOrderAsync(SquareSamples.OrderId, CancellationToken.None));

        Assert.Null(ex.Status);
        var warning = Assert.Single(_logger.Entries);
        Assert.Equal("Square get order could not reach Square: HttpRequestException", warning.Message);
    }

    /// <summary>An answer of exactly one mebibyte is still read.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetOrderAsync_AnswerOfExactlyOneMebibyte_IsRead()
    {
        var handler = new FakeHttpMessageHandler();
        const string head = "{\"order\":{\"state\":\"OPEN\",\"id\":\"";
        const string tail = "\"}}";
        var padding = new string('a', 1024 * 1024 - head.Length - tail.Length);
        handler.Reply(HttpMethod.Get, SquareSamples.OrderPath, HttpStatusCode.OK, head + padding + tail);

        var order = await CreateClient(handler).GetOrderAsync(SquareSamples.OrderId, CancellationToken.None);

        Assert.Equal("OPEN", order.State);
        Assert.Equal(padding.Length, order.Id?.Length);
        Assert.Empty(_logger.Entries);
    }

    /// <summary>
    /// A broken connection is raised as a failure with no status, and the warning names the kind of failure.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetOrderAsync_BrokenConnection_RaisesWithoutAStatusAndLogsTheKind()
    {
        var handler = new ThrowingHttpMessageHandler(() => new HttpRequestException("connection reset"));

        var ex = await Assert.ThrowsAsync<SquareApiException>(
            () => CreateClient(handler).GetOrderAsync(SquareSamples.OrderId, CancellationToken.None));

        Assert.Null(ex.Status);
        Assert.Equal("Square get order failed: no usable response.", ex.Message);
        var warning = Assert.Single(_logger.Entries);
        Assert.Equal(LogLevel.Warning, warning.Level);
        Assert.Equal("Square get order could not reach Square: HttpRequestException", warning.Message);
    }

    /// <summary>
    /// A timeout, when the caller did not cancel, is raised as a failure with no status and is logged.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetOrderAsync_TimeoutWithoutACallerCancellation_RaisesWithoutAStatusAndLogsIt()
    {
        var handler = new ThrowingHttpMessageHandler(() => new TaskCanceledException("timed out"));

        var ex = await Assert.ThrowsAsync<SquareApiException>(
            () => CreateClient(handler).GetOrderAsync(SquareSamples.OrderId, CancellationToken.None));

        Assert.Null(ex.Status);
        var warning = Assert.Single(_logger.Entries);
        Assert.Equal(LogLevel.Warning, warning.Level);
        Assert.Equal("Square get order timed out", warning.Message);
    }

    /// <summary>
    /// An answer whose body stalls after the headers runs into the timeout, which is raised as a failure with no
    /// status and logged, the same as a timeout before the headers.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetOrderAsync_BodyStallsAfterTheHeaders_TimesOutWithoutAStatusAndLogsIt()
    {
        var client = new SquareApiClient(
            new HttpClient(new StalledBodyHttpMessageHandler()),
            SquareMode.Sandbox,
            GatewayHarness.SandboxToken,
            _logger,
            TimeSpan.FromMilliseconds(200));

        var ex = await Assert.ThrowsAsync<SquareApiException>(
            () => client.GetOrderAsync(SquareSamples.OrderId, CancellationToken.None));

        Assert.Null(ex.Status);
        var warning = Assert.Single(_logger.Entries);
        Assert.Equal("Square get order timed out", warning.Message);
    }

    /// <summary>
    /// A cancellation the caller asked for stays a cancellation and is not turned into a Square failure.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetOrderAsync_CancellationTheCallerAskedFor_StaysACancellation()
    {
        using var source = new CancellationTokenSource();
        await source.CancelAsync();
        var handler = new ThrowingHttpMessageHandler(() => new TaskCanceledException("cancelled"));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => CreateClient(handler).GetOrderAsync(SquareSamples.OrderId, source.Token));

        Assert.Empty(_logger.Entries);
    }

    /// <summary>A client cannot be built without a token.</summary>
    [Fact]
    public void Constructor_BlankToken_Throws()
    {
        Assert.Throws<ArgumentException>(
            () => new SquareApiClient(new HttpClient(new FakeHttpMessageHandler()), SquareMode.Sandbox, " ", _logger));
    }

    /// <summary>A client cannot be built for a mode that is not defined.</summary>
    [Fact]
    public void Constructor_UndefinedMode_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new SquareApiClient(
                new HttpClient(new FakeHttpMessageHandler()), (SquareMode)0, GatewayHarness.SandboxToken, _logger));
    }
}
