using System.Net;
using Hostpanel.Sdk.Plugins.Http;
using Innovayse.Hostpanel.Plugins.Square.Domain;
using Innovayse.Hostpanel.Plugins.Square.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Square.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Square.Infrastructure;
using Innovayse.Hostpanel.Plugins.Square.Infrastructure.Dtos;
using Innovayse.Hostpanel.Plugins.Square.Tests.Support;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;

namespace Innovayse.Hostpanel.Plugins.Square.Tests.Infrastructure;

/// <summary>
/// The low-level client: authentication, the host of each mode, parsing of answers and what failures reveal.
/// </summary>
public sealed class SquareApiClientTests
{
    /// <summary>The logger the client of the current test writes to.</summary>
    private readonly CapturingLogger<SquareApiClient> _logger = new();

    /// <summary>The clock the client of the current test runs its timeout on.</summary>
    private readonly FakeTimeProvider _time = new();

    /// <summary>Builds a client against a fake Square.</summary>
    /// <param name="handler">The fake Square.</param>
    /// <param name="mode">The mode of the client.</param>
    /// <returns>The client.</returns>
    private SquareApiClient CreateClient(HttpMessageHandler handler, SquareMode mode = SquareMode.Sandbox)
    {
        return new SquareApiClient(new HttpClient(handler), mode, GatewayHarness.SandboxToken, _logger, _time);
    }

    /// <summary>Builds a JSON order answer of exactly the given size in bytes.</summary>
    /// <param name="bytes">The size of the answer.</param>
    /// <returns>The answer text; the order id is the padding.</returns>
    private static string OrderOfSize(int bytes)
    {
        const string head = "{\"order\":{\"state\":\"OPEN\",\"id\":\"";
        const string tail = "\"}}";
        return head + new string('a', bytes - head.Length - tail.Length) + tail;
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

        Assert.Equal(SquareFailureKind.Unreadable, ex.Kind);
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
            [new SquareOrderLine("Hosting, one month", "1", 1050)],
            null,
            null,
            SquareAcceptedMethods.Unset,
            "key-1",
            CancellationToken.None);

        var request = Assert.Single(handler.Requests);
        Assert.Equal("application/json; charset=utf-8", request.Headers["Content-Type"]);
        var body = request.Read<SquarePaymentLinkRequestWire>();
        Assert.Equal("key-1", body.IdempotencyKey);
        Assert.Equal("Hosting, one month", body.Order.LineItems[0].Name);
        Assert.Equal(new SquareMoneyWire(1050, "USD"), body.Order.LineItems[0].BasePriceMoney);
        Assert.Equal(GatewayHarness.SandboxLocation, body.Order.LocationId);
        Assert.Equal(SquareSamples.ReturnUrl, body.CheckoutOptions.RedirectUrl);
        Assert.Equal("INV-1", body.PaymentNote);
        Assert.Equal("INV-1", body.Order.ReferenceId);
        Assert.Equal("1", body.Order.LineItems[0].Quantity);
        Assert.Null(body.CheckoutOptions.AcceptedPaymentMethods);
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

        Assert.Equal(SquareFailureKind.Refused, ex.Kind);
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

        Assert.Equal(SquareFailureKind.ServerError, ex.Kind);
        Assert.Equal(HttpStatusCode.BadGateway, ex.Status);
        Assert.Null(ex.Code);
    }

    /// <summary>Each failure status is the kind it belongs to: a rate limit, a fault of Square, or a refusal.</summary>
    /// <param name="status">The HTTP status Square answers.</param>
    /// <param name="kindName">The name of the kind; the enum is internal, so a public test takes its name.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests, nameof(SquareFailureKind.RateLimited))]
    [InlineData(HttpStatusCode.InternalServerError, nameof(SquareFailureKind.ServerError))]
    [InlineData(HttpStatusCode.ServiceUnavailable, nameof(SquareFailureKind.ServerError))]
    [InlineData(HttpStatusCode.BadRequest, nameof(SquareFailureKind.Refused))]
    [InlineData(HttpStatusCode.NotFound, nameof(SquareFailureKind.Refused))]
    public async Task GetOrderAsync_FailureStatus_IsTheKindItBelongsTo(HttpStatusCode status, string kindName)
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, SquareSamples.OrderPath, status, SquareSamples.Error("RATE_LIMITED"));

        var ex = await Assert.ThrowsAsync<SquareApiException>(
            () => CreateClient(handler).GetOrderAsync(SquareSamples.OrderId, CancellationToken.None));

        Assert.Equal(Enum.Parse<SquareFailureKind>(kindName), ex.Kind);
        Assert.Equal(status, ex.Status);
        Assert.Equal("RATE_LIMITED", ex.Code);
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

        Assert.Equal(SquareFailureKind.Unreadable, ex.Kind);
        Assert.Null(ex.Status);
        Assert.Equal("Square get order failed: Unreadable", Assert.Single(_logger.Entries).Message);
    }

    /// <summary>An answer that announces more than one mebibyte is refused before any of it is read.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetOrderAsync_AnswerAnnouncingOverOneMebibyte_ThrowsTooLargeAndLogsIt()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, SquareSamples.OrderPath, HttpStatusCode.OK, OrderOfSize(1024 * 1024 + 1));

        var ex = await Assert.ThrowsAsync<SquareApiException>(
            () => CreateClient(handler).GetOrderAsync(SquareSamples.OrderId, CancellationToken.None));

        Assert.Equal(SquareFailureKind.TooLarge, ex.Kind);
        Assert.Null(ex.Status);
        Assert.Equal("Square get order failed: answer over the size limit.", ex.Message);
        var warning = Assert.Single(_logger.Entries);
        Assert.Equal(LogLevel.Warning, warning.Level);
        Assert.Equal("Square get order failed: TooLarge", warning.Message);
    }

    /// <summary>
    /// An answer of unknown length (chunked) that runs over one mebibyte is stopped at the bound while it is read, and
    /// the failure is the size, not a broken connection.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetOrderAsync_ChunkedAnswerOverOneMebibyte_ThrowsTooLargeAndLogsIt()
    {
        var content = new UnknownLengthContent(OrderOfSize(1024 * 1024 + 1));
        var client = CreateClient(new ContentHttpMessageHandler(content));
        Assert.Null(content.Headers.ContentLength);

        var ex = await Assert.ThrowsAsync<SquareApiException>(
            () => client.GetOrderAsync(SquareSamples.OrderId, CancellationToken.None));

        Assert.Equal(SquareFailureKind.TooLarge, ex.Kind);
        var warning = Assert.Single(_logger.Entries);
        Assert.Equal("Square get order failed: TooLarge", warning.Message);
    }

    /// <summary>An answer of unknown length that is exactly one mebibyte is still read.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetOrderAsync_ChunkedAnswerOfExactlyOneMebibyte_IsRead()
    {
        var content = new UnknownLengthContent(OrderOfSize(1024 * 1024));
        var client = CreateClient(new ContentHttpMessageHandler(content));

        var order = await client.GetOrderAsync(SquareSamples.OrderId, CancellationToken.None);

        Assert.Equal("OPEN", order.State);
        Assert.Empty(_logger.Entries);
    }

    /// <summary>An answer of exactly one mebibyte that announces its length is still read.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetOrderAsync_AnswerOfExactlyOneMebibyte_IsRead()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, SquareSamples.OrderPath, HttpStatusCode.OK, OrderOfSize(1024 * 1024));

        var order = await CreateClient(handler).GetOrderAsync(SquareSamples.OrderId, CancellationToken.None);

        Assert.Equal("OPEN", order.State);
        Assert.Empty(_logger.Entries);
    }

    /// <summary>
    /// A broken connection is raised as a transport failure with no status, and the warning names that kind.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetOrderAsync_BrokenConnection_RaisesATransportFailureAndLogsTheKind()
    {
        var handler = new ThrowingHttpMessageHandler(() => new HttpRequestException("connection reset"));

        var ex = await Assert.ThrowsAsync<SquareApiException>(
            () => CreateClient(handler).GetOrderAsync(SquareSamples.OrderId, CancellationToken.None));

        Assert.Equal(SquareFailureKind.Transport, ex.Kind);
        Assert.Null(ex.Status);
        Assert.Equal("Square get order failed: could not reach Square.", ex.Message);
        var warning = Assert.Single(_logger.Entries);
        Assert.Equal(LogLevel.Warning, warning.Level);
        Assert.Equal("Square get order failed: Transport", warning.Message);
        Assert.Null(ex.InnerException);
        Assert.DoesNotContain("connection reset", ex.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    /// A connection that breaks while the body is read is a transport failure like one before the headers: the log
    /// names the operation and the kind, and neither it nor the exception carries the text.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetOrderAsync_ConnectionBreaksWhileTheBodyIsRead_RaisesATransportFailureWithoutTheDetail()
    {
        var client = CreateClient(new ContentHttpMessageHandler(new FailingReadContent()));

        var ex = await Assert.ThrowsAsync<SquareApiException>(
            () => client.GetOrderAsync(SquareSamples.OrderId, CancellationToken.None));

        Assert.Equal(SquareFailureKind.Transport, ex.Kind);
        Assert.Null(ex.Status);
        Assert.Null(ex.InnerException);
        Assert.Equal("Square get order failed: could not reach Square.", ex.Message);
        Assert.DoesNotContain(FailingReadStream.Detail, ex.ToString(), StringComparison.Ordinal);
        var warning = Assert.Single(_logger.Entries);
        Assert.Equal(LogLevel.Warning, warning.Level);
        Assert.Equal("Square get order failed: Transport", warning.Message);
    }

    /// <summary>
    /// An answer served from another host or scheme than the one called is refused before its body is read, so a
    /// body that would stall is never waited for.
    /// </summary>
    /// <param name="servedFrom">The address the answer claims to come from.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("https://evil.example/v2/orders/x")]
    [InlineData("https://connect.squareup.com/v2/orders/x")]
    [InlineData("http://connect.squareupsandbox.com/v2/orders/x")]
    public async Task GetOrderAsync_AnswerServedFromAnotherAddress_ThrowsForeignAddressWithoutReadingTheBody(
        string servedFrom)
    {
        var content = new StalledContent();
        var client = CreateClient(new ContentHttpMessageHandler(content, new Uri(servedFrom)));

        var ex = await Assert.ThrowsAsync<SquareApiException>(
            () => client.GetOrderAsync(SquareSamples.OrderId, CancellationToken.None));

        Assert.Equal(SquareFailureKind.ForeignAddress, ex.Kind);
        Assert.Null(ex.Status);
        Assert.Equal("Square get order failed: the address is not Square's own.", ex.Message);
        Assert.Equal("Square get order failed: ForeignAddress", Assert.Single(_logger.Entries).Message);
    }

    /// <summary>An answer that names the called host in another case is the same host and is read.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetOrderAsync_AnswerServedFromTheCalledHostInOtherCase_IsRead()
    {
        var content = new StringContent(SquareSamples.Order("OPEN"));
        var servedFrom = new Uri("https://CONNECT.squareupsandbox.com/v2/orders/x");
        var client = CreateClient(new ContentHttpMessageHandler(content, servedFrom));

        var order = await client.GetOrderAsync(SquareSamples.OrderId, CancellationToken.None);

        Assert.Equal("OPEN", order.State);
    }

    /// <summary>
    /// A connection that gives no headers runs into the timeout on the injected clock: not a moment before the time is
    /// up, a timeout failure with no status, logged, when it is.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetOrderAsync_NoHeadersWithinTheTimeout_RaisesATimeoutAndLogsIt()
    {
        var call = CreateClient(new HangingHttpMessageHandler())
            .GetOrderAsync(SquareSamples.OrderId, CancellationToken.None);

        _time.Advance(SquareApiClient.RequestTimeout - TimeSpan.FromSeconds(1));
        Assert.False(call.IsCompleted);
        _time.Advance(TimeSpan.FromSeconds(1));
        var ex = await Assert.ThrowsAsync<SquareApiException>(() => call);

        Assert.Equal(SquareFailureKind.Timeout, ex.Kind);
        Assert.Null(ex.Status);
        Assert.Equal("Square get order failed: timed out.", ex.Message);
        var warning = Assert.Single(_logger.Entries);
        Assert.Equal(LogLevel.Warning, warning.Level);
        Assert.Equal("Square get order failed: Timeout", warning.Message);
    }

    /// <summary>
    /// An answer whose body stalls after the headers runs into the same timeout, and the response, with its connection,
    /// is disposed when the call gives up.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetOrderAsync_BodyStallsAfterTheHeaders_TimesOutAndDisposesTheResponse()
    {
        var content = new StalledContent();
        var call = CreateClient(new ContentHttpMessageHandler(content))
            .GetOrderAsync(SquareSamples.OrderId, CancellationToken.None);

        Assert.False(content.IsDisposed);
        _time.Advance(SquareApiClient.RequestTimeout);
        var ex = await Assert.ThrowsAsync<SquareApiException>(() => call);

        Assert.Equal(SquareFailureKind.Timeout, ex.Kind);
        Assert.Null(ex.Status);
        Assert.True(content.IsDisposed);
        var warning = Assert.Single(_logger.Entries);
        Assert.Equal("Square get order failed: Timeout", warning.Message);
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

    /// <summary>The client the plugin works with, as the host gives it, passes the redirect contract.</summary>
    /// <returns>A task that completes when the check has run.</returns>
    [Fact]
    public async Task HostClient_DoesNotFollowRedirects()
    {
        await PluginHttpContract.AssertRedirectIsNotFollowedAsync(
            () => new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false }));
    }

    /// <summary>A client cannot be built without a token.</summary>
    [Fact]
    public void Constructor_BlankToken_Throws()
    {
        Assert.Throws<ArgumentException>(
            () => new SquareApiClient(
                new HttpClient(new FakeHttpMessageHandler()), SquareMode.Sandbox, " ", _logger, _time));
    }

    /// <summary>A client cannot be built for a mode that is not defined.</summary>
    [Fact]
    public void Constructor_UndefinedMode_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new SquareApiClient(
                new HttpClient(new FakeHttpMessageHandler()),
                (SquareMode)0,
                GatewayHarness.SandboxToken,
                _logger,
                _time));
    }

    /// <summary>The create call carries the payer's address and the support address when it is given them.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentLinkAsync_WithEmails_SendsThemInTheirMembers()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Post, SquareSamples.PaymentLinksPath, HttpStatusCode.OK, SquareSamples.PaymentLink());

        await CreateClient(handler).CreatePaymentLinkAsync(
            SquareSamples.Instruction(),
            SquareCurrencies.FromAlpha("USD")!,
            GatewayHarness.SandboxLocation,
            [new SquareOrderLine("Hosting, one month", "1", 1050)],
            "payer@example.org",
            "help@example.org",
            SquareAcceptedMethods.Unset,
            "key-1",
            CancellationToken.None);

        var body = Assert.Single(handler.Requests).Read<SquarePaymentLinkRequestWire>();
        Assert.Equal("payer@example.org", body.PrePopulatedData?.BuyerEmail);
        Assert.Equal("help@example.org", body.CheckoutOptions.MerchantSupportEmail);
    }

    /// <summary>The location is read from its own path and its status, currency and capabilities are kept.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetLocationAsync_Location_ReadsStatusCurrencyAndCapabilities()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(
            HttpMethod.Get,
            SquareSamples.LocationPath,
            HttpStatusCode.OK,
            SquareSamples.Location(capabilities: ["CREDIT_CARD_PROCESSING"]));

        var location = await CreateClient(handler).GetLocationAsync(
            GatewayHarness.SandboxLocation, CancellationToken.None);

        Assert.Equal(GatewayHarness.SandboxLocation, location.Id);
        Assert.Equal(SquareLocationStatus.Active, location.Kind);
        Assert.Equal("USD", location.CurrencyCode);
        Assert.Equal(new[] { "CREDIT_CARD_PROCESSING" }, location.Capabilities.ToArray());
        Assert.Equal("Bearer " + GatewayHarness.SandboxToken, Assert.Single(handler.Requests).Headers["Authorization"]);
    }

    /// <summary>A location answered without capabilities has an empty list, never a missing one.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetLocationAsync_NoCapabilities_GivesAnEmptyList()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, SquareSamples.LocationPath, HttpStatusCode.OK, SquareSamples.Location());

        var location = await CreateClient(handler).GetLocationAsync(
            GatewayHarness.SandboxLocation, CancellationToken.None);

        Assert.Empty(location.Capabilities);
    }

    /// <summary>The cancel call is a PUT of the new state at the version that was read, with its key.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CancelOrderAsync_Order_SendsTheStateTheVersionAndTheKey()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(
            HttpMethod.Put, SquareSamples.OrderPath, HttpStatusCode.OK, SquareSamples.Order("CANCELED", version: 8));

        var order = await CreateClient(handler).CancelOrderAsync(
            SquareSamples.OrderId, 7, GatewayHarness.SandboxLocation, "key-1", CancellationToken.None);

        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Put, request.Method);
        var body = request.Read<SquareOrderUpdateRequestWire>();
        Assert.Equal("key-1", body.IdempotencyKey);
        Assert.Equal(new SquareOrderUpdateWire(GatewayHarness.SandboxLocation, 7, "CANCELED"), body.Order);
        Assert.Equal(SquareOrderState.Canceled, order.Kind);
        Assert.Equal(8, order.Version);
    }

    /// <summary>A refused cancel is a typed failure that holds no text of the answer.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CancelOrderAsync_Refused_IsATypedFailureWithoutTheDetail()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(
            HttpMethod.Put, SquareSamples.OrderPath, HttpStatusCode.Conflict, SquareSamples.Error("VERSION_MISMATCH"));

        var ex = await Assert.ThrowsAsync<SquareApiException>(
            () => CreateClient(handler).CancelOrderAsync(
                SquareSamples.OrderId, 7, GatewayHarness.SandboxLocation, "key-1", CancellationToken.None));

        Assert.Equal(SquareFailureKind.Refused, ex.Kind);
        Assert.Contains("VERSION_MISMATCH", ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(SquareSamples.Detail, ex.Message, StringComparison.Ordinal);
    }

    /// <summary>The version of an order is read when Square sends it, and is missing when it does not.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetOrderAsync_Version_IsReadWhenSent()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(
            HttpMethod.Get, SquareSamples.OrderPath, HttpStatusCode.OK, SquareSamples.Order("OPEN", version: 7));
        var client = CreateClient(handler);

        handler.Reply(HttpMethod.Get, SquareSamples.OrderPath, HttpStatusCode.OK, SquareSamples.Order("OPEN"));
        var withVersion = await client.GetOrderAsync(SquareSamples.OrderId, CancellationToken.None);
        var without = await client.GetOrderAsync(SquareSamples.OrderId, CancellationToken.None);

        Assert.Equal(7, withVersion.Version);
        Assert.Null(without.Version);
    }

    /// <summary>A disputes page is read with its disputes and its cursor, asked for by location and cursor.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task ListDisputesAsync_Page_ReadsTheDisputesAndTheCursor()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(
            HttpMethod.Get, SquareSamples.DisputesPath, HttpStatusCode.OK, SquareSamples.Disputes("LOST", cursor: "NEXT"));

        var page = await CreateClient(handler).ListDisputesAsync(
            GatewayHarness.SandboxLocation, null, CancellationToken.None);

        Assert.Equal("NEXT", page.Cursor);
        var dispute = Assert.Single(page.Disputes);
        Assert.Equal(SquareSamples.PaymentId, dispute.PaymentId);
        Assert.Equal("LOST", dispute.State);
        Assert.Equal(SquareSamples.DisputesPath, Assert.Single(handler.Requests).Path);
    }

    /// <summary>An answer that is not a disputes page is unreadable, and nothing of it is repeated.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task ListDisputesAsync_NotAPage_IsUnreadable()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, SquareSamples.DisputesPath, HttpStatusCode.OK, "[1]");

        var ex = await Assert.ThrowsAsync<SquareApiException>(
            () => CreateClient(handler).ListDisputesAsync(GatewayHarness.SandboxLocation, null, CancellationToken.None));

        Assert.Equal(SquareFailureKind.Unreadable, ex.Kind);
    }
}
