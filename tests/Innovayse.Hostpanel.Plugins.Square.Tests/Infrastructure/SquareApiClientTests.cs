using System.Net;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Square.Domain;
using Innovayse.Hostpanel.Plugins.Square.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Square.Infrastructure;
using Innovayse.Hostpanel.Plugins.Square.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.Square.Tests.Support;
using Microsoft.Extensions.Logging.Abstractions;

namespace Innovayse.Hostpanel.Plugins.Square.Tests.Infrastructure;

/// <summary>The low-level client: authentication, the host of each mode, parsing of answers and what failures reveal.</summary>
public sealed class SquareApiClientTests
{
    /// <summary>Builds a client against a fake Square.</summary>
    /// <param name="handler">The fake Square.</param>
    /// <param name="mode">The mode of the client.</param>
    /// <returns>The client.</returns>
    private static SquareApiClient CreateClient(HttpMessageHandler handler, SquareMode mode = SquareMode.Sandbox)
    {
        return new SquareApiClient(new HttpClient(handler), mode, GatewayHarness.SandboxToken, NullLogger.Instance);
    }

    /// <summary>Every call carries the token as a bearer token, pins the API version and asks for JSON.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetOrderAsync_AuthenticatesAndPinsTheVersion()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, SquareSamples.OrderPath, HttpStatusCode.OK, SquareSamples.Order("OPEN"));

        await CreateClient(handler).GetOrderAsync(SquareSamples.OrderId, CancellationToken.None);

        var request = Assert.Single(handler.Requests);
        Assert.Equal("Bearer " + GatewayHarness.SandboxToken, request.Headers["Authorization"]);
        Assert.Equal(SquareEndpoints.ApiVersion, request.Headers["Square-Version"]);
        Assert.Contains("application/json", request.Headers["Accept"], StringComparison.Ordinal);
    }

    /// <summary>Each mode talks to its own host and to no other.</summary>
    /// <param name="mode">The name of the mode.</param>
    /// <param name="host">The host the calls must go to.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("Sandbox", "connect.squareupsandbox.com")]
    [InlineData("Production", "connect.squareup.com")]
    public async Task GetOrderAsync_GoesToTheHostOfTheMode(string mode, string host)
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, SquareSamples.OrderPath, HttpStatusCode.OK, SquareSamples.Order("OPEN"));

        await CreateClient(handler, Enum.Parse<SquareMode>(mode)).GetOrderAsync(SquareSamples.OrderId, CancellationToken.None);

        Assert.Equal(host, Assert.Single(handler.Requests).Host);
    }

    /// <summary>An order answer is read into the plugin's own order, with the payment id of each tender.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetOrderAsync_ReadsTheOrderAndItsTenders()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, SquareSamples.OrderPath, HttpStatusCode.OK, SquareSamples.Order("COMPLETED", [SquareSamples.PaymentId, "SECONDPAYMENT"]));

        var order = await CreateClient(handler).GetOrderAsync(SquareSamples.OrderId, CancellationToken.None);

        Assert.Equal(SquareSamples.OrderId, order.Id);
        Assert.Equal("COMPLETED", order.State);
        Assert.Equal<string?>(new string?[] { SquareSamples.PaymentId, "SECONDPAYMENT" }, order.TenderPaymentIds);
    }

    /// <summary>An order without tenders has an empty tender list.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetOrderAsync_ReadsAnOrderWithoutTendersAsEmpty()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, SquareSamples.OrderPath, HttpStatusCode.OK, SquareSamples.Order("OPEN"));

        var order = await CreateClient(handler).GetOrderAsync(SquareSamples.OrderId, CancellationToken.None);

        Assert.Empty(order.TenderPaymentIds);
    }

    /// <summary>An order id is escaped, so it can never change the path of the call.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetOrderAsync_EscapesTheOrderId()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, "/v2/orders/a%2Fb", HttpStatusCode.OK, SquareSamples.Order("OPEN"));

        await CreateClient(handler).GetOrderAsync("a/b", CancellationToken.None);

        Assert.Equal("/v2/orders/a%2Fb", Assert.Single(handler.Requests).Path);
    }

    /// <summary>A payment answer is read with its order, its amount and its refunded total.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetPaymentAsync_ReadsThePayment()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, SquareSamples.PaymentPath, HttpStatusCode.OK, SquareSamples.Payment(refunded: 300));

        var payment = await CreateClient(handler).GetPaymentAsync(SquareSamples.PaymentId, CancellationToken.None);

        Assert.Equal(SquareSamples.PaymentId, payment.Id);
        Assert.Equal("COMPLETED", payment.Status);
        Assert.Equal(SquareSamples.OrderId, payment.OrderId);
        Assert.Equal(new SquareMoney(1050, "USD"), payment.Amount);
        Assert.Equal(new SquareMoney(300, "USD"), payment.Refunded);
    }

    /// <summary>A payment without a refunded total has none.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetPaymentAsync_ReadsAPaymentWithoutARefundedTotal()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, SquareSamples.PaymentPath, HttpStatusCode.OK, SquareSamples.Payment());

        var payment = await CreateClient(handler).GetPaymentAsync(SquareSamples.PaymentId, CancellationToken.None);

        Assert.Null(payment.Refunded);
    }

    /// <summary>An amount that is not a whole number is a failure, not a rounded amount.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetPaymentAsync_RaisesOnAnAmountThatIsNotAWholeNumber()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(
            HttpMethod.Get,
            SquareSamples.PaymentPath,
            HttpStatusCode.OK,
            "{\"payment\":{\"id\":\"SYNTHPAYMENT0001\",\"status\":\"COMPLETED\",\"amount_money\":{\"amount\":10.5,\"currency\":\"USD\"}}}");

        var ex = await Assert.ThrowsAsync<SquareApiException>(() => CreateClient(handler).GetPaymentAsync(SquareSamples.PaymentId, CancellationToken.None));

        Assert.Null(ex.Status);
    }

    /// <summary>The create call sends the key inside the body and reads the order and the checkout page from the link.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentLinkAsync_SendsTheKeyAndReadsTheLink()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Post, SquareSamples.PaymentLinksPath, HttpStatusCode.OK, SquareSamples.PaymentLink());
        var instruction = new PaymentInstruction("INV-1", 1050, "https://panel.example.test/return", "Hosting", "en");

        var link = await CreateClient(handler).CreatePaymentLinkAsync(
            instruction, SquareCurrencies.FromAlpha("USD")!, GatewayHarness.SandboxLocation, "key-1", CancellationToken.None);

        var request = Assert.Single(handler.Requests);
        Assert.Contains("\"idempotency_key\":\"key-1\"", request.Body, StringComparison.Ordinal);
        Assert.Equal("application/json; charset=utf-8", request.Headers["Content-Type"]);
        Assert.Equal(SquareSamples.OrderId, link.OrderId);
        Assert.Equal(SquareSamples.CheckoutUrl, link.Url);
    }

    /// <summary>The refund call sends the payment, the amount and the key, and reads the refund.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreateRefundAsync_SendsThePaymentTheAmountAndTheKey()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Post, SquareSamples.RefundsPath, HttpStatusCode.OK, SquareSamples.Refund());

        var refund = await CreateClient(handler).CreateRefundAsync(
            SquareSamples.PaymentId, SquareCurrencies.FromAlpha("USD")!, 300, "key-r", CancellationToken.None);

        var request = Assert.Single(handler.Requests);
        Assert.Contains("\"idempotency_key\":\"key-r\"", request.Body, StringComparison.Ordinal);
        Assert.Contains("\"payment_id\":\"" + SquareSamples.PaymentId + "\"", request.Body, StringComparison.Ordinal);
        Assert.Contains("\"amount\":300", request.Body, StringComparison.Ordinal);
        Assert.Equal(SquareSamples.RefundId, refund.Id);
        Assert.Equal("PENDING", refund.Status);
    }

    /// <summary>A refusal is raised with the status and the code, and neither the token nor the free-text detail appears in it.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetOrderAsync_ReportsARefusalWithoutTheTokenOrTheDetail()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, SquareSamples.OrderPath, HttpStatusCode.Unauthorized, SquareSamples.Error("UNAUTHORIZED"));

        var ex = await Assert.ThrowsAsync<SquareApiException>(() => CreateClient(handler).GetOrderAsync(SquareSamples.OrderId, CancellationToken.None));

        Assert.Equal(HttpStatusCode.Unauthorized, ex.Status);
        Assert.Equal("UNAUTHORIZED", ex.Code);
        Assert.Contains("HTTP 401 UNAUTHORIZED", ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(GatewayHarness.SandboxToken, ex.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(SquareSamples.Detail, ex.ToString(), StringComparison.Ordinal);
    }

    /// <summary>An error page that is not JSON still raises the failure with the status alone.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetOrderAsync_RaisesOnAnErrorPageThatIsNotJson()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, SquareSamples.OrderPath, HttpStatusCode.BadGateway, "<html>bad gateway</html>");

        var ex = await Assert.ThrowsAsync<SquareApiException>(() => CreateClient(handler).GetOrderAsync(SquareSamples.OrderId, CancellationToken.None));

        Assert.Equal(HttpStatusCode.BadGateway, ex.Status);
        Assert.Null(ex.Code);
    }

    /// <summary>A success answer that is not the promised JSON is a failure, not an empty order: not JSON, the wrong shape, a missing member or a null one.</summary>
    /// <param name="body">The answer body.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("not json")]
    [InlineData("")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("{\"order\":null}")]
    [InlineData("{\"payment\":{\"id\":\"x\"}}")]
    public async Task GetOrderAsync_RaisesOnABodyThatIsNotTheOrder(string body)
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, SquareSamples.OrderPath, HttpStatusCode.OK, body);

        var ex = await Assert.ThrowsAsync<SquareApiException>(() => CreateClient(handler).GetOrderAsync(SquareSamples.OrderId, CancellationToken.None));

        Assert.Null(ex.Status);
    }

    /// <summary>A broken connection is raised as a failure with no status, and the token is not in it.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetOrderAsync_RaisesABrokenConnection()
    {
        var handler = new ThrowingHttpMessageHandler(() => new HttpRequestException("connection reset " + GatewayHarness.SandboxToken));

        var ex = await Assert.ThrowsAsync<SquareApiException>(() => CreateClient(handler).GetOrderAsync(SquareSamples.OrderId, CancellationToken.None));

        Assert.Null(ex.Status);
        Assert.DoesNotContain(GatewayHarness.SandboxToken, ex.Message, StringComparison.Ordinal);
    }

    /// <summary>A timeout, when the caller did not cancel, is raised as a failure with no status.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetOrderAsync_RaisesATimeout()
    {
        var handler = new ThrowingHttpMessageHandler(() => new TaskCanceledException("timed out"));

        var ex = await Assert.ThrowsAsync<SquareApiException>(() => CreateClient(handler).GetOrderAsync(SquareSamples.OrderId, CancellationToken.None));

        Assert.Null(ex.Status);
    }

    /// <summary>A cancellation the caller asked for stays a cancellation and is not turned into a Square failure.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetOrderAsync_KeepsACancellationTheCallerAskedFor()
    {
        using var source = new CancellationTokenSource();
        await source.CancelAsync();
        var handler = new ThrowingHttpMessageHandler(() => new TaskCanceledException("cancelled"));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => CreateClient(handler).GetOrderAsync(SquareSamples.OrderId, source.Token));
    }

    /// <summary>A client cannot be built without a token.</summary>
    [Fact]
    public void Constructor_RefusesABlankToken()
    {
        Assert.Throws<ArgumentException>(() => new SquareApiClient(new HttpClient(new FakeHttpMessageHandler()), SquareMode.Sandbox, " ", NullLogger.Instance));
    }

    /// <summary>A client cannot be built for a mode that is not defined.</summary>
    [Fact]
    public void Constructor_RefusesAnUndefinedMode()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new SquareApiClient(new HttpClient(new FakeHttpMessageHandler()), (SquareMode)0, GatewayHarness.SandboxToken, NullLogger.Instance));
    }
}
